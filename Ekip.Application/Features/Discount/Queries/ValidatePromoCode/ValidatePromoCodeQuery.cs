using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Discount;

namespace Ekip.Application.Features.Discount.Queries.ValidatePromoCode;

public sealed record ValidatePromoCodeQuery(
    Guid UserId,
    string Code,
    decimal OriginalPrice) : IQuery<PromoCodePreviewDto>;