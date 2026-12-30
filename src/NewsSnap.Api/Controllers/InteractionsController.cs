using Microsoft.AspNetCore.Mvc;

using NewsSnap.Application.Interactions;
using NewsSnap.Domain.Enums;

namespace NewsSnap.Api.Controllers;

[ApiController]
[Route("api/v1/interactions")]
public sealed class InteractionsController(IInteractionService service) : ControllerBase
{
    [HttpPost("{type}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Add(InteractionType type, InteractionRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(type))
            return UnknownType();

        var found = await service.AddAsync(type, request, ct);
        return found ? NoContent() : NotFound();
    }

    [HttpDelete("{type}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Remove(
        InteractionType type,
        [FromQuery] Guid readerId,
        [FromQuery] Guid storyId,
        CancellationToken ct)
    {
        if (!Enum.IsDefined(type))
            return UnknownType();

        await service.RemoveAsync(type, readerId, storyId, ct);
        return NoContent();
    }

    [HttpGet("counts")]
    [ProducesResponseType<InteractionCountsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<InteractionCountsDto>> Counts([FromQuery] Guid storyId, CancellationToken ct)
    {
        var counts = await service.GetCountsAsync(storyId, ct);
        return counts is null ? NotFound() : Ok(counts);
    }

    private ObjectResult UnknownType() =>
        Problem(statusCode: StatusCodes.Status400BadRequest, title: "Unknown interaction type.");
}