using System.Security.Cryptography;
using System.Text.RegularExpressions;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;

namespace OnBazr.Application.Sites;

public sealed record StoredImage(string Name, DateTimeOffset SavedAt);

/// <summary>Photos a shop uploads for its template. Kept apart from the published site, which is replaced on every save.</summary>
public interface ISiteImageStore
{
    Task SaveAsync(string subdomain, string name, byte[] content, CancellationToken ct);
    Task<byte[]?> ReadAsync(string subdomain, string name, CancellationToken ct);
    Task<IReadOnlyList<StoredImage>> ListAsync(string subdomain, CancellationToken ct);
    Task DeleteAsync(string subdomain, string name, CancellationToken ct);
}

public static partial class SiteImages
{
    public const int MaxBytes = 2 * 1024 * 1024;
    public const int MaxPerShop = 400;
    public const string Prefix = "images/";

    [GeneratedRegex(@"\A[0-9a-f]{32}\.(jpg|png|webp)\z")]
    private static partial Regex NamePattern();

    public static bool IsName(string name) => NamePattern().IsMatch(name);

    /// <summary>Judges the file by its first bytes, not its name. Returns null for anything else, including SVG.</summary>
    public static string? Extension(ReadOnlySpan<byte> b)
    {
        if (b.Length > 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return ".jpg";
        if (b.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])) return ".png";
        if (b.Length > 12 && b.StartsWith("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8)) return ".webp";
        return null;
    }

    public static string NameFor(byte[] content, string extension) =>
        Convert.ToHexStringLower(SHA256.HashData(content))[..32] + extension;
}

public sealed class UploadImageHandler(IBusinessRepository businesses, ISiteImageStore images)
{
    /// <summary>Returns the path to put in the product, for example images/abc.jpg.</summary>
    public async Task<Result<string>> HandleAsync(Guid businessId, byte[] content, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<string>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<string>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        if (content.Length > SiteImages.MaxBytes) return Result<string>.Fail(ErrorKind.Validation, "The photo is larger than 2 MB.");
        if (SiteImages.Extension(content) is not { } extension)
            return Result<string>.Fail(ErrorKind.Validation, "Only JPG, PNG or WebP photos can be uploaded.");

        var name = SiteImages.NameFor(content, extension);
        var existing = await images.ListAsync(b.Subdomain, ct);
        if (existing.Count >= SiteImages.MaxPerShop && existing.All(x => x.Name != name))
            return Result<string>.Fail(ErrorKind.Validation, "This shop has reached its photo limit. Save the site, then try again tomorrow.");

        await images.SaveAsync(b.Subdomain, name, content, ct);
        return Result<string>.Ok(SiteImages.Prefix + name);
    }
}

public sealed class GetImageHandler(IBusinessRepository businesses, ISiteImageStore images)
{
    public async Task<Result<byte[]>> HandleAsync(Guid businessId, string name, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<byte[]>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, SiteAccess.IsStaff(caller)))
            return Result<byte[]>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        var content = SiteImages.IsName(name) ? await images.ReadAsync(b.Subdomain, name, ct) : null;
        return content is null ? Result<byte[]>.Fail(ErrorKind.NotFound, "Photo not found.") : Result<byte[]>.Ok(content);
    }
}
