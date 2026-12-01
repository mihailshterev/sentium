using FluentValidation;
using Sentium.Core.Results;
using Sentium.Orbis.Common;

namespace Sentium.Orbis.Features.Catalog;

internal sealed class CatalogQueryValidator : AbstractValidator<CatalogQuery>
{
    public CatalogQueryValidator()
    {
        RuleFor(q => q.Q).MaximumLength(OrbisLimits.QueryMax);
        RuleFor(q => q.Language).MaximumLength(OrbisLimits.LanguageMax);
        RuleFor(q => q.Category).MaximumLength(OrbisLimits.NameMax);
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, PaginationQuery.MaxPageSize);
    }
}
