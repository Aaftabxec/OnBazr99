using OnBazr.Application.Sites;

namespace OnBazr.Infrastructure.Services;

public sealed class SiteStorageOptions { public string Root { get; set; } = "sites-data"; }

/// <summary>Stores each site in its own folder under the root. Swap for blob storage behind ISiteStorage later.</summary>
public sealed class LocalSiteStorage(Microsoft.Extensions.Options.IOptions<SiteStorageOptions> options) : ISiteStorage, ISiteImageStore
{
    private string Root => Path.GetFullPath(options.Value.Root);

    private string SiteDir(string subdomain)
    {
        if (subdomain.Any(c => !(char.IsAsciiLetterOrDigit(c) || c == '-'))) throw new ArgumentException("Bad subdomain.");
        return Path.Combine(Root, subdomain);
    }

    public async Task ReplaceAsync(string subdomain, IReadOnlyList<SiteFile> files, CancellationToken ct)
    {
        var final = SiteDir(subdomain);
        var temp = final + ".new-" + Guid.NewGuid().ToString("N")[..8];
        var old = final + ".old-" + Guid.NewGuid().ToString("N")[..8];
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(temp);
        try
        {
            foreach (var f in files)
            {
                var target = Path.GetFullPath(Path.Combine(temp, f.Path));
                if (!target.StartsWith(Path.GetFullPath(temp) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    throw new InvalidOperationException("Path escapes the site folder.");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                await File.WriteAllBytesAsync(target, f.Content, ct);
            }
            if (Directory.Exists(final)) Directory.Move(final, old);
            Directory.Move(temp, final);
            if (Directory.Exists(old)) Directory.Delete(old, true);
        }
        catch
        {
            if (Directory.Exists(temp)) Directory.Delete(temp, true);
            if (Directory.Exists(old) && !Directory.Exists(final)) Directory.Move(old, final);
            throw;
        }
    }

    // "_images" can never clash with a shop: subdomains have no underscores.
    private string ImagePath(string subdomain, string name)
    {
        if (!SiteImages.IsName(name)) throw new ArgumentException("Bad image name.");
        return Path.Combine(Root, "_images", Path.GetFileName(SiteDir(subdomain)), name);
    }

    public async Task SaveAsync(string subdomain, string name, byte[] content, CancellationToken ct)
    {
        var path = ImagePath(subdomain, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, content, ct);
    }

    public async Task<byte[]?> ReadAsync(string subdomain, string name, CancellationToken ct)
    {
        var path = ImagePath(subdomain, name);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, ct) : null;
    }

    public Task<IReadOnlyList<StoredImage>> ListAsync(string subdomain, CancellationToken ct)
    {
        var dir = new DirectoryInfo(Path.Combine(Root, "_images", Path.GetFileName(SiteDir(subdomain))));
        IReadOnlyList<StoredImage> list = dir.Exists
            ? dir.GetFiles().Select(f => new StoredImage(f.Name, f.LastWriteTimeUtc)).ToList() : [];
        return Task.FromResult(list);
    }

    public Task DeleteAsync(string subdomain, string name, CancellationToken ct)
    {
        File.Delete(ImagePath(subdomain, name));
        return Task.CompletedTask;
    }

    public Task DeleteAllAsync(string subdomain, CancellationToken ct)
    {
        foreach (var dir in new[] { SiteDir(subdomain), Path.Combine(Root, "_images", Path.GetFileName(SiteDir(subdomain))) })
            if (Directory.Exists(dir)) Directory.Delete(dir, true);
        return Task.CompletedTask;
    }

    public Task<StoredFile?> OpenAsync(string subdomain, string path, CancellationToken ct)
    {
        var dir = Path.GetFullPath(SiteDir(subdomain));
        var full = Path.GetFullPath(Path.Combine(dir, path.Replace('/', Path.DirectorySeparatorChar)));
        if (!full.StartsWith(dir + Path.DirectorySeparatorChar, StringComparison.Ordinal) || !File.Exists(full))
            return Task.FromResult<StoredFile?>(null);
        if (!SiteArchive.AllowedExtensions.Contains(Path.GetExtension(full))) return Task.FromResult<StoredFile?>(null);
        var info = new FileInfo(full);
        return Task.FromResult<StoredFile?>(new StoredFile(
            new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, true),
            ContentTypes.For(full), info.Length, info.LastWriteTimeUtc));
    }
}
