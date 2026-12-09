using OneGov.Domain.Common;

namespace OneGov.Domain.Identity;

/// <summary>An administrator or the person they are changing: who they are, which roles they hold and which agency they belong to.</summary>
public sealed record StaffPerson(Guid UserId, IReadOnlySet<string> Roles, Guid? AgencyId);

/// <summary>
/// Who may give or take away staff roles. These rules exist so that nobody can raise their own access or reach into another
/// agency, and so that one person never holds two staff roles (for example both reviewing and deciding). Pure, no I/O.
/// </summary>
public static class StaffRules
{
    public const string NotAllowed = "staff.not_allowed";
    public const string SelfChange = "staff.self_change";
    public const string InvalidRole = "staff.invalid_role";
    public const string AgencyRequired = "staff.agency_required";

    /// <summary>Everyone keeps the citizen role. A person holds at most one of these on top of it.</summary>
    public static IReadOnlyList<string> StaffRoles { get; } =
        [Roles.Officer, Roles.Approver, Roles.AgencyAdmin, Roles.PlatformAdmin];

    /// <summary>The staff roles this person may give to others. Platform administrators any; agency administrators only the case roles.</summary>
    public static IReadOnlySet<string> GrantableBy(IReadOnlySet<string> actorRoles)
    {
        if (actorRoles.Contains(Roles.PlatformAdmin))
        {
            return StaffRoles.ToHashSet(StringComparer.Ordinal);
        }

        return actorRoles.Contains(Roles.AgencyAdmin)
            ? new HashSet<string>([Roles.Officer, Roles.Approver], StringComparer.Ordinal)
            : new HashSet<string>(StringComparer.Ordinal);
    }

    /// <summary>The one staff role among these roles, or null for a citizen.</summary>
    public static string? StaffRoleOf(IEnumerable<string> roles) => roles.FirstOrDefault(role => StaffRoles.Contains(role));

    /// <param name="newRole">The staff role to give, or null to take the person's staff role away.</param>
    /// <param name="newAgencyId">The agency the person will work for. Needed for every role except platform administrator.</param>
    public static Error? CheckAssignment(StaffPerson actor, StaffPerson target, string? newRole, Guid? newAgencyId)
    {
        if (actor.UserId == target.UserId)
        {
            return new Error(SelfChange, "You cannot change your own role.");
        }

        var grantable = GrantableBy(actor.Roles);
        if (grantable.Count == 0)
        {
            return new Error(NotAllowed, "You are not allowed to manage staff.");
        }

        if (newRole is not null && !StaffRoles.Contains(newRole))
        {
            return new Error(InvalidRole, "That is not a staff role.");
        }

        if (newRole is not null && !grantable.Contains(newRole))
        {
            return new Error(NotAllowed, "You are not allowed to give that role.");
        }

        // Someone holding a role you cannot grant is out of your reach, so an agency administrator cannot touch another administrator.
        if (StaffRoleOf(target.Roles) is { } current && !grantable.Contains(current))
        {
            return new Error(NotAllowed, "You are not allowed to change this person.");
        }

        if (!actor.Roles.Contains(Roles.PlatformAdmin))
        {
            if (actor.AgencyId is null)
            {
                return new Error(NotAllowed, "You are not attached to an agency.");
            }

            if (target.AgencyId is not null && target.AgencyId != actor.AgencyId)
            {
                return new Error(NotAllowed, "This person works for another agency.");
            }

            if (newRole is not null && newAgencyId != actor.AgencyId)
            {
                return new Error(NotAllowed, "You can only assign people to your own agency.");
            }
        }

        if (newRole is Roles.Officer or Roles.Approver or Roles.AgencyAdmin && newAgencyId is null)
        {
            return new Error(AgencyRequired, "This role needs an agency.");
        }

        return null;
    }

    public static Error? CheckActiveChange(StaffPerson actor, StaffPerson target)
    {
        if (actor.UserId == target.UserId)
        {
            return new Error(SelfChange, "You cannot change your own account.");
        }

        if (actor.Roles.Contains(Roles.PlatformAdmin))
        {
            return null;
        }

        var ownStaffInAgency = actor.Roles.Contains(Roles.AgencyAdmin)
            && actor.AgencyId is not null
            && target.AgencyId == actor.AgencyId
            && StaffRoleOf(target.Roles) is null or Roles.Officer or Roles.Approver;

        return ownStaffInAgency ? null : new Error(NotAllowed, "You are not allowed to change this account.");
    }
}
