using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.Interfaces;

public sealed record GatewayRequestResult(
    bool IsSuccess,
    string? AuthorityOrToken,
    string? PaymentUrl,
    string? ErrorMessage);

public sealed record GatewayVerifyResult(
    bool IsSuccess,
    string? ReferenceId,
    string? FailureReason);

public interface IPaymentGatewayService
{
    Task<GatewayRequestResult> RequestPaymentAsync(
        PaymentGateway gateway,
        decimal amount,
        string currency,
        Guid paymentId,
        string callbackUrl,
        CancellationToken cancellationToken = default);

    Task<GatewayVerifyResult> VerifyPaymentAsync(
        PaymentGateway gateway,
        string authorityOrToken,
        decimal expectedAmount,
        string currency,
        bool isGatewayStatusOk,
        CancellationToken cancellationToken = default);
}