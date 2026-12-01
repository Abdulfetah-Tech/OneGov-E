using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OneGov.Api.Http;
using OneGov.Application.Identity;

namespace OneGov.Api.Controllers;

/// <summary>The signed-in user's own profile, roles and effective permissions.</summary>
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/me")]
[Produces("application/json")]
[Authorize]
public sealed class MeController(IAuthService auth) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<UserProfileDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (User.GetUserId() is not { } userId)
        {
            return Unauthorized();
        }

        var result = await auth.GetProfileAsync(userId, cancellationToken);

        // Whether THIS sign-in used a second factor, which staff need before they can see applications.
        return result.IsSuccess
            ? Ok(result.Value with { MfaSession = User.HasClaim("amr", "otp") })
            : this.ToProblem(result.Error!);
    }
}
