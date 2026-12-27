using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Domain.Errors.User;
using Ekip.Domain.Results;

namespace Ekip.Application.Features.User.Queries.GetMyFaceVerificationStatus;

internal sealed class GetMyFaceVerificationStatusQueryHandler(
    IUserQueries userQueries) : IQueryHandler<GetMyFaceVerificationStatusQuery, FaceVerificationStatusResultDto>
{
    public async Task<Result<FaceVerificationStatusResultDto>> Handle(
        GetMyFaceVerificationStatusQuery request,
        CancellationToken cancellationToken)
    {
        var status = await userQueries.GetFaceVerificationStatusAsync(request.UserId, cancellationToken);
        if (status is null)
            return UserErrors.UserNotFound;

        return status;
    }
}