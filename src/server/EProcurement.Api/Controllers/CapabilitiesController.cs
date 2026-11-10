using EProcurement.Application.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/me")]
public sealed class CapabilitiesController(IDiscoveryService discovery) : ControllerBase
{
    [HttpGet("capabilities")]
    public async Task<ActionResult<CapabilitiesResponse>> Get(CancellationToken cancellationToken) =>
        Ok(await discovery.GetCapabilitiesAsync(cancellationToken));
}
