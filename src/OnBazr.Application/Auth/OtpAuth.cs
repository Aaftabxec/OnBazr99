using OnBazr.Application.Abstractions;
using OnBazr.Application.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Auth;

public sealed record RequestOtpCommand(string Email);
public sealed record VerifyOtpCommand(string Email, string Code);
public sealed record AuthToken(string Token, string Email, string Role);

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

        var now = clock.UtcNow;
        if (await otps.CountIssuedSinceAsync(address, now.AddHours(-1), ct) >= MaxRequestsPerHour)
            return Result<bool>.Fail(ErrorKind.Validation, "Too many codes requested. Try again later.");

        var code = codes.NewCode();
        await otps.AddAsync(EmailOtp.Issue(address, hasher.Hash(address, code), now), ct);
        await uow.SaveChangesAsync(ct);
        await email.SendOtpAsync(address, code, ct);
        return Result<bool>.Ok(true);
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
