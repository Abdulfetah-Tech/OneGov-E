using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OneGov.Api.Http;
using OneGov.Api.Security;
using OneGov.Application.Staff;

namespace OneGov.Api.Controllers;

/// <summary>
/// Who works for which agency. Needs the user:manage permission and so a multi-factor sign-in. Platform administrators manage everyone;
/// agency administrators manage the officers and approvers of their own agency. Role changes reach existing sign-ins within minutes.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/admin")]
[Produces("application/json")]
[Authorize(Policy = PermissionPolicies.UserManage)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminController(IStaffAdminService staff) : ControllerBase
{
    [HttpGet("staff")]
    [ProducesResponseType<IReadOnlyList<StaffMemberDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        User.ToStaffPerson() is { } actor ? Ok(await staff.ListAsync(actor, cancellationToken)) : Unauthorized();

    /// <summary>The agencies the caller may assign people to.</summary>
    [HttpGet("agencies")]
    [ProducesResponseType<IReadOnlyList<AgencyDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Agencies(CancellationToken cancellationToken) =>
        User.ToStaffPerson() is { } actor ? Ok(await staff.ListAgenciesAsync(actor, cancellationToken)) : Unauthorized();

    /// <summary>Finds a registered person by exact email, to give them a staff role.</summary>
    [HttpGet("users/lookup")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Lookup([FromQuery] string email, CancellationToken cancellationToken)
    {
        var result = await staff.LookupAsync(email, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPut("users/{id:guid}/assignment")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignStaffRequest request, CancellationToken cancellationToken)
    {
        if (User.ToStaffPerson() is not { } actor)
        {
            return Unauthorized();
        }

        var result = await staff.AssignAsync(actor, id, request, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }

    [HttpPost("users/{id:guid}/disable")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Disable(Guid id, CancellationToken cancellationToken) => SetActive(id, false, cancellationToken);

    [HttpPost("users/{id:guid}/enable")]
    [ProducesResponseType<StaffMemberDto>(StatusCodes.Status200OK)]
    public Task<IActionResult> Enable(Guid id, CancellationToken cancellationToken) => SetActive(id, true, cancellationToken);

    private async Task<IActionResult> SetActive(Guid id, bool active, CancellationToken cancellationToken)
    {
        if (User.ToStaffPerson() is not { } actor)
        {
            return Unauthorized();
        }

        var result = await staff.SetActiveAsync(actor, id, active, cancellationToken);
        return result.IsSuccess ? Ok(result.Value) : this.ToProblem(result.Error!);
    }
}
