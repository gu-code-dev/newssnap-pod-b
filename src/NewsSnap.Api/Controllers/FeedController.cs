
using FluentValidation;

using Microsoft.AspNetCore.Mvc;

using NewsSnap.Api.Validators;
using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Application.Feed.Interfaces;

namespace NewsSnap.Api.Controllers;

[ApiController]
[Route("api/v1/feed")]
public sealed class FeedController : ControllerBase
{
    private readonly IFeedService _feedService;
    private readonly IValidator<FeedQuery> _validator;

    public FeedController(
        IFeedService feedService,
        IValidator<FeedQuery> validator)
    {
        _feedService = feedService;
        _validator = validator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(FeedPageDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FeedPageDto>> GetFeed(
        [FromQuery] FeedQuery request,
        CancellationToken cancellationToken = default)
    {
        var validationResult = await _validator.ValidateAsync(
            request,
            cancellationToken);

        if (!validationResult.IsValid)
        {
            foreach (var error in validationResult.Errors)
            {
                ModelState.AddModelError(
                    error.PropertyName,
                    error.ErrorMessage);
            }

            return ValidationProblem(ModelState);
        }

        try
        {
            var result = await _feedService.GetFeedAsync(
                request.Category,
                request.Language,
                request.Cursor,
                request.PageSize,
                cancellationToken);

            return Ok(result);
        }
        catch (ArgumentException exception)
        {
            return Problem(
                title: "Invalid feed request",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }
}