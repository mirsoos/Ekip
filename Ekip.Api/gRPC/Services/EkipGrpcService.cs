using Ekip.Api.Grpc.Ekip;
using Ekip.Application.Features.Ekip.Commands.CancelEkip;
using Ekip.Application.Features.Ekip.Commands.CheckInEkipMember;
using Ekip.Application.Features.Ekip.Commands.CreateEkip;
using Ekip.Application.Features.Ekip.Commands.KickEkipMember;
using Ekip.Application.Features.Ekip.Commands.LeaveEkip;
using Ekip.Application.Features.Ekip.Commands.SaveEkip;
using Ekip.Application.Features.Ekip.Queries.GetEkipDetails;
using Ekip.Application.Features.Ekip.Queries.GetEkipFeed;
using Ekip.Application.Features.Ekip.Queries.GetEkipMembers;
using Ekip.Application.Features.Ekip.Queries.GetUserEkips;
using Ekip.Domain.Enums.Ekip;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using System.Globalization;

namespace Ekip.Api.gRPC.Services;

public sealed class EkipGrpcService(ISender sender) : EkipGrpc.EkipGrpcBase
{
    [Authorize]
    public override async Task<CreateEkipGrpcResponse> CreateEkip(
        CreateEkipGrpcRequest request,
        ServerCallContext context)
    {
        var creatorId = context.GetAuthenticatedUserId();

        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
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

    [Authorize]
    public override async Task<CheckInMemberGrpcResponse> CheckInMember(
        CheckInMemberGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var idempotencyKey = Guid.TryParse(request.IdempotencyKey, out var parsedKey)
            ? parsedKey
            : Guid.Empty;

        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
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

    public override async Task<EkipDetailsGrpcResponse> GetEkipDetails(
        GetEkipDetailsGrpcRequest request,
        ServerCallContext context)
    {
        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var viewerUserId = context.TryGetAuthenticatedUserId();

        var result = await sender.Send(
            new GetEkipDetailsQuery(ekipId, viewerUserId),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();

        var joinCriteria = new EkipJoinCriteriaGrpcDto
        {
            TargetGender = (int)dto.JoinCriteria.TargetGender,
            PremiumOnly = dto.JoinCriteria.PremiumOnly,
            IsAutoAccept = dto.JoinCriteria.IsAutoAccept
        };
        joinCriteria.AllowedJoinTypes.AddRange(dto.JoinCriteria.AllowedJoinTypes.Select(x => (int)x));

        if (dto.JoinCriteria.MinAge.HasValue)
            joinCriteria.MinAge = dto.JoinCriteria.MinAge.Value;
        if (dto.JoinCriteria.MaxAge.HasValue)
            joinCriteria.MaxAge = dto.JoinCriteria.MaxAge.Value;
        if (dto.JoinCriteria.MinLevel.HasValue)
            joinCriteria.MinLevel = dto.JoinCriteria.MinLevel.Value;
        if (dto.JoinCriteria.MinPublicScore.HasValue)
            joinCriteria.MinPublicScore = (double)dto.JoinCriteria.MinPublicScore.Value;
        if (dto.JoinCriteria.MinHonor.HasValue)
            joinCriteria.MinHonor = dto.JoinCriteria.MinHonor.Value;

        var response = new EkipDetailsGrpcResponse
        {
            Id = dto.Id.ToString("D"),
            CreatorId = dto.CreatorId.ToString("D"),
            CreatorUsername = dto.CreatorUsername,
            CreatorFirstName = dto.CreatorFirstName,
            CreatorLastName = dto.CreatorLastName,
            Title = dto.Title,
            Description = dto.Description,
            Category = (int)dto.Category,
            SubCategory = dto.SubCategory,
            CityId = dto.CityId.ToString("D"),
            LocationName = dto.LocationName,
            IsDetailsPrivate = dto.IsDetailsPrivate,
            CanViewExactLocation = dto.CanViewExactLocation,
            Latitude = dto.Latitude,
            Longitude = dto.Longitude,
            HostComposition = (int)dto.HostComposition,
            MinMembers = dto.MinMembers,
            ApprovedMembersCount = dto.ApprovedMembersCount,
            DurationHours = dto.DurationHours,
            EventDateTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.EventDateTimeUtc, DateTimeKind.Utc)),
            JoinDeadlineUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.JoinDeadlineUtc, DateTimeKind.Utc)),
            JoinCriteria = joinCriteria,
            ViewsCount = dto.ViewsCount,
            LifecycleStatus = (int)dto.LifecycleStatus,
            ModerationStatus = (int)dto.ModerationStatus,
            QuorumStatus = (int)dto.QuorumStatus,
            CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(dto.CreatedAtUtc, DateTimeKind.Utc))
        };

        if (dto.CreatorAvatarAssetId.HasValue)
            response.CreatorAvatarAssetId = dto.CreatorAvatarAssetId.Value.ToString("D");

        if (dto.AddressDetail is not null)
            response.AddressDetail = dto.AddressDetail;

        if (dto.MaxMembers.HasValue)
            response.MaxMembers = dto.MaxMembers.Value;

        if (dto.EstimatedCost.HasValue)
            response.EstimatedCost = (double)dto.EstimatedCost.Value;

        response.Tags.AddRange(dto.Tags);
        response.MediaAssetIds.AddRange(dto.MediaAssetIds.Select(id => id.ToString("D")));

        return response;
    }

    public override async Task<GetEkipFeedGrpcResponse> GetEkipFeed(
        GetEkipFeedGrpcRequest request,
        ServerCallContext context)
    {
        var cityId = Guid.TryParse(request.CityId, out var parsedCityId)
            ? parsedCityId
            : Guid.Empty;

        var query = new GetEkipFeedQuery(
            CityId: cityId,
            Category: request.HasCategory ? (EkipCategory)request.Category : null,
            ViewerLatitude: request.HasViewerLatitude ? request.ViewerLatitude : null,
            ViewerLongitude: request.HasViewerLongitude ? request.ViewerLongitude : null,
            RadiusMeters: request.HasRadiusMeters ? request.RadiusMeters : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetEkipFeedGrpcResponse
        {
            HasMore = paged.HasMore
        };

        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new EkipFeedItemGrpcDto
            {
                Id = item.Id.ToString("D"),
                CreatorId = item.CreatorId.ToString("D"),
                CreatorUsername = item.CreatorUsername,
                Title = item.Title,
                Category = (int)item.Category,
                SubCategory = item.SubCategory,
                CityId = item.CityId.ToString("D"),
                LocationName = item.LocationName,
                IsDetailsPrivate = item.IsDetailsPrivate,
                PublicLatitude = item.PublicLatitude,
                PublicLongitude = item.PublicLongitude,
                HostComposition = (int)item.HostComposition,
                MinMembers = item.MinMembers,
                ApprovedMembersCount = item.ApprovedMembersCount,
                DurationHours = item.DurationHours,
                EventDateTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.EventDateTimeUtc, DateTimeKind.Utc)),
                JoinDeadlineUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.JoinDeadlineUtc, DateTimeKind.Utc)),
                LifecycleStatus = (int)item.LifecycleStatus
            };

            if (item.CreatorAvatarAssetId.HasValue)
                grpcItem.CreatorAvatarAssetId = item.CreatorAvatarAssetId.Value.ToString("D");

            if (item.DistanceMeters.HasValue)
                grpcItem.DistanceMeters = item.DistanceMeters.Value;

            if (item.MaxMembers.HasValue)
                grpcItem.MaxMembers = item.MaxMembers.Value;

            if (item.EstimatedCost.HasValue)
                grpcItem.EstimatedCost = (double)item.EstimatedCost.Value;

            if (item.CoverMediaAssetId.HasValue)
                grpcItem.CoverMediaAssetId = item.CoverMediaAssetId.Value.ToString("D");

            grpcItem.Tags.AddRange(item.Tags);

            response.Items.Add(grpcItem);
        }

        return response;
    }

    [Authorize]
    public override async Task<GetUserEkipsGrpcResponse> GetUserEkips(
        GetUserEkipsGrpcRequest request,
        ServerCallContext context)
    {
        var targetUserId = Guid.TryParse(request.TargetUserId, out var parsedTargetId)
            ? parsedTargetId
            : Guid.Empty;

        var query = new GetUserEkipsQuery(
            TargetUserId: targetUserId,
            ViewerUserId: context.TryGetAuthenticatedUserId(),
            RoleFilter: request.HasRoleFilter ? (EkipRole)request.RoleFilter : null,
            LifecycleStatusFilter: request.HasLifecycleStatusFilter
                ? (EkipLifecycleStatus)request.LifecycleStatusFilter
                : null,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.HasPageSize ? request.PageSize : 20);

        var result = await sender.Send(query, context.CancellationToken);
        var paged = result.GetValueOrThrowRpc();

        var response = new GetUserEkipsGrpcResponse
        {
            HasMore = paged.HasMore
        };

        if (paged.NextCursor is not null)
            response.NextCursor = paged.NextCursor;

        foreach (var item in paged.Items)
        {
            var grpcItem = new UserEkipItemGrpcDto
            {
                MembershipId = item.MembershipId.ToString("D"),
                EkipId = item.EkipId.ToString("D"),
                CreatorId = item.CreatorId.ToString("D"),
                CreatorUsername = item.CreatorUsername,
                Title = item.Title,
                Category = (int)item.Category,
                SubCategory = item.SubCategory,
                CityId = item.CityId.ToString("D"),
                LocationName = item.LocationName,
                IsDetailsPrivate = item.IsDetailsPrivate,
                PublicLatitude = item.PublicLatitude,
                PublicLongitude = item.PublicLongitude,
                HostComposition = (int)item.HostComposition,
                MinMembers = item.MinMembers,
                ApprovedMembersCount = item.ApprovedMembersCount,
                DurationHours = item.DurationHours,
                EventDateTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.EventDateTimeUtc, DateTimeKind.Utc)),
                JoinDeadlineUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.JoinDeadlineUtc, DateTimeKind.Utc)),
                LifecycleStatus = (int)item.LifecycleStatus,
                ModerationStatus = (int)item.ModerationStatus,
                MemberRole = (int)item.MemberRole,
                AttendanceStatus = (int)item.AttendanceStatus,
                JoinedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.JoinedAtUtc, DateTimeKind.Utc))
            };

            if (item.CreatorAvatarAssetId.HasValue)
                grpcItem.CreatorAvatarAssetId = item.CreatorAvatarAssetId.Value.ToString("D");

            if (item.MaxMembers.HasValue)
                grpcItem.MaxMembers = item.MaxMembers.Value;

            if (item.EstimatedCost.HasValue)
                grpcItem.EstimatedCost = (double)item.EstimatedCost.Value;

            if (item.CoverMediaAssetId.HasValue)
                grpcItem.CoverMediaAssetId = item.CoverMediaAssetId.Value.ToString("D");

            grpcItem.Tags.AddRange(item.Tags);
            response.Items.Add(grpcItem);
        }

        return response;
    }
    [Authorize]
    public override async Task<GetEkipMembersGrpcResponse> GetEkipMembers(
        GetEkipMembersGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();
        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkipId)
            ? parsedEkipId
            : Guid.Empty;

        var result = await sender.Send(
            new GetEkipMembersQuery(
                EkipId: ekipId,
                ViewerUserId: viewerUserId,
                Cursor: request.HasCursor ? request.Cursor : null,
                PageSize: request.HasPageSize ? request.PageSize : 20),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();

        var response = new GetEkipMembersGrpcResponse
        {
            IsDetailsPrivate = dto.IsDetailsPrivate,
            CanViewMembers = dto.CanViewMembers,
            ApprovedMembersCount = dto.ApprovedMembersCount,
            HasMore = dto.Members.HasMore
        };

        if (dto.MaxMembers.HasValue)
            response.MaxMembers = dto.MaxMembers.Value;

        if (dto.Members.NextCursor is not null)
            response.NextCursor = dto.Members.NextCursor;

        foreach (var member in dto.Members.Items)
        {
            var grpcItem = new EkipMemberItemGrpcDto
            {
                MembershipId = member.MembershipId.ToString("D"),
                UserId = member.UserId.ToString("D"),
                Username = member.Username,
                FirstName = member.FirstName,
                LastName = member.LastName,
                IsFaceVerified = member.IsFaceVerified,
                IsNationalIdVerified = member.IsNationalIdVerified,
                Role = (int)member.Role,
                AttendanceStatus = (int)member.AttendanceStatus,
                JoinedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(member.JoinedAtUtc, DateTimeKind.Utc))
            };

            if (member.AvatarAssetId.HasValue)
                grpcItem.AvatarAssetId = member.AvatarAssetId.Value.ToString("D");

            response.Items.Add(grpcItem);
        }

        return response;
    }

    [Authorize]
    public override async Task<EkipActionGrpcResponse> CancelEkip(
        CancelEkipGrpcRequest request,
        ServerCallContext context)
    {
        var ekipId = Guid.TryParse(request.EkipId, out var parsed) ? parsed : Guid.Empty;
        var result = await sender.Send(
            new CancelEkipCommand(ekipId, context.GetAuthenticatedUserId(), request.Reason),
            context.CancellationToken);

        result.EnsureSuccess();
        return new EkipActionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<EkipActionGrpcResponse> LeaveEkip(
        LeaveEkipGrpcRequest request,
        ServerCallContext context)
    {
        var ekipId = Guid.TryParse(request.EkipId, out var parsed) ? parsed : Guid.Empty;
        var result = await sender.Send(
            new LeaveEkipCommand(ekipId, context.GetAuthenticatedUserId()),
            context.CancellationToken);

        result.EnsureSuccess();
        return new EkipActionGrpcResponse { Success = true };
    }

    [Authorize]
    public override async Task<EkipActionGrpcResponse> KickEkipMember(
        KickEkipMemberGrpcRequest request,
        ServerCallContext context)
    {
        var ekipId = Guid.TryParse(request.EkipId, out var parsedEkip) ? parsedEkip : Guid.Empty;
        var targetId = Guid.TryParse(request.TargetUserId, out var parsedTarget) ? parsedTarget : Guid.Empty;

        var result = await sender.Send(
            new KickEkipMemberCommand(ekipId, context.GetAuthenticatedUserId(), targetId, request.Reason),
            context.CancellationToken);

        result.EnsureSuccess();
        return new EkipActionGrpcResponse { Success = true };
    }
}