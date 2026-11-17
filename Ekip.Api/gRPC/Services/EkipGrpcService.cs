using System.Globalization;
using Ekip.Api.gRPC;
using Ekip.Api.Grpc.Ekip;
using Ekip.Application.Features.Ekip.Commands.CheckInEkipMember;
using Ekip.Application.Features.Ekip.Commands.CreateEkip;
using Ekip.Domain.Enums.Ekip;
using Grpc.Core;
using MediatR;

namespace Ekip.Api.gRPC.Services;

public sealed class EkipGrpcService(ISender sender) : EkipGrpc.EkipGrpcBase
{
    public override async Task<CreateEkipGrpcResponse> CreateEkip(
        CreateEkipGrpcRequest request,
        ServerCallContext context)
    {
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var creatorId = Guid.TryParse(request.CreatorId, out var parsedCreatorId)
            ? parsedCreatorId
            : Guid.Empty;

        var cityId = Guid.TryParse(request.CityId, out var parsedCityId)
            ? parsedCityId
            : Guid.Empty;

        var eventDateTimeUtc = DateTime.TryParse(
            request.EventDateTimeUtc,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var parsedEventDate)
            ? parsedEventDate
            : default;

        var joinDeadlineUtc = DateTime.TryParse(
            request.JoinDeadlineUtc,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
            out var parsedDeadlineDate)
            ? parsedDeadlineDate
            : default;

        Guid? recurringEkipId = null;
        if (request.HasRecurringEkipId && !string.IsNullOrWhiteSpace(request.RecurringEkipId))
        {
            recurringEkipId = Guid.TryParse(request.RecurringEkipId, out var parsedRecId)
                ? parsedRecId
                : Guid.Empty;
        }

        Guid? sponsoredPlaceId = null;
        if (request.HasSponsoredPlaceId && !string.IsNullOrWhiteSpace(request.SponsoredPlaceId))
        {
            sponsoredPlaceId = Guid.TryParse(request.SponsoredPlaceId, out var parsedPlaceId)
                ? parsedPlaceId
                : Guid.Empty;
        }

        var allowedJoinTypes = request.AllowedJoinTypes
            .Select(x => (EkipComposition)x)
            .ToList()
            .AsReadOnly();

        var companionIds = request.HostCompanionUserIds
            .Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty)
            .ToList()
            .AsReadOnly();

        var mediaAssetIds = request.MediaAssetIds
            .Select(x => Guid.TryParse(x, out var g) ? g : Guid.Empty)
            .ToList()
            .AsReadOnly();

        var command = new CreateEkipCommand(
            IdempotencyKey: idempotencyKey,
            CreatorId: creatorId,
            Title: request.Title,
            Description: request.Description,
            Category: (EkipCategory)request.Category,
            SubCategory: request.SubCategory,
            CityId: cityId,
            LocationName: request.LocationName,
            AddressDetail: request.AddressDetail,
            Latitude: request.Latitude,
            Longitude: request.Longitude,
            IsDetailsPrivate: request.IsDetailsPrivate,
            HostComposition: (EkipComposition)request.HostComposition,
            MinMembers: request.MinMembers,
            MaxMembers: request.HasMaxMembers ? request.MaxMembers : null,
            EventDateTimeUtc: eventDateTimeUtc,
            JoinDeadlineUtc: joinDeadlineUtc,
            DurationHours: request.DurationHours,
            AllowedJoinTypes: allowedJoinTypes,
            TargetGender: (EkipTargetGender)request.TargetGender,
            MinAge: request.HasMinAge ? request.MinAge : null,
            MaxAge: request.HasMaxAge ? request.MaxAge : null,
            MinLevel: request.HasMinLevel ? request.MinLevel : null,
            MinPublicScore: request.HasMinPublicScore ? (decimal?)request.MinPublicScore : null,
            MinHonor: request.HasMinHonor ? request.MinHonor : null,
            PremiumOnly: request.PremiumOnly,
            IsAutoAccept: request.IsAutoAccept,
            EstimatedCost: request.HasEstimatedCost ? (decimal?)request.EstimatedCost : null,
            RecurringEkipId: recurringEkipId,
            SponsoredPlaceId: sponsoredPlaceId,
            HostCompanionUserIds: companionIds,
            Tags: request.Tags.ToList().AsReadOnly(),
            MediaAssetIds: mediaAssetIds);

        var result = await sender.Send(command, context.CancellationToken);
        var ekipId = result.GetValueOrThrowRpc();

        return new CreateEkipGrpcResponse
        {
            EkipId = ekipId.ToString("D")
        };
    }

    public override async Task<CheckInMemberGrpcResponse> CheckInMember(
        CheckInMemberGrpcRequest request,
        ServerCallContext context)
    {
        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var userId = Guid.TryParse(request.UserId, out var parsedUserId)
            ? parsedUserId
            : Guid.Empty;

        var command = new CheckInEkipMemberCommand(
            IdempotencyKey: idempotencyKey,
            EkipId: ekipId,
            UserId: userId,
            Latitude: request.Latitude,
            Longitude: request.Longitude);

        var result = await sender.Send(command, context.CancellationToken);
        result.EnsureSuccess();

        return new CheckInMemberGrpcResponse
        {
            Success = true
        };
    }
}