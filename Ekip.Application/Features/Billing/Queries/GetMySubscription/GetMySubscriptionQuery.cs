using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;

namespace Ekip.Application.Features.Billing.Queries.GetMySubscription;

public sealed record GetMySubscriptionQuery(Guid UserId) : IQuery<MySubscriptionResultDto>;