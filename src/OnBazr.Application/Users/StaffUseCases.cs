using OnBazr.Application.Abstractions;
using OnBazr.Application.Auth;
using OnBazr.Application.Common;
using OnBazr.Domain.Common;
using OnBazr.Domain.Users;

namespace OnBazr.Application.Users;

public sealed record StaffMember(Guid Id, string Email, string DisplayName, string Role, bool IsActive);
public sealed record StaffList(IReadOnlyList<StaffMember> Members, string? Notice = null);
public sealed record AddStaffCommand(string Email, string Name, string Role, string? Password = null);
public sealed record UpdateStaffCommand(string Name, string Role, bool IsActive);

/// <summary>Only admins manage staff. Managers can add customers but not colleagues.</summary>
internal static class StaffRules
{
    public const string Forbidden = "Only admins can manage staff.";

    public static bool TryParseRole(string? text, out UserRole role)
    {
        role = text == nameof(UserRole.Admin) ? UserRole.Admin : UserRole.Manager;
        return text is nameof(UserRole.Admin) or nameof(UserRole.Manager);
    }

    public static async Task<StaffList> ListAsync(IUserRepository users, string? notice, CancellationToken ct) =>
        new((await users.ListStaffAsync(ct))
            .Select(u => new StaffMember(u.Id, u.Email, u.DisplayName, u.Role.ToString(), u.IsActive)).ToList(), notice);
}

public sealed class ListStaffHandler(IUserRepository users)
{
    public async Task<Result<StaffList>> HandleAsync(CurrentUser caller, CancellationToken ct) =>
        caller.Role != UserRole.Admin
            ? Result<StaffList>.Fail(ErrorKind.Forbidden, StaffRules.Forbidden)
            : Result<StaffList>.Ok(await StaffRules.ListAsync(users, null, ct));
}

public sealed class AddStaffHandler(IUserRepository users, IClock clock, IUnitOfWork uow, IEmailSender email, IPasswordHasher hasher)
{
    public async Task<Result<StaffList>> HandleAsync(AddStaffCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role != UserRole.Admin) return Result<StaffList>.Fail(ErrorKind.Forbidden, StaffRules.Forbidden);
        if (!StaffRules.TryParseRole(cmd.Role, out var role))
            return Result<StaffList>.Fail(ErrorKind.Validation, "Choose Admin or Manager.");

        User? user;
        var wasCustomer = false;
        try
        {
            user = await users.GetByEmailAsync(cmd.Email, ct);
            if (user is { IsStaff: true })
                return Result<StaffList>.Fail(ErrorKind.Conflict, "That person is already on the staff list. Change them there.");
            var isNew = user is null;
            user ??= User.Create(cmd.Email, cmd.Name, role, clock.UtcNow);
            // Staff are trusted with every shop, so an admin's password always replaces whatever the account had.
            // Checked before anything is changed or added, so a refused request leaves no trace.
            var problem = PasswordRules.Apply(user, cmd.Password, hasher, mayReplace: true);
            if (problem is not null) return Result<StaffList>.Fail(ErrorKind.Validation, problem);
            if (isNew) await users.AddAsync(user, ct);
            else
            {
                wasCustomer = true;
                user.ChangeRole(role);
                user.Activate();
            }
            await uow.SaveChangesAsync(ct);
        }
        catch (DomainException ex)
        {
            return Result<StaffList>.Fail(ErrorKind.Validation, ex.Message);
        }

        // Saved first: a failed email must not undo the change.
        var notes = new List<string>();
        if (wasCustomer) notes.Add("This email already had a customer login. It now has staff access to every shop.");
        try { await email.SendStaffInviteAsync(user.Email, user.DisplayName, role.ToString(), ct); }
        catch (Exception) { notes.Add("We could not send the invite email. Please tell them their email and password."); }
        return Result<StaffList>.Ok(await StaffRules.ListAsync(users, notes.Count == 0 ? null : string.Join(" ", notes), ct));
    }
}

/// <summary>
/// Takes someone off the staff list. Their login stays as an ordinary account, because it may own a shop or appear on
/// payment records, but it loses access to every shop at once (the sign-in check compares the role on every request).
/// </summary>
public sealed class RemoveStaffHandler(IUserRepository users, IUnitOfWork uow)
{
    public async Task<Result<StaffList>> HandleAsync(Guid userId, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role != UserRole.Admin) return Result<StaffList>.Fail(ErrorKind.Forbidden, StaffRules.Forbidden);
        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || !user.IsStaff) return Result<StaffList>.Fail(ErrorKind.NotFound, "Staff member not found.");
        // Nobody removes themselves, so an admin always remains.
        if (user.Id == caller.Id)
            return Result<StaffList>.Fail(ErrorKind.Validation, "You cannot remove yourself. Ask another admin.");

        user.ChangeRole(UserRole.Owner);
        await uow.SaveChangesAsync(ct);
        return Result<StaffList>.Ok(await StaffRules.ListAsync(users, null, ct));
    }
}

public sealed class UpdateStaffHandler(IUserRepository users, IUnitOfWork uow)
{
    public async Task<Result<StaffList>> HandleAsync(Guid userId, UpdateStaffCommand cmd, CurrentUser caller, CancellationToken ct)
    {
        if (caller.Role != UserRole.Admin) return Result<StaffList>.Fail(ErrorKind.Forbidden, StaffRules.Forbidden);
        if (!StaffRules.TryParseRole(cmd.Role, out var role))
            return Result<StaffList>.Fail(ErrorKind.Validation, "Choose Admin or Manager.");

        var user = await users.GetByIdAsync(userId, ct);
        if (user is null || !user.IsStaff) return Result<StaffList>.Fail(ErrorKind.NotFound, "Staff member not found.");
        // Nobody can demote or switch off their own account, so an active admin always remains.
        if (user.Id == caller.Id && (role != user.Role || !cmd.IsActive))
            return Result<StaffList>.Fail(ErrorKind.Validation, "You cannot change your own role or switch yourself off. Ask another admin.");

        try { user.Rename(cmd.Name); }
        catch (DomainException ex) { return Result<StaffList>.Fail(ErrorKind.Validation, ex.Message); }
        user.ChangeRole(role);
        if (cmd.IsActive) user.Activate(); else user.Deactivate();
        await uow.SaveChangesAsync(ct);
        return Result<StaffList>.Ok(await StaffRules.ListAsync(users, null, ct));
    }
}
