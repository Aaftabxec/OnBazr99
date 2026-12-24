using System.Collections.Concurrent;
using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Auth;

public sealed record LoginCommand(string Email, string Password);

public static class PasswordRules
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    /// <summary>Null when the password is acceptable, otherwise what to tell the person.</summary>
    public static string? Check(string? password) =>
        string.IsNullOrEmpty(password) ? "A password is required."
        : password.Length < MinLength ? $"The password must be at least {MinLength} characters."
        : password.Length > MaxLength ? $"The password must be at most {MaxLength} characters."
        : null;

    /// <summary>
    /// Used when a person is created or promoted by someone else. A new account always needs a password;
    /// an existing one keeps its own unless the caller is allowed to replace it and gives a new one.
    /// </summary>
    public static string? Apply(User user, string? password, IPasswordHasher hasher, bool mayReplace)
    {
        // A self-registered account was never checked, so attaching it to anything always means a fresh password:
        // whoever signed up first cannot keep a way in.
        if (user.SelfRegistered) mayReplace = true;
        var hasPassword = user.PasswordHash is not null;
        if (string.IsNullOrEmpty(password))
            return hasPassword && !user.SelfRegistered ? null
                : user.SelfRegistered ? "This email signed up on its own. Set a new password for it, and tell the person."
                : "A password is required for this login.";
        if (hasPassword && !mayReplace) return null;
        var problem = Check(password);
        if (problem is not null) return problem;
        user.SetPasswordHash(hasher.Hash(password));
        user.ClearSelfRegistered();
        return null;
    }
}

/// <summary>A stamp of the current password. It rides inside tokens, so changing a password ends old sessions.</summary>
public static class PasswordStamp
{
    public static string Of(string? passwordHash) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(passwordHash ?? "")))[..16];
}

public sealed record SignUpCommand(string Name, string Email, string Password);

/// <summary>Stops sign-ups being used to flood the database: a fixed number per hour for the whole site.</summary>
public sealed class SignUpLimiter
{
    public const int MaxPerHour = 30;
    private readonly object gate = new();
    private DateTimeOffset windowStart = DateTimeOffset.MinValue;
    private int count;

    public bool TryTake(DateTimeOffset now)
    {
        lock (gate)
        {
            if (now - windowStart >= TimeSpan.FromHours(1)) { windowStart = now; count = 0; }
            if (count >= MaxPerHour) return false;
            count++;
            return true;
        }
    }
}

public sealed class SignUpHandler(
    IUserRepository users, IPasswordHasher hasher, ITokenService tokens, SignUpLimiter limiter, IClock clock, IUnitOfWork uow)
{
    /// <summary>Creates a plain account with no access to any shop. Attaching it to a shop is up to staff or a shop owner.</summary>
    public async Task<Result<AuthToken>> HandleAsync(SignUpCommand cmd, CancellationToken ct)
    {
        var problem = PasswordRules.Check(cmd.Password);
        if (problem is not null) return Result<AuthToken>.Fail(ErrorKind.Validation, problem);
        var now = clock.UtcNow;
        if (!limiter.TryTake(now))
            return Result<AuthToken>.Fail(ErrorKind.Validation, "Too many sign-ups right now. Try again later.");

        User user;
        try
        {
            if (await users.GetByEmailAsync(cmd.Email, ct) is not null)
                return Result<AuthToken>.Fail(ErrorKind.Conflict, "An account with this email already exists. Sign in instead.");
            user = User.RegisterSelf(cmd.Email, cmd.Name, now);
            user.SetPasswordHash(hasher.Hash(cmd.Password));
            await users.AddAsync(user, ct);
            await uow.SaveChangesAsync(ct);
        }
        catch (OnBazr.Domain.Common.DomainException ex)
        {
            return Result<AuthToken>.Fail(ErrorKind.Validation, ex.Message);
        }
        return Result<AuthToken>.Ok(new AuthToken(tokens.Issue(user), user.Email, user.Role.ToString()));
    }
}

/// <summary>Slows down password guessing: too many wrong tries for one email pauses sign-in for that email.</summary>
public sealed class LoginThrottle
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan Window = TimeSpan.FromMinutes(15);
    private readonly ConcurrentDictionary<string, (int Failures, DateTimeOffset Since)> state = new();

    public bool IsLocked(string key, DateTimeOffset now) =>
        state.TryGetValue(key, out var s) && now - s.Since < Window && s.Failures >= MaxFailures;

    public void Fail(string key, DateTimeOffset now) =>
        state.AddOrUpdate(key, _ => (1, now), (_, s) => now - s.Since >= Window ? (1, now) : (s.Failures + 1, s.Since));

    public void Reset(string key) => state.TryRemove(key, out _);
}

public sealed class LoginHandler(
    IUserRepository users, IPasswordHasher hasher, ITokenService tokens, LoginThrottle throttle, IClock clock)
{
    public async Task<Result<AuthToken>> HandleAsync(LoginCommand cmd, CancellationToken ct)
    {
        var address = User.NormalizeEmail(cmd.Email);
        var now = clock.UtcNow;
        if (throttle.IsLocked(address, now))
            return Result<AuthToken>.Fail(ErrorKind.Validation, "Too many wrong attempts. Try again in 15 minutes.");

        var user = await users.GetByEmailAsync(address, ct);
        // Verified even when there is no such user, so the answer and the time taken do not reveal who has an account.
        var ok = hasher.Verify(cmd.Password ?? "", user?.PasswordHash);
        if (user is null || !user.IsActive || !ok)
        {
            throttle.Fail(address, now);
            return Result<AuthToken>.Fail(ErrorKind.Unauthorized, "The email or password is wrong.");
        }
        throttle.Reset(address);
        return Result<AuthToken>.Ok(new AuthToken(tokens.Issue(user), user.Email, user.Role.ToString()));
    }
}

/// <summary>An admin sets or resets anyone's password, for example after they forget it.</summary>
public sealed record SetPasswordCommand(string Email, string Password);

public sealed class SetPasswordHandler(IUserRepository users, IPasswordHasher hasher, IUnitOfWork uow)
{
    public async Task<Result<bool>> HandleAsync(SetPasswordCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role != UserRole.Admin)
            return Result<bool>.Fail(ErrorKind.Forbidden, "Only admins can set passwords.");
        var problem = PasswordRules.Check(cmd.Password);
        if (problem is not null) return Result<bool>.Fail(ErrorKind.Validation, problem);
        var user = await users.GetByEmailAsync(cmd.Email, ct);
        if (user is null) return Result<bool>.Fail(ErrorKind.NotFound, "No login with that email.");
        user.SetPasswordHash(hasher.Hash(cmd.Password));
        user.ClearSelfRegistered();
        await uow.SaveChangesAsync(ct);
        return Result<bool>.Ok(true);
    }
}
