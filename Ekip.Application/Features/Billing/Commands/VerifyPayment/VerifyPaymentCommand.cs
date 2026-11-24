using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;

namespace Ekip.Application.Features.Billing.Commands.VerifyPayment;

public sealed record VerifyPaymentCommand(
    string AuthorityOrToken,
    bool IsGatewayStatusOk = true) : ICommand<VerifyPaymentResultDto>;