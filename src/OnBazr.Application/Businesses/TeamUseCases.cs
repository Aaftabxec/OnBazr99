using OnBazr.Application.Abstractions;
using OnBazr.Application.Auth;
using OnBazr.Application.Common;
using OnBazr.Domain.Businesses;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Businesses;

public sealed record TeamMember(Guid UserId, string Email, string DisplayName, bool IsOwner);

/// <summary>The shop's logins. <paramref name="CanManage"/> is true for OnBazr staff and the shop owner only.</summary>
public sealed record TeamInfo(IReadOnlyList<TeamMember> Members, bool CanManage, int MaxLogins, string? Notice = null);

public sealed record AddTeamMemberCommand(string Email, string Name, string? Password = null);

internal static class TeamAccess
{
    public static bool IsStaff(CurrentUser u) => u.Role is UserRole.Admin or UserRole.Manager;
}

public sealed class GetTeamHandler(IBusinessRepository businesses, IUserRepository users)
{
    public async Task<Result<TeamInfo>> HandleAsync(Guid businessId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<TeamInfo>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanBeManagedBy(caller.Id, TeamAccess.IsStaff(caller)))
            return Result<TeamInfo>.Fail(ErrorKind.Forbidden, "You cannot manage this business.");
        return Result<TeamInfo>.Ok(await BuildAsync(b, caller, users, ct));
    }

    internal static async Task<TeamInfo> BuildAsync(Business b, CurrentUser caller, IUserRepository users, CancellationToken ct)
    {
        var ids = b.Members.Select(m => m.UserId).ToList();
        if (b.OwnerUserId is { } o) ids.Insert(0, o);
        var found = (await users.GetByIdsAsync(ids, ct)).ToDictionary(u => u.Id);
        var list = ids.Where(found.ContainsKey)
            .Select(id => new TeamMember(id, found[id].Email, found[id].DisplayName, id == b.OwnerUserId)).ToList();
        return new TeamInfo(list, b.CanManageTeam(caller.Id, TeamAccess.IsStaff(caller)), Business.MaxLogins);
    }
}

public sealed class AddTeamMemberHandler(
    IBusinessRepository businesses, IUserRepository users, IClock clock, IUnitOfWork uow, IEmailSender email, IPasswordHasher hasher)
{
    public async Task<Result<TeamInfo>> HandleAsync(Guid businessId, AddTeamMemberCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<TeamInfo>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanManageTeam(caller.Id, TeamAccess.IsStaff(caller)))
            return Result<TeamInfo>.Fail(ErrorKind.Forbidden, "Only the shop owner or the OnBazr team can add logins.");

        try
        {
            var now = clock.UtcNow;
            var user = await users.GetByEmailAsync(cmd.Email, ct);
            if (user is { Role: UserRole.Admin or UserRole.Manager })
                return Result<TeamInfo>.Fail(ErrorKind.Validation, "That email belongs to the OnBazr team, who already have access.");
            if (user is { IsActive: false })
                return Result<TeamInfo>.Fail(ErrorKind.Validation, "That login is switched off. Contact the OnBazr team.");
            if (user is null)
            {
                user = User.Create(cmd.Email, cmd.Name, UserRole.Owner, now);
                // A shop owner may give a new login its first password, but never change an existing person's.
                var problem = PasswordRules.Apply(user, cmd.Password, hasher, mayReplace: false);
                if (problem is not null) return Result<TeamInfo>.Fail(ErrorKind.Validation, problem);
                await users.AddAsync(user, ct);
            }
            else if (user.SelfRegistered)
            {
                // Signed up on its own and never checked: attaching it needs a fresh password, so a stranger who
                // registered this email first cannot get into the shop.
                var problem = PasswordRules.Apply(user, cmd.Password, hasher, mayReplace: false);
                if (problem is not null) return Result<TeamInfo>.Fail(ErrorKind.Validation, problem);
            }
            else if (user.PasswordHash is null)
                return Result<TeamInfo>.Fail(ErrorKind.Validation, "That login has no password yet. Ask the OnBazr team to set one first.");
            b.AddMember(user.Id, now);
            await uow.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result<TeamInfo>.Fail(ErrorKind.Validation, ex.Message);
        }
        // The login is saved first. A failed email must not undo it, so the caller is told instead.
        string? notice = null;
        try { await email.SendTeamInviteAsync(cmd.Email.Trim(), cmd.Name.Trim(), b.Name, ct); }
        catch (Exception) { notice = "The login was added, but we could not send the invite email. Please tell them their email and password."; }
        return Result<TeamInfo>.Ok((await GetTeamHandler.BuildAsync(b, caller, users, ct)) with { Notice = notice });
    }
}

public sealed class RemoveTeamMemberHandler(IBusinessRepository businesses, IUserRepository users, IUnitOfWork uow)
{
    public async Task<Result<TeamInfo>> HandleAsync(Guid businessId, Guid userId, CurrentUser caller, CancellationToken ct)
    {
        var b = await businesses.GetByIdAsync(businessId, ct);
        if (b is null) return Result<TeamInfo>.Fail(ErrorKind.NotFound, "Business not found.");
        if (!b.CanManageTeam(caller.Id, TeamAccess.IsStaff(caller)))
            return Result<TeamInfo>.Fail(ErrorKind.Forbidden, "Only the shop owner or the OnBazr team can remove logins.");
        if (userId == b.OwnerUserId)
            return Result<TeamInfo>.Fail(ErrorKind.Validation, "The owner login cannot be removed.");
        if (!b.RemoveMember(userId))
            return Result<TeamInfo>.Fail(ErrorKind.NotFound, "That person is not on this shop's team.");
        await uow.SaveChangesAsync(ct);
        return Result<TeamInfo>.Ok(await GetTeamHandler.BuildAsync(b, caller, users, ct));
    }
}
