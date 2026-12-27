using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;

namespace Ekip.Application.Features.Billing.Queries.GetSubscriptionPlans;

public sealed record GetSubscriptionPlansQuery : IQuery<IReadOnlyList<SubscriptionPlanDto>>;