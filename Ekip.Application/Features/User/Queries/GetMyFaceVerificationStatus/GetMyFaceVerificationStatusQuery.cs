using Ekip.Application.Contracts;
using Ekip.Application.DTOs.User;

namespace Ekip.Application.Features.User.Queries.GetMyFaceVerificationStatus;

public sealed record GetMyFaceVerificationStatusQuery(Guid UserId) : IQuery<FaceVerificationStatusResultDto>;