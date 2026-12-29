using Microsoft.AspNetCore.Mvc;

using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Application.Feed.Interfaces;

namespace NewsSnap.Api.Controllers;

[ApiController]
[Route("api/v1/stories")]
public sealed class StoryController : ControllerBase
{
    private readonly IStoryDetailService _storyDetailService;

    public StoryController(IStoryDetailService storyDetailService)
    {
        _storyDetailService = storyDetailService;
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(
        typeof(StoryDetailDto),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status404NotFound)]
    public async Task<ActionResult<StoryDetailDto>> GetById(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        var story = await _storyDetailService.GetByIdAsync(
            id,
            cancellationToken);

        if (story == null)
        {
            return Problem(
                title: "Story not found",
                detail: $"Story with ID '{id}' was not found.",
                statusCode: StatusCodes.Status404NotFound);
        }

        return Ok(story);
    }
}