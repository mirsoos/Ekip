using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetLinkedOAuthProviders;

internal sealed class GetLinkedOAuthProvidersQueryHandler(
    IUserQueries userQueries) : IQueryHandler<GetLinkedOAuthProvidersQuery, LinkedOAuthProvidersResultDto>
{
    public async Task<Result<LinkedOAuthProvidersResultDto>> Handle(
        GetLinkedOAuthProvidersQuery request,
        CancellationToken cancellationToken)
    {
        var result = await userQueries.GetLinkedOAuthProvidersAsync(request.UserId, cancellationToken);
        return result is null
            ? UserErrors.UserNotFound
            : result;
    }
}