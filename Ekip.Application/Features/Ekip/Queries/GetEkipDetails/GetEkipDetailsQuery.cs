using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Ekip;

namespace Ekip.Application.Features.Ekip.Queries.GetEkipDetails;

public sealed record GetEkipDetailsQuery(
    Guid EkipId,
    Guid? ViewerUserId = null) : IQuery<EkipDetailsDto>;