using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Sites;

public sealed record StoredFile(Stream Content, string ContentType, long Length, DateTimeOffset LastModified);

public interface ISiteStorage
{
    /// <summary>Atomically replaces the whole site for a subdomain.</summary>
    Task ReplaceAsync(string subdomain, IReadOnlyList<SiteFile> files, CancellationToken ct);
    Task<StoredFile?> OpenAsync(string subdomain, string path, CancellationToken ct);
}

internal static class SiteAccess
{
    public static bool IsStaff(CurrentUser u) => u.Role is UserRole.Admin or UserRole.Manager;
}

public sealed class ListTemplatesHandler
{
    public IReadOnlyList<TemplateInfo> Handle(string? categorySlug) =>
        TemplateCatalog.List().Where(t => string.IsNullOrEmpty(categorySlug) || t.CategorySlug == categorySlug).ToList();
}

public sealed class GetSiteHandler(IBusinessRepository businesses)
{
    public async Task<Result<SiteInfo>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<SiteInfo>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<SiteInfo>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        return Result<SiteInfo>.Ok(new SiteInfo(b.SiteSource.ToString(), b.TemplateId, SiteContent.FromJson(b.SiteContentJson), b.SiteUpdatedAt));
    }
}

public sealed class ApplyTemplateHandler(
    IBusinessRepository businesses, ISiteStorage storage, ISiteImageStore images, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<bool>> HandleAsync(Guid businessId, string templateId, SiteContent content, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<bool>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<bool>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        var theme = TemplateCatalog.Find(templateId);
        if (theme is null) return Result<bool>.Fail(ErrorKind.Validation, "Unknown template.");
        if (content.Validate() is { } problem) return Result<bool>.Fail(ErrorKind.Validation, problem);

        try
        {
            var used = TemplateSite.PhotoNames(content);
            if (await TemplateSite.BuildAsync(theme, content, b.Subdomain, images, ct) is not { } files)
                return Result<bool>.Fail(ErrorKind.Validation, "A product photo is missing. Upload it again.");
            b.ApplyTemplate(templateId, content.ToJson(), clock.UtcNow);
            await storage.ReplaceAsync(b.Subdomain, files, ct);
            await uow.SaveChangesAsync(ct);
            // Drop photos no product uses. Recent ones stay: someone may still be editing.
            foreach (var old in await images.ListAsync(b.Subdomain, ct))
                if (!used.Contains(old.Name) && old.SavedAt < clock.UtcNow.AddDays(-1))
                    await images.DeleteAsync(b.Subdomain, old.Name, ct);
            return Result<bool>.Ok(true);
        }
        catch (DomainException ex) { return Result<bool>.Fail(ErrorKind.Validation, ex.Message); }
    }
}

internal static class TemplateSite
{
    public static List<string> PhotoNames(SiteContent content) => (content.Products ?? [])
        .Select(p => p.ImageUrl).Where(u => u is not null && u.StartsWith(SiteImages.Prefix, StringComparison.Ordinal))
        .Select(u => u![SiteImages.Prefix.Length..]).Distinct().ToList();

    /// <summary>The files to publish, or null when a product photo is missing.</summary>
    public static async Task<List<SiteFile>?> BuildAsync(
        Theme theme, SiteContent content, string subdomain, ISiteImageStore images, CancellationToken ct)
    {
        var files = TemplateRenderer.Render(theme, content, orderShop: subdomain).ToList();
        foreach (var name in PhotoNames(content))
        {
            var photo = SiteImages.IsName(name) ? await images.ReadAsync(subdomain, name, ct) : null;
            if (photo is null) return null;
            files.Add(new SiteFile(SiteImages.Prefix + name, photo));
        }
        return files;
    }
}

public sealed record SiteRefresh(int Updated, IReadOnlyList<string> Skipped);

/// <summary>
/// Publishes every template site again from what its owner last saved, so a design change reaches existing clients.
/// Uploaded sites are left alone and nothing the owner entered is changed.
/// </summary>
public sealed class RefreshTemplateSitesHandler(IBusinessRepository businesses, ISiteStorage storage, ISiteImageStore images)
{
    public async Task<Result<SiteRefresh>> HandleAsync(CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role != UserRole.Admin) return Result<SiteRefresh>.Fail(ErrorKind.Forbidden, "Only an admin can update all websites.");

        var updated = 0;
        var skipped = new List<string>();
        foreach (var listed in await businesses.ListForUserAsync(caller.Id, true, ct))
        {
            var b = await businesses.GetByIdAsync(listed.Id, ct);
            if (b is null || b.SiteSource != SiteSource.Template || b.TemplateId is null) continue;
            var content = SiteContent.FromJson(b.SiteContentJson);
            var theme = TemplateCatalog.Find(b.TemplateId);
            var files = content is null || theme is null ? null
                : await TemplateSite.BuildAsync(theme, content, b.Subdomain, images, ct);
            if (files is null) { skipped.Add(b.Name); continue; }
            await storage.ReplaceAsync(b.Subdomain, files, ct);
            updated++;
        }
        return Result<SiteRefresh>.Ok(new SiteRefresh(updated, skipped));
    }
}

/// <summary>Builds the page a template would publish, as one HTML document. Nothing is saved.</summary>
public sealed class PreviewTemplateHandler(IBusinessRepository businesses, ISiteImageStore images)
{
    public async Task<Result<string>> HandleAsync(Guid businessId, string templateId, SiteContent content, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<string>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<string>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        var theme = TemplateCatalog.Find(templateId);
        if (theme is null) return Result<string>.Fail(ErrorKind.Validation, "Unknown template.");

        // A half filled form can still be previewed: unnamed products are left out.
        content = content with
        {
            ShopName = string.IsNullOrWhiteSpace(content.ShopName) ? b.Name : content.ShopName,
            Products = (content.Products ?? []).Where(p => !string.IsNullOrWhiteSpace(p.Name)).ToList()
        };
        if (content.Validate() is { } problem) return Result<string>.Fail(ErrorKind.Validation, problem);

        var files = TemplateRenderer.Render(theme, content, orderShop: b.Subdomain);
        var css = System.Text.Encoding.UTF8.GetString(files.Single(f => f.Path == "style.css").Content);
        var html = System.Text.Encoding.UTF8.GetString(files.Single(f => f.Path == "index.html").Content)
            // The base keeps "#about" links inside the preview frame.
            .Replace("<link rel=\"stylesheet\" href=\"style.css\">", "<base href=\"about:srcdoc\">\n<style>\n" + css + "\n</style>");

        // The preview frame cannot sign in, so uploaded photos travel inside the page.
        foreach (var url in content.Products!.Select(p => p.ImageUrl).Distinct())
        {
            if (url is null || !url.StartsWith(SiteImages.Prefix, StringComparison.Ordinal)) continue;
            var name = url[SiteImages.Prefix.Length..];
            if (!SiteImages.IsName(name) || await images.ReadAsync(b.Subdomain, name, ct) is not { } photo) continue;
            html = html.Replace($"src=\"{url}\"", $"src=\"data:{ContentTypes.For(name)};base64,{Convert.ToBase64String(photo)}\"");
        }
        return Result<string>.Ok(html);
    }
}

public sealed class UploadSiteHandler(IBusinessRepository businesses, ISiteStorage storage, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<int>> HandleAsync(Guid businessId, Stream zip, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<int>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<int>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");

        var read = SiteArchive.Read(zip);
        if (read.Error is not null) return Result<int>.Fail(ErrorKind.Validation, read.Error);

        try
        {
            b.MarkSiteUploaded(clock.UtcNow);
            await storage.ReplaceAsync(b.Subdomain, read.Files!, ct);
            await uow.SaveChangesAsync(ct);
            return Result<int>.Ok(read.Files!.Count);
        }
        catch (DomainException ex) { return Result<int>.Fail(ErrorKind.Validation, ex.Message); }
    }
}

public sealed class ServeSiteHandler(IBusinessRepository businesses, ISiteStorage storage, IClock clock)
{
    /// <summary>Finds the live hosted site for a subdomain or custom domain, then opens the requested file.</summary>
    public async Task<StoredFile?> HandleAsync(string? subdomain, string? customDomain, string path, CancellationToken ct)
    {
        var resolved = await businesses.ResolveLiveSubdomainAsync(subdomain, customDomain, clock.UtcNow, ct);
        if (resolved is null) return null;
        path = string.IsNullOrEmpty(path) || path.EndsWith('/') ? path + "index.html" : path;
        return await storage.OpenAsync(resolved, path, ct);
    }
}
