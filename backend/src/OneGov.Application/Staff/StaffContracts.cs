using FluentValidation;
using OneGov.Application.Applications;
using OneGov.Domain.Common;
using OneGov.Domain.Identity;

namespace OneGov.Application.Staff;

public static class StaffErrors
{
    public const string NotFound = "staff.not_found";
    public const string AgencyNotFound = "staff.agency_not_found";
    public const string InvalidRequest = "staff.invalid_request";
}

public sealed record StaffMemberDto(
    Guid Id, string Email, string DisplayName, string? Role, Guid? AgencyId, bool IsActive, bool MfaEnabled);

public sealed record AgencyDto(Guid Id, string Code, LocalizedTextDto Name);

/// <param name="Role">officer, approver, agency_admin or platform_admin; null takes the staff role away.</param>
public sealed record AssignStaffRequest(string? Role, Guid? AgencyId);

public sealed class AssignStaffRequestValidator : AbstractValidator<AssignStaffRequest>
{
    public AssignStaffRequestValidator() => RuleFor(r => r.Role).MaximumLength(32);
}

/// <summary>
/// Managing who works for which agency. Needs the user:manage permission, which means a multi-factor sign-in.
/// Platform administrators manage everyone; agency administrators manage officers and approvers of their own agency.
/// </summary>
public interface IStaffAdminService
{
    Task<IReadOnlyList<StaffMemberDto>> ListAsync(StaffPerson actor, CancellationToken cancellationToken);

    /// <summary>The agencies the caller may assign people to: all of them for a platform administrator, their own for an agency administrator.</summary>
    Task<IReadOnlyList<AgencyDto>> ListAgenciesAsync(StaffPerson actor, CancellationToken cancellationToken);

    /// <summary>Finds a registered person by their exact email address, so they can be given a staff role.</summary>
    Task<Result<StaffMemberDto>> LookupAsync(string email, CancellationToken cancellationToken);

    Task<Result<StaffMemberDto>> AssignAsync(
        StaffPerson actor, Guid userId, AssignStaffRequest request, CancellationToken cancellationToken);

    /// <summary>Disables or re-enables an account. Disabling also ends the person's sessions.</summary>
    Task<Result<StaffMemberDto>> SetActiveAsync(
        StaffPerson actor, Guid userId, bool active, CancellationToken cancellationToken);
}
