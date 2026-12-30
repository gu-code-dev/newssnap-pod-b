
using FluentValidation;

using Microsoft.AspNetCore.Mvc;

using NewsSnap.Api.Validators;
using NewsSnap.Application.Feed.DTOs;
using NewsSnap.Application.Feed.Interfaces;

namespace NewsSnap.Api.Controllers;

[ApiController]
[Route("api/v1/search")]
public sealed class SearchController : ControllerBase
{
    private readonly IStorySearchService _searchService;
    private readonly IValidator<SearchQuery> _validator;

    public SearchController(
        IStorySearchService searchService,
        IValidator<SearchQuery> validator)
    {
        _searchService = searchService;
        _validator = validator;
    }

    [HttpGet]
    [ProducesResponseType(
        typeof(IReadOnlyList<SearchResultDto>),
        StatusCodes.Status200OK)]
    [ProducesResponseType(
        typeof(ProblemDetails),
        StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<SearchResultDto>>> Search(
        [FromQuery] SearchQuery request,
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
            var results = await _searchService.SearchAsync(
                request.Query!,
                request.Language,
                request.PageSize,
                cancellationToken);

            return Ok(results);
        }
        catch (ArgumentException exception)
        {
            return Problem(
                title: "Invalid search request",
                detail: exception.Message,
                statusCode: StatusCodes.Status400BadRequest);
        }
    }
}