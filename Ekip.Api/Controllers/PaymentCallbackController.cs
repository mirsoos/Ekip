using Ekip.Api.Extensions;
using Ekip.Api.Options;
using Ekip.Application.Features.Billing.Commands.VerifyPayment;
using Ekip.Domain.Enums.Billing;
using Ekip.Domain.Errors.Billing;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;

namespace Ekip.Api.Controllers;

[ApiController]
[Route("api/payments/callback")]
public sealed class PaymentCallbackController(
    ISender sender,
    BillingOptions billingOptions) : ControllerBase
{
    [HttpGet("{gateway}")]
    public async Task<IActionResult> HandleGatewayCallback(
        [FromRoute] string gateway,
        [FromQuery] string? authority,
        [FromQuery] string? status = "OK",
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<PaymentGateway>(gateway, ignoreCase: true, out var parsedGateway)
            || !Enum.IsDefined(parsedGateway)
            || parsedGateway == PaymentGateway.InternalWallet)
        {
            return BillingErrors.InvalidPaymentGateway.ToProblemActionResult(HttpContext);
        }

        var isOk = string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase);

        var result = await sender.Send(
            new VerifyPaymentCommand(authority ?? string.Empty, isOk),
            cancellationToken);

        var queryParams = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["gateway"] = parsedGateway.ToString().ToLowerInvariant()
        };

        if (result.IsFailure)
        {
            queryParams["status"] = "failed";
            queryParams["errorCode"] = result.Error.Code;
            return Redirect(QueryHelpers.AddQueryString(billingOptions.CallbackRedirectUri, queryParams));
        }

        var payment = result.Value;
        queryParams["paymentId"] = payment.PaymentId.ToString("D");
        queryParams["status"] = payment.Status.ToString().ToLowerInvariant();

        if (!string.IsNullOrWhiteSpace(payment.ReferenceId))
            queryParams["referenceId"] = payment.ReferenceId;

        return Redirect(QueryHelpers.AddQueryString(billingOptions.CallbackRedirectUri, queryParams));
    }
}