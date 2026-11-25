using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;
using Ekip.Application.Interfaces.Queries.Admin;
using Ekip.Domain.Errors.Admin;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.Admin.Queries.GetCurrentAdminProfile;

internal sealed class GetCurrentAdminProfileQueryHandler(IAdminQueries adminQueries)
    : IQueryHandler<GetCurrentAdminProfileQuery, AdminAccountDto>
{
    public async Task<Result<AdminAccountDto>> Handle(
        GetCurrentAdminProfileQuery request,
        CancellationToken cancellationToken)
    {
        var admin = await adminQueries.GetAdminByIdAsync(request.AdminId, cancellationToken);
        return admin is not null ? admin : AdminErrors.AccountNotFound;
    }
}