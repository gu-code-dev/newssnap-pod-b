
using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace NewsSnap.Api.Validators;

public sealed class SearchQueryValidator : AbstractValidator<SearchQuery>
{
    public SearchQueryValidator()
    {
        RuleFor(query => query.Query)
            .NotEmpty()
            .WithMessage("Search query is required.")
            .MaximumLength(200)
            .WithMessage("Search query cannot exceed 200 characters.");

        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Page size must be between 1 and 100.");

        RuleFor(query => query.Language)
            .MaximumLength(10)
            .When(query => !string.IsNullOrWhiteSpace(query.Language));
    }
}

public sealed class SearchQuery
{
    [FromQuery(Name = "q")]
    public string? Query { get; set; }

    [FromQuery(Name = "lang")]
    public string? Language { get; set; }

    public int PageSize { get; set; } = 20;
}