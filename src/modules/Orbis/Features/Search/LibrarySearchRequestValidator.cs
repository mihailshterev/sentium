using FluentValidation;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Search;

internal sealed class LibrarySearchRequestValidator : AbstractValidator<LibrarySearchRequest>
{
    public LibrarySearchRequestValidator()
    {
        RuleFor(r => r.Q).NotEmpty().MaximumLength(OrbisLimits.QueryMax);
        RuleFor(r => r.Book).MaximumLength(OrbisLimits.FileNameMax);
        RuleFor(r => r.Language).MaximumLength(OrbisLimits.LanguageMax);
        RuleFor(r => r.Limit).InclusiveBetween(1, OrbisLimits.MaxSearchResults);
    }
}
