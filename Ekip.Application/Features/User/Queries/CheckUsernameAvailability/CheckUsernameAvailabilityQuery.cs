using Ekip.Application.Contracts;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Results;
using Ekip.Domain.ValueObjects.User;

namespace Ekip.Application.Features.User.Queries.CheckUsernameAvailability;

public sealed record CheckUsernameAvailabilityQuery(string Username) : IQuery<bool>;

internal sealed class CheckUsernameAvailabilityQueryHandler(IUserQueries users)
    : IQueryHandler<CheckUsernameAvailabilityQuery, bool>
{
    public async Task<Result<bool>> Handle(CheckUsernameAvailabilityQuery request, CancellationToken ct)
    {
        var name = Username.Create(request.Username);
        if (name.IsFailure) return name.Error;
        return !await users.IsUsernameTakenAsync(name.Value, ct);
    }
}
