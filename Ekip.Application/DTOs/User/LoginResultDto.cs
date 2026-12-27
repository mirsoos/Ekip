using Ekip.Domain.Enums.User;

namespace Ekip.Application.DTOs.User;

public sealed record TwoFactorChallengeDto(string Token, OtpChannel Channel, OtpDispatchResultDto Dispatch);

public sealed record LoginResultDto(AuthTokensDto? Tokens, TwoFactorChallengeDto? Challenge);
