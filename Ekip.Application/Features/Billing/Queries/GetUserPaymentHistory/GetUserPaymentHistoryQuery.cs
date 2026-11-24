using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.Features.Billing.Queries.GetUserPaymentHistory;

public sealed record GetUserPaymentHistoryQuery(
    Guid UserId,
    PaymentStatus? Status = null,
    string? Cursor = null,
    int PageSize = 20) : IQuery<CursorPagedResult<PaymentTransactionDto>>;