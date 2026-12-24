using System.Text.RegularExpressions;
using OnBazr.Domain.Common;

namespace OnBazr.Domain.Businesses;

public static partial class Subdomain
{
    private static readonly HashSet<string> Reserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "www", "api", "admin", "app", "mail", "ftp", "static", "assets", "cdn", "dashboard",
        "login", "support", "help", "blog", "status", "dev", "test", "staging", "root", "onbazr"
    };

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]{1,28}[a-z0-9])$")]
    private static partial Regex Pattern();

    public static string Normalize(string value) => (value ?? "").Trim().ToLowerInvariant();

    public static string Validate(string value)
    {
        var s = Normalize(value);
        if (!Pattern().IsMatch(s))
            throw new DomainException("Subdomain must be 3 to 30 characters: letters, digits and hyphens, not starting or ending with a hyphen.");
        if (s.Contains("--"))
            throw new DomainException("Subdomain cannot contain two hyphens in a row.");
        if (Reserved.Contains(s))
            throw new DomainException("That subdomain is reserved.");
        return s;
    }
}
