using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetMyAccountOverview;

internal sealed class GetMyAccountOverviewQueryHandler(
    IUserQueries userQueries) : IQueryHandler<GetMyAccountOverviewQuery, MyAccountOverviewDto>
{
    public async Task<Result<MyAccountOverviewDto>> Handle(
        GetMyAccountOverviewQuery request,
        CancellationToken cancellationToken)
    {
        var overview = await userQueries.GetMyAccountOverviewAsync(request.UserId, cancellationToken);
        if (overview is null)
            return UserErrors.UserNotFound;

        return overview;
    }
}