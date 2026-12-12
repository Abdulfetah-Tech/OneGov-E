using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OneGov.Application.Applications;
using OneGov.Application.Audit;
using OneGov.Application.Staff;
using OneGov.Domain.Common;
using OneGov.Domain.Identity;
using OneGov.Infrastructure.Identity;
using OneGov.Infrastructure.Persistence;

namespace OneGov.Infrastructure.Services;

public sealed class StaffAdminService(
    UserManager<ApplicationUser> users,
    OneGovDbContext db,
    IAuditLog audit,
    TimeProvider timeProvider,
    IValidator<AssignStaffRequest> assignValidator) : IStaffAdminService
{
    public async Task<IReadOnlyList<StaffMemberDto>> ListAsync(StaffPerson actor, CancellationToken cancellationToken)
    {
        var platform = actor.Roles.Contains(Roles.PlatformAdmin);
        if (!platform && (actor.AgencyId is null || !actor.Roles.Contains(Roles.AgencyAdmin)))
        {
            return [];
        }

        var staffRoles = StaffRules.StaffRoles.ToArray();
        var query =
            from u in db.Users.AsNoTracking()
            join ur in db.UserRoles on u.Id equals ur.UserId
            join r in db.Roles on ur.RoleId equals r.Id
            where staffRoles.Contains(r.Name!)
            select new { u.Id, u.Email, u.DisplayName, Role = r.Name, u.AgencyId, u.IsActive, u.TwoFactorEnabled };

        if (!platform)
        {
            var agencyId = actor.AgencyId;
            query = query.Where(x => x.AgencyId == agencyId);
        }

        var rows = await query.OrderBy(x => x.Email).ToListAsync(cancellationToken);
        return rows
            .Select(x => new StaffMemberDto(x.Id, x.Email ?? string.Empty, x.DisplayName, x.Role, x.AgencyId, x.IsActive, x.TwoFactorEnabled))
            .ToList();
    }

    public async Task<IReadOnlyList<AgencyDto>> ListAgenciesAsync(StaffPerson actor, CancellationToken cancellationToken)
    {
        var platform = actor.Roles.Contains(Roles.PlatformAdmin);
        if (!platform && (actor.AgencyId is null || !actor.Roles.Contains(Roles.AgencyAdmin)))
        {
            return [];
        }

        var query = db.Agencies.AsNoTracking();
        if (!platform)
        {
            var own = actor.AgencyId;
            query = query.Where(a => a.Id == own);
        }

        var agencies = await query.OrderBy(a => a.Code).ToListAsync(cancellationToken);
        return agencies
            .Select(a => new AgencyDto(a.Id, a.Code, new LocalizedTextDto(a.Name.En, a.Name.Get("am"), a.Name.Get("om"))))
            .ToList();
    }

    public async Task<Result<StaffMemberDto>> LookupAsync(string email, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 254)
        {
            return Result<StaffMemberDto>.Failure(StaffErrors.InvalidRequest, "Enter an email address.");
        }

        var user = await users.FindByEmailAsync(email.Trim());
        return user is null ? NotFound() : Result<StaffMemberDto>.Success(await ToDtoAsync(user));
    }

    public async Task<Result<StaffMemberDto>> AssignAsync(
        StaffPerson actor, Guid userId, AssignStaffRequest request, CancellationToken cancellationToken)
    {
        var validation = await assignValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
        {
            return Result<StaffMemberDto>.Failure(
                StaffErrors.InvalidRequest, string.Join(" ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return NotFound();
        }

        var roles = await users.GetRolesAsync(user);
        var target = new StaffPerson(user.Id, roles.ToHashSet(StringComparer.Ordinal), user.AgencyId);

        // An agency administrator always works inside their own agency, so the agency may be left out.
        var agencyId = request.AgencyId;
        if (request.Role is not null && !actor.Roles.Contains(Roles.PlatformAdmin))
        {
            agencyId ??= actor.AgencyId;
        }

        var denied = StaffRules.CheckAssignment(actor, target, request.Role, agencyId);
        if (denied is not null)
        {
            return Result<StaffMemberDto>.Failure(denied);
        }

        if (!user.IsActive)
        {
            return Result<StaffMemberDto>.Failure(StaffRules.NotAllowed, "This account is disabled.");
        }

        if (agencyId is { } id && request.Role is not null && !await db.Agencies.AnyAsync(a => a.Id == id, cancellationToken))
        {
            return Result<StaffMemberDto>.Failure(StaffErrors.AgencyNotFound, "That agency does not exist.");
        }

        var current = StaffRules.StaffRoleOf(roles);
        if (current is not null && current != request.Role)
        {
            await users.RemoveFromRoleAsync(user, current);
        }

        if (request.Role is not null && current != request.Role)
        {
            await users.AddToRoleAsync(user, request.Role);
        }

        user.AgencyId = (request.Role is null or Roles.PlatformAdmin) ? null : agencyId;
        await users.UpdateAsync(user);

        await audit.AppendAsync(
            actor.UserId.ToString(), "admin.role_assigned", $"user:{user.Id}", $"role={request.Role ?? "none"}", cancellationToken);
        return Result<StaffMemberDto>.Success(await ToDtoAsync(user));
    }

    public async Task<Result<StaffMemberDto>> SetActiveAsync(
        StaffPerson actor, Guid userId, bool active, CancellationToken cancellationToken)
    {
        var user = await users.FindByIdAsync(userId.ToString());
        if (user is null)
        {
            return NotFound();
        }

        var roles = await users.GetRolesAsync(user);
        var target = new StaffPerson(user.Id, roles.ToHashSet(StringComparer.Ordinal), user.AgencyId);
        var denied = StaffRules.CheckActiveChange(actor, target);
        if (denied is not null)
        {
            return Result<StaffMemberDto>.Failure(denied);
        }

        user.IsActive = active;
        await users.UpdateAsync(user);

        if (!active)
        {
            // Without this the person could keep refreshing a session that was opened before the account was disabled.
            var now = (DateTimeOffset?)timeProvider.GetUtcNow();
            await db.RefreshTokens
                .Where(t => t.UserId == user.Id && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
        }

        await audit.AppendAsync(
            actor.UserId.ToString(), active ? "admin.user_enabled" : "admin.user_disabled", $"user:{user.Id}", null, cancellationToken);
        return Result<StaffMemberDto>.Success(await ToDtoAsync(user));
    }

    private async Task<StaffMemberDto> ToDtoAsync(ApplicationUser user) =>
        new(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            StaffRules.StaffRoleOf(await users.GetRolesAsync(user)),
            user.AgencyId,
            user.IsActive,
            user.TwoFactorEnabled);

    private static Result<StaffMemberDto> NotFound() =>
        Result<StaffMemberDto>.Failure(StaffErrors.NotFound, "No such person.");
}
