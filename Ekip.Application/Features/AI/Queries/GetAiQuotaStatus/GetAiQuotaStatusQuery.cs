using Ekip.Application.Contracts;
using Ekip.Application.DTOs.AI;

namespace Ekip.Application.Features.AI.Queries.GetAiQuotaStatus;

public sealed record GetAiQuotaStatusQuery(Guid UserId) : IQuery<AiQuotaStatusDto>;