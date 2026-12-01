using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.GetLinkedOAuthProviders;

public sealed record GetLinkedOAuthProvidersQuery(Guid UserId)
    : IQuery<LinkedOAuthProvidersResultDto>;