using System.IO.Compression;

namespace OnBazr.Application.Sites;

/// <summary>
/// Reads an uploaded zip into validated static files. Only whitelisted static file types are
/// accepted, so nothing uploaded can ever run on the server.
/// </summary>
public static class SiteArchive
{
    public const long MaxZipBytes = 25L * 1024 * 1024;
    public const long MaxFileBytes = 10L * 1024 * 1024;
    public const long MaxTotalBytes = 40L * 1024 * 1024;
    public const int MaxEntries = 2000;

    public static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".html", ".htm", ".css", ".js", ".mjs", ".json", ".txt", ".xml", ".svg", ".webmanifest",
        ".png", ".jpg", ".jpeg", ".gif", ".webp", ".avif", ".ico",
        ".woff", ".woff2", ".ttf", ".otf", ".mp4", ".webm", ".pdf"
    };

    public sealed record Outcome(IReadOnlyList<SiteFile>? Files, string? Error);

    public static Outcome Read(Stream zip)
    {
        if (zip.CanSeek && zip.Length > MaxZipBytes) return Fail($"The zip is larger than {MaxZipBytes / 1024 / 1024} MB.");
        try
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count > MaxEntries) return Fail($"The zip has more than {MaxEntries} entries.");

            var files = new List<SiteFile>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;

            foreach (var entry in archive.Entries)
            {
                var name = entry.FullName.Replace('\\', '/');
                if (name.EndsWith('/') || entry.Name.Length == 0) continue;
                if (name.StartsWith("__MACOSX/", StringComparison.Ordinal) || entry.Name == ".DS_Store" || entry.Name == "Thumbs.db") continue;

                var bad = BadPath(name);
                if (bad is not null) return Fail($"Invalid file path '{Clip(name)}': {bad}");
                if (!AllowedExtensions.Contains(Path.GetExtension(name)))
                    return Fail($"File type not allowed: '{Clip(name)}'. Only static files (HTML, CSS, JS, images, fonts) can be uploaded.");
                if (entry.Length > MaxFileBytes) return Fail($"'{Clip(name)}' is larger than {MaxFileBytes / 1024 / 1024} MB.");
                if (!seen.Add(name)) return Fail($"Duplicate file: '{Clip(name)}'.");

                // Never trust the declared size: read with a hard cap.
                using var s = entry.Open();
                using var ms = new MemoryStream();
                var buf = new byte[81920];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0)
                {
                    total += n;
                    if (ms.Length + n > MaxFileBytes || total > MaxTotalBytes)
                        return Fail($"The site is larger than {MaxTotalBytes / 1024 / 1024} MB once unpacked.");
                    ms.Write(buf, 0, n);
                }
                files.Add(new SiteFile(name, ms.ToArray()));
            }

            files = Flatten(files);
            if (!files.Any(f => f.Path.Equals("index.html", StringComparison.OrdinalIgnoreCase)))
                return Fail("The zip must contain an index.html at its top level.");
            return new Outcome(files, null);
        }
        catch (Exception ex) when (ex is InvalidDataException or ArgumentException or IOException or NotSupportedException)
        {
            return Fail("That file is not a valid zip archive.");
        }
    }

    private static Outcome Fail(string message) => new(null, message);
    private static string Clip(string s) => s.Length <= 80 ? s : s[..80] + "...";

    private static string? BadPath(string name)
    {
        if (name.Length > 200) return "path is too long";
        if (name.StartsWith('/') || (name.Length > 1 && name[1] == ':')) return "absolute paths are not allowed";
        if (name.Any(char.IsControl)) return "control characters are not allowed";
        foreach (var seg in name.Split('/'))
        {
            if (seg.Length == 0) return "empty path segment";
            if (seg is "." or "..") return "relative path segments are not allowed";
            if (seg.StartsWith('.')) return "hidden files are not allowed";
            if (seg.EndsWith(' ') || seg.EndsWith('.')) return "names cannot end with a space or dot";
        }
        return null;
    }

    /// <summary>If everything sits in one top-level folder (common when zipping a folder), lift it to the root.</summary>
    private static List<SiteFile> Flatten(List<SiteFile> files)
    {
        if (files.Count == 0 || files.Any(f => !f.Path.Contains('/'))) return files;
        var top = files[0].Path.Split('/')[0];
        if (!files.All(f => f.Path.StartsWith(top + "/", StringComparison.OrdinalIgnoreCase))) return files;
        return files.Select(f => new SiteFile(f.Path[(top.Length + 1)..], f.Content)).ToList();
    }
}

public static class ContentTypes
{
    public static string For(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".html" or ".htm" => "text/html; charset=utf-8",
        ".css" => "text/css; charset=utf-8",
        ".js" or ".mjs" => "text/javascript; charset=utf-8",
        ".json" or ".webmanifest" => "application/json; charset=utf-8",
        ".txt" => "text/plain; charset=utf-8",
        ".xml" => "application/xml; charset=utf-8",
        ".svg" => "image/svg+xml",
        ".png" => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".gif" => "image/gif",
        ".webp" => "image/webp",
        ".avif" => "image/avif",
        ".ico" => "image/x-icon",
        ".woff" => "font/woff",
        ".woff2" => "font/woff2",
        ".ttf" => "font/ttf",
        ".otf" => "font/otf",
        ".mp4" => "video/mp4",
        ".webm" => "video/webm",
        ".pdf" => "application/pdf",
        _ => "application/octet-stream"
    };
}
