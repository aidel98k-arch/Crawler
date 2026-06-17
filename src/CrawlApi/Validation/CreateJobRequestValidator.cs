using CrawlApi.Contracts;
using FluentValidation;

namespace CrawlApi.Validation;

/// <summary>
/// Validates <see cref="CreateJobRequest"/>: the URL must be a well-formed absolute
/// http/https address, and <c>maxDepth</c> (when supplied) must be 1–5. A null
/// <c>maxDepth</c> is allowed and defaults to 2 at persistence time.
/// </summary>
public sealed class CreateJobRequestValidator : AbstractValidator<CreateJobRequest>
{
    public CreateJobRequestValidator()
    {
        RuleFor(x => x.Url)
            .NotEmpty().WithMessage("url is required.")
            .Must(BeAbsoluteHttpUrl).WithMessage("url must be an absolute http or https URL.");

        RuleFor(x => x.MaxDepth!.Value)
            .InclusiveBetween(1, 5).WithMessage("maxDepth must be between 1 and 5.")
            .When(x => x.MaxDepth.HasValue);
    }

    private static bool BeAbsoluteHttpUrl(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
}
