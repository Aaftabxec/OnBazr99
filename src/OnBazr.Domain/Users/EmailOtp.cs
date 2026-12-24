using OnBazr.Domain.Common;

namespace OnBazr.Domain.Users;

/// <summary>A one-time sign-in code sent to an email address. Only a hash of the code is stored.</summary>
public class EmailOtp : Entity
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private EmailOtp() { }

    public string Email { get; private set; } = "";
    public string CodeHash { get; private set; } = "";
    public DateTimeOffset ExpiresAt { get; private set; }
    public int Attempts { get; private set; }
    public DateTimeOffset? ConsumedAt { get; private set; }

    public static EmailOtp Issue(string email, string codeHash, DateTimeOffset now) => new()
    {
        Email = User.NormalizeEmail(email),
        CodeHash = codeHash,
        ExpiresAt = now + Lifetime
    };

    public bool CanBeUsed(DateTimeOffset now) =>
        ConsumedAt is null && Attempts < MaxAttempts && now < ExpiresAt;

    /// <summary>Records an attempt. Returns true only when the code matches and is still valid.</summary>
    public bool TryConsume(string candidateHash, DateTimeOffset now)
    {
        if (!CanBeUsed(now)) return false;
        Attempts++;
        if (!string.Equals(CodeHash, candidateHash, StringComparison.Ordinal)) return false;
        ConsumedAt = now;
        return true;
    }
}
