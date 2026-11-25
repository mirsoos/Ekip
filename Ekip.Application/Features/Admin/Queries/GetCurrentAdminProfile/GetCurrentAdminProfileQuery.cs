using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Admin;

namespace Ekip.Application.Features.Admin.Queries.GetCurrentAdminProfile;

public sealed record GetCurrentAdminProfileQuery(Guid AdminId) : IQuery<AdminAccountDto>;