using Ekip.Application.Contracts;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Domain.Results;
using Ekip.Domain.Errors.User;

namespace Ekip.Application.Features.User.Queries.GetSecuritySettings;

public sealed record SecuritySettingsDto(bool TwoFactorEnabled, bool HasEmail, bool HasPhone);

public sealed record GetSecuritySettingsQuery(Guid UserId) : IQuery<SecuritySettingsDto>;

internal sealed class GetSecuritySettingsQueryHandler(IUserRepository users)
    : IQueryHandler<GetSecuritySettingsQuery, SecuritySettingsDto>
{
    public async Task<Result<SecuritySettingsDto>> Handle(GetSecuritySettingsQuery request, CancellationToken ct)
    {
        var account = await users.GetAccountByIdAsync(request.UserId, ct);
        if (account is null) return UserErrors.UserNotFound;
        return new SecuritySettingsDto(account.TwoFactorEnabled, account.Email is not null, account.PhoneNumber is not null);
    }
}
