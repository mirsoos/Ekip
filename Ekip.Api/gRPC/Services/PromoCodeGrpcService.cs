using System.Globalization;
using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Discount;
using Ekip.Application.Features.Discount.Commands.ConsumePromoCode;
using Ekip.Application.Features.Discount.Commands.CreatePromoCode;
using Ekip.Application.Features.Discount.Queries.ValidatePromoCode;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class PromoCodeGrpcService(ISender sender) : PromoCodeGrpc.PromoCodeGrpcBase
{
    [Authorize(Policy = AdminAuthConstants.CommercialOrAbovePolicy)]
    public override async Task<CreatePromoCodeGrpcResponse> CreatePromoCode(
        CreatePromoCodeGrpcRequest request,
        ServerCallContext context)
    {
        var command = new CreatePromoCodeCommand(
            Code: request.Code,
            DiscountPercent: request.DiscountPercent,
            MaxUses: request.MaxUses,
            ExpiresAtUtc: ParseUtcDateTime(request.ExpiresAtUtc),
            MaxDiscountAmount: ParseOptionalDecimal(request.HasMaxDiscountAmount, request.MaxDiscountAmount),
            TargetUserId: ParseOptionalGuid(request.HasTargetUserId, request.TargetUserId));

        var result = await sender.Send(command, context.CancellationToken);
        var promoId = result.GetValueOrThrowRpc();

        return new CreatePromoCodeGrpcResponse { PromoCodeId = promoId.ToString("D") };
    }

    [Authorize]
    public override async Task<ConsumePromoCodeGrpcResponse> ConsumePromoCode(
        ConsumePromoCodeGrpcRequest request,
        ServerCallContext context)
    {
        var command = new ConsumePromoCodeCommand(
            UserId: context.GetAuthenticatedUserId(),
            Code: request.Code,
            OriginalPrice: ParseDecimal(request.OriginalPrice));

        var result = await sender.Send(command, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        return new ConsumePromoCodeGrpcResponse
        {
            PromoCodeId = dto.PromoCodeId.ToString("D"),
            Code = dto.Code,
            DiscountPercent = dto.DiscountPercent,
            OriginalPrice = (double)dto.OriginalPrice,
            DiscountAmount = (double)dto.DiscountAmount,
            FinalPayablePrice = (double)dto.FinalPayablePrice
        };
    }

    [Authorize]
    public override async Task<ValidatePromoCodeGrpcResponse> ValidatePromoCode(
        ValidatePromoCodeGrpcRequest request,
        ServerCallContext context)
    {
        var query = new ValidatePromoCodeQuery(
            UserId: context.GetAuthenticatedUserId(),
            Code: request.Code,
            OriginalPrice: ParseDecimal(request.OriginalPrice));

        var result = await sender.Send(query, context.CancellationToken);
        var dto = result.GetValueOrThrowRpc();

        var response = new ValidatePromoCodeGrpcResponse
        {
            PromoCodeId = dto.PromoCodeId.ToString("D"),
            Code = dto.Code,
            DiscountPercent = dto.DiscountPercent,
            OriginalPrice = (double)dto.OriginalPrice,
            DiscountAmount = (double)dto.DiscountAmount,
            FinalPayablePrice = (double)dto.FinalPayablePrice,
            ExpiresAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.ExpiresAtUtc, DateTimeKind.Utc))
        };

        if (dto.MaxDiscountAmount.HasValue)
            response.MaxDiscountAmount = (double)dto.MaxDiscountAmount.Value;

        return response;
    }

    private static Guid ParseGuid(string? raw) =>
        Guid.TryParse(raw, out var parsed) ? parsed : Guid.Empty;

    private static Guid? ParseOptionalGuid(bool hasValue, string? raw) =>
        hasValue && !string.IsNullOrWhiteSpace(raw) ? ParseGuid(raw) : null;

    private static decimal ParseDecimal(double value) =>
        double.IsFinite(value) ? (decimal)value : -1m;

    private static decimal? ParseOptionalDecimal(bool hasValue, double value) =>
        !hasValue ? null : ParseDecimal(value);

    private static DateTime ParseUtcDateTime(string? raw) =>
        DateTime.TryParse(
            raw,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var parsed)
            ? parsed
            : default;
}