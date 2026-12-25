using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Auth;

public sealed record RequestOtpCommand(string Email);
public sealed record VerifyOtpCommand(string Email, string Code);
public sealed record RequestSignUpCodeCommand(string Name, string Email);
public sealed record VerifySignUpCodeCommand(string Name, string Email, string Code);
public sealed record AuthToken(string Token, string Email, string Role);

/// <summary>Shared by the sign-in and sign-up code steps.</summary>
internal static class OtpMail
{
    public const string SendFailed = "We could not send the code right now. Try again in a minute.";

    /// <summary>Issues a code and emails it. Returns an error result when the email could not go out.</summary>
    public static async Task<Result<bool>?> IssueAsync(
        string address, IOtpRepository otps, IOtpCodeGenerator codes, IOtpHasher hasher,
        IEmailSender email, DateTimeOffset now, IUnitOfWork uow, CancellationToken ct)
    {
        if (await otps.CountIssuedSinceAsync(address, now.AddHours(-1), ct) >= RequestOtpHandler.MaxRequestsPerHour)
            return Result<bool>.Fail(ErrorKind.Validation, "Too many codes requested. Try again later.");

        var code = codes.NewCode();
        await otps.AddAsync(EmailOtp.Issue(address, hasher.Hash(address, code), now), ct);
        await uow.SaveChangesAsync(ct);
        try { await email.SendOtpAsync(address, code, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return Result<bool>.Fail(ErrorKind.Validation, SendFailed);
        }
        return null;
    }
}

public sealed class RequestOtpHandler(
    IUserRepository users, IOtpRepository otps, IOtpCodeGenerator codes, IOtpHasher hasher,
    IEmailSender email, IClock clock, IUnitOfWork uow)
{
    public const int MaxRequestsPerHour = 5;

    /// <summary>Always succeeds from the caller's view, so unknown emails cannot be discovered.</summary>
    public async Task<Result<bool>> HandleAsync(RequestOtpCommand cmd, CancellationToken ct)
    {
        var address = User.NormalizeEmail(cmd.Email);
        if (!address.Contains('@')) return Result<bool>.Fail(ErrorKind.Validation, "A valid email is required.");

        var user = await users.GetByEmailAsync(address, ct);
        if (user is null || !user.IsActive) return Result<bool>.Ok(true);

        return await OtpMail.IssueAsync(address, otps, codes, hasher, email, clock.UtcNow, uow, ct) ?? Result<bool>.Ok(true);
    }
}

public sealed class VerifyOtpHandler(
    IUserRepository users, IOtpRepository otps, IOtpHasher hasher, ITokenService tokens,
    IClock clock, IUnitOfWork uow)
{
    public async Task<Result<AuthToken>> HandleAsync(VerifyOtpCommand cmd, CancellationToken ct)
    {
        var address = User.NormalizeEmail(cmd.Email);
        var invalid = Result<AuthToken>.Fail(ErrorKind.Unauthorized, "The code is invalid or has expired.");

        var user = await users.GetByEmailAsync(address, ct);
        var otp = await otps.GetLatestAsync(address, ct);
        if (user is null || !user.IsActive || otp is null) return invalid;

        var ok = otp.TryConsume(hasher.Hash(address, (cmd.Code ?? "").Trim()), clock.UtcNow);
        await uow.SaveChangesAsync(ct);
        return ok
            ? Result<AuthToken>.Ok(new AuthToken(tokens.Issue(user), user.Email, user.Role.ToString()))
            : invalid;
    }
}

/// <summary>Step one of signing up with a code: checks the details and emails a code to the address.</summary>
public sealed class RequestSignUpCodeHandler(
    IUserRepository users, IOtpRepository otps, IOtpCodeGenerator codes, IOtpHasher hasher,
    IEmailSender email, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<bool>> HandleAsync(RequestSignUpCodeCommand cmd, CancellationToken ct)
    {
        var address = User.NormalizeEmail(cmd.Email);
        if (string.IsNullOrWhiteSpace(cmd.Name)) return Result<bool>.Fail(ErrorKind.Validation, "Your name is required.");
        if (!address.Contains('@') || address.Length > 254) return Result<bool>.Fail(ErrorKind.Validation, "A valid email is required.");
        if (await users.GetByEmailAsync(address, ct) is not null)
            return Result<bool>.Fail(ErrorKind.Conflict, "An account with this email already exists. Sign in instead.");

        return await OtpMail.IssueAsync(address, otps, codes, hasher, email, clock.UtcNow, uow, ct) ?? Result<bool>.Ok(true);
    }
}

/// <summary>
/// Step two: the right code proves the person owns the address, and the account is created with no password.
/// They can keep signing in with a code, or an admin can give them a password later.
/// </summary>
public sealed class VerifySignUpCodeHandler(
    IUserRepository users, IOtpRepository otps, IOtpHasher hasher, ITokenService tokens,
    SignUpLimiter limiter, IClock clock, IUnitOfWork uow)
{
    public async Task<Result<AuthToken>> HandleAsync(VerifySignUpCodeCommand cmd, CancellationToken ct)
    {
        var address = User.NormalizeEmail(cmd.Email);
        var invalid = Result<AuthToken>.Fail(ErrorKind.Unauthorized, "The code is invalid or has expired.");
        var now = clock.UtcNow;

        var otp = await otps.GetLatestAsync(address, ct);
        if (otp is null) return invalid;
        if (await users.GetByEmailAsync(address, ct) is not null)
            return Result<AuthToken>.Fail(ErrorKind.Conflict, "An account with this email already exists. Sign in instead.");

        var ok = otp.TryConsume(hasher.Hash(address, (cmd.Code ?? "").Trim()), now);
        await uow.SaveChangesAsync(ct);
        if (!ok) return invalid;

        if (!limiter.TryTake(now))
            return Result<AuthToken>.Fail(ErrorKind.Validation, "Too many sign-ups right now. Try again later.");
        try
        {
            var user = User.RegisterSelf(address, cmd.Name, now);
            await users.AddAsync(user, ct);
            await uow.SaveChangesAsync(ct);
            return Result<AuthToken>.Ok(new AuthToken(tokens.Issue(user), user.Email, user.Role.ToString()));
        }
        catch (OnBazr.Domain.Common.DomainException ex)
        {
            return Result<AuthToken>.Fail(ErrorKind.Validation, ex.Message);
        }
    }
}
