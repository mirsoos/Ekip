using Ekip.Application.Contracts;
using Ekip.Application.DTOs.Billing;
using Ekip.Domain.Enums.Billing;

namespace Ekip.Application.Features.Billing.Commands.InitiatePayment;

public sealed record InitiatePaymentCommand(
    Guid IdempotencyKey,
    Guid UserId,
    PaymentPurpose Purpose,
    Guid ReferenceEntityId,
    PaymentGateway Gateway,
    Guid? WalletId = null,
    decimal? TopUpAmount = null,
    string? PromoCode = null,
    bool UseWalletBalance = false,
    decimal? RequestedWalletAmount = null,
    string? CallbackBaseUrl = null) : ICommand<InitiatePaymentResultDto>;