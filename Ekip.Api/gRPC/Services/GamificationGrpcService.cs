using Ekip.Api.Grpc.Gamification;
using Ekip.Application.Features.Gamification.Commands.ClaimMissionReward;
using Ekip.Application.Features.Gamification.Queries.GetReputationHistory;
using Ekip.Application.Features.Gamification.Queries.GetUserBadges;
using Ekip.Application.Features.Gamification.Queries.GetUserMissions;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

[Authorize]
public sealed class GamificationGrpcService(ISender sender) : GamificationGrpc.GamificationGrpcBase
{
    public override async Task<GetReputationHistoryGrpcResponse> GetReputationHistory(
        GetReputationHistoryGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var pageSize = request.PageSize == 0 ? 20 : request.PageSize;
        var cursor = request.HasCursor ? request.Cursor : null;

        var query = new GetReputationHistoryQuery(userId, cursor, pageSize);
        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetReputationHistoryGrpcResponse
        {
            HasMore = page.HasMore
        };

        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var grpcItem = new ReputationLedgerItemGrpcDto
            {
                Id = item.Id.ToString("D"),
                EventType = (int)item.EventType,
                XpDelta = item.XpDelta,
                XpBalanceAfter = item.XpBalanceAfter,
                HonorDelta = item.HonorDelta,
                HonorBalanceAfter = item.HonorBalanceAfter,
                CreatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CreatedAtUtc, DateTimeKind.Utc))
            };

            if (item.Description is not null)
                grpcItem.Description = item.Description;

            if (item.ReferenceEntityType is not null)
                grpcItem.ReferenceEntityType = item.ReferenceEntityType;

            if (item.ReferenceEntityId.HasValue)
                grpcItem.ReferenceEntityId = item.ReferenceEntityId.Value.ToString("D");

            response.Items.Add(grpcItem);
        }

        return response;
    }

    public override async Task<GetUserBadgesGrpcResponse> GetUserBadges(
        GetUserBadgesGrpcRequest request,
        ServerCallContext context)
    {
        var viewerUserId = context.GetAuthenticatedUserId();
        var targetUserId = request.HasTargetUserId
            ? (Guid.TryParse(request.TargetUserId, out var parsed) ? parsed : Guid.Empty)
            : viewerUserId;

        var result = await sender.Send(
            new GetUserBadgesQuery(viewerUserId, targetUserId),
            context.CancellationToken);

        var items = result.GetValueOrThrowRpc();
        var response = new GetUserBadgesGrpcResponse();

        foreach (var item in items)
        {
            var grpcItem = new UserBadgeGrpcDto
            {
                BadgeId = item.BadgeId.ToString("D"),
                Code = item.Code,
                Title = item.Title,
                Description = item.Description,
                IconKey = item.IconKey,
                ConditionType = (int)item.ConditionType,
                Threshold = item.Threshold,
                IsUnlocked = item.IsUnlocked
            };

            if (item.TriggerEventType.HasValue)
                grpcItem.TriggerEventType = (int)item.TriggerEventType.Value;

            if (item.UnlockedAtUtc.HasValue)
            {
                grpcItem.UnlockedAtUtc = Timestamp.FromDateTime(
                    DateTime.SpecifyKind(item.UnlockedAtUtc.Value, DateTimeKind.Utc));
            }

            response.Items.Add(grpcItem);
        }

        return response;
    }

    public override async Task<GetUserMissionsGrpcResponse> GetUserMissions(
        GetUserMissionsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var result = await sender.Send(
            new GetUserMissionsQuery(userId),
            context.CancellationToken);

        var items = result.GetValueOrThrowRpc();
        var response = new GetUserMissionsGrpcResponse();

        foreach (var item in items)
        {
            var grpcItem = new UserMissionGrpcDto
            {
                MissionId = item.MissionId.ToString("D"),
                Code = item.Code,
                Title = item.Title,
                Description = item.Description,
                Recurrence = (int)item.Recurrence,
                TriggerEventType = (int)item.TriggerEventType,
                PeriodKey = item.PeriodKey,
                CurrentCount = item.CurrentCount,
                TargetCount = item.TargetCount,
                RewardXp = item.RewardXp,
                RewardHonor = item.RewardHonor,
                IsCompleted = item.IsCompleted,
                IsClaimed = item.IsClaimed
            };

            if (item.RewardBadgeId.HasValue)
                grpcItem.RewardBadgeId = item.RewardBadgeId.Value.ToString("D");

            if (item.CompletedAtUtc.HasValue)
            {
                grpcItem.CompletedAtUtc = Timestamp.FromDateTime(
                    DateTime.SpecifyKind(item.CompletedAtUtc.Value, DateTimeKind.Utc));
            }

            if (item.ClaimedAtUtc.HasValue)
            {
                grpcItem.ClaimedAtUtc = Timestamp.FromDateTime(
                    DateTime.SpecifyKind(item.ClaimedAtUtc.Value, DateTimeKind.Utc));
            }

            response.Items.Add(grpcItem);
        }

        return response;
    }

    public override async Task<ClaimMissionRewardGrpcResponse> ClaimMissionReward(
        ClaimMissionRewardGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var missionId = Guid.TryParse(request.MissionId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(
            new ClaimMissionRewardCommand(userId, missionId),
            context.CancellationToken);

        var dto = result.GetValueOrThrowRpc();

        var response = new ClaimMissionRewardGrpcResponse
        {
            MissionId = dto.MissionId.ToString("D"),
            PeriodKey = dto.PeriodKey,
            RewardXp = dto.RewardXp,
            RewardHonor = dto.RewardHonor,
            TotalXp = dto.TotalXp,
            CurrentLevel = dto.CurrentLevel,
            TotalHonor = dto.TotalHonor
        };

        if (dto.UnlockedBadgeId.HasValue)
            response.UnlockedBadgeId = dto.UnlockedBadgeId.Value.ToString("D");

        return response;
    }
}
