
using FluentValidation;

using Microsoft.AspNetCore.Mvc;

namespace NewsSnap.Api.Validators;

public sealed class FeedQueryValidator : AbstractValidator<FeedQuery>
{
    public FeedQueryValidator()
    {
        RuleFor(query => query.PageSize)
            .InclusiveBetween(1, 100)
            .WithMessage("Page size must be between 1 and 100.");

        RuleFor(query => query.Language)
            .MaximumLength(10)
            .When(query => !string.IsNullOrWhiteSpace(query.Language));

        RuleFor(query => query.Cursor)
            .MaximumLength(200)
            .When(query => !string.IsNullOrWhiteSpace(query.Cursor));
    }
}

public sealed class FeedQuery
{
    public Guid? Category { get; set; }

    [FromQuery(Name = "lang")]
    public string? Language { get; set; }

    public string? Cursor { get; set; }

    public int PageSize { get; set; } = 20;
}