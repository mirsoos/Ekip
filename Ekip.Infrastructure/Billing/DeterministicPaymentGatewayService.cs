using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Infrastructure.Billing;

internal sealed class DeterministicPaymentGatewayService : IPaymentGatewayService
{
    public Task<GatewayRequestResult> RequestPaymentAsync(
        PaymentGateway gateway,
        decimal amount,
        string currency,
        Guid paymentId,
        string callbackUrl,
        CancellationToken cancellationToken = default)
    {
        if (gateway == PaymentGateway.InternalWallet || !Enum.IsDefined(gateway))
        {
            return Task.FromResult(new GatewayRequestResult(
                IsSuccess: false,
                AuthorityOrToken: null,
                PaymentUrl: null,
                ErrorMessage: "Unsupported external payment gateway."));
        }

        var gatewaySlug = gateway.ToString().ToLowerInvariant();
        var authority = $"{gateway.ToString().ToUpperInvariant()}_{paymentId:N}";
        var paymentUrl = $"https://sandbox.ekip.app/pay/{gatewaySlug}?authority={authority}&amount={amount:0.00}&currency={currency}";

        return Task.FromResult(new GatewayRequestResult(
            IsSuccess: true,
            AuthorityOrToken: authority,
            PaymentUrl: paymentUrl,
            ErrorMessage: null));
    }

    public Task<GatewayVerifyResult> VerifyPaymentAsync(
        PaymentGateway gateway,
        string authorityOrToken,
        decimal expectedAmount,
        string currency,
        bool isGatewayStatusOk,
        CancellationToken cancellationToken = default)
    {
        if (!isGatewayStatusOk)
        {
            return Task.FromResult(new GatewayVerifyResult(
                IsSuccess: false,
                ReferenceId: null,
                FailureReason: "Payment was canceled or rejected at the payment gateway."));
        }

        var referenceId = $"REF_{gateway.ToString().ToUpperInvariant()}_{Guid.CreateVersion7():N}";

        return Task.FromResult(new GatewayVerifyResult(
            IsSuccess: true,
            ReferenceId: referenceId,
            FailureReason: null));
    }
}