using OnBazr.Domain.Common;

namespace OnBazr.Domain.Users;

public enum UserRole { Owner = 0, Manager = 1, Admin = 2 }

public class User : Entity
{
    private User() { }

    public string Email { get; private set; } = "";
    public string DisplayName { get; private set; } = "";
    public UserRole Role { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; private set; }
    /// <summary>Salted password hash. Null until someone sets a password, which means the account cannot sign in yet.</summary>
    public string? PasswordHash { get; private set; }

    /// <summary>
    /// True for accounts that signed themselves up. Nobody has checked the email belongs to them, so such an account
    /// has no access to any shop until someone with authority attaches it and sets a fresh password.
    /// </summary>
    public bool SelfRegistered { get; private set; }

    public void SetPasswordHash(string hash)
    {
        if (string.IsNullOrWhiteSpace(hash)) throw new DomainException("A password hash is required.");
        PasswordHash = hash;
    }

    public static User RegisterSelf(string email, string displayName, DateTimeOffset now)
    {
        var user = Create(email, displayName, UserRole.Owner, now);
        user.SelfRegistered = true;
        return user;
    }

    public void ClearSelfRegistered() => SelfRegistered = false;

    public static User Create(string email, string displayName, UserRole role, DateTimeOffset now)
    {
        email = NormalizeEmail(email);
        if (!email.Contains('@') || email.Length > 254)
            throw new DomainException("A valid email address is required.");
        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainException("A display name is required.");
        return new User { Email = email, DisplayName = displayName.Trim(), Role = role, CreatedAt = now };
    }

    public static string NormalizeEmail(string email) => (email ?? "").Trim().ToLowerInvariant();

    public bool IsStaff => Role is UserRole.Admin or UserRole.Manager;

    public void Rename(string displayName)
    {
        if (string.IsNullOrWhiteSpace(displayName)) throw new DomainException("A display name is required.");
        if (displayName.Trim().Length > 120) throw new DomainException("A name can be at most 120 characters.");
        DisplayName = displayName.Trim();
    }

    public void ChangeRole(UserRole role) => Role = role;

    public void Deactivate() => IsActive = false;
    public void Activate() => IsActive = true;
}
