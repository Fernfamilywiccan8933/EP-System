using EProcurement.Application.Bids;
using EProcurement.Application.Rbac;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EProcurement.Api.Controllers;

[ApiController]
[Authorize(Policy = PermissionNames.EntityScoringRunOfficial)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/entities/{governmentEntityId:guid}/tenders/{tenderId:guid}/official-scoring")]
public sealed class OfficialScoringController(IOfficialScoringService scoring) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(new { run = await scoring.GetAsync(governmentEntityId, tenderId, cancellationToken) });

    [HttpPost]
    public async Task<ActionResult<OfficialScores>> Run(Guid governmentEntityId, Guid tenderId, CancellationToken cancellationToken) =>
        Ok(await scoring.RunAsync(governmentEntityId, tenderId, cancellationToken));
}
