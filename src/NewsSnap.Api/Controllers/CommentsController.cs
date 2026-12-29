using Microsoft.AspNetCore.Mvc;

using NewsSnap.Application.Comments;

namespace NewsSnap.Api.Controllers;

[ApiController]
[Route("api/v1")]
public sealed class CommentsController(ICommentService service) : ControllerBase
{
    [HttpPost("stories/{storyId:guid}/comments")]
    [ProducesResponseType<CommentDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentDto>> Create(
        Guid storyId,
        CreateCommentRequest request,
        CancellationToken ct)
    {
        var dto = await service.CreateAsync(storyId, request, ct);
        if (dto is null)
            return NotFound();

        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    [HttpGet("stories/{storyId:guid}/comments")]
    [ProducesResponseType<CommentPageDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentPageDto>> List(
        Guid storyId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var result = await service.ListAsync(storyId, page, pageSize, ct);
        return result is null ? NotFound() : Ok(result);
    }

    [HttpGet("comments/{id:guid}")]
    [ProducesResponseType<CommentDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentDto>> GetById(Guid id, CancellationToken ct)
    {
        var dto = await service.GetByIdAsync(id, ct);
        return dto is null ? NotFound() : Ok(dto);
    }

    [HttpDelete("comments/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var found = await service.RemoveAsync(id, ct);
        return found ? NoContent() : NotFound();
    }
}