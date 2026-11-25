using Ekip.Api.Grpc.Bookmark;
using Ekip.Application.Features.Ekip.Commands.SaveEkip;
using Ekip.Application.Features.Ekip.Commands.UnsaveEkip;
using Ekip.Application.Features.Ekip.Queries.GetMySavedEkips;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

[Authorize]
public sealed class BookmarkGrpcService(ISender sender) : BookmarkGrpc.BookmarkGrpcBase
{
    public override async Task<SaveEkipGrpcResponse> SaveEkip(
        SaveEkipGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var ekipId = Guid.TryParse(request.EkipId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(new SaveEkipCommand(userId, ekipId), context.CancellationToken);
        var bookmarkId = result.GetValueOrThrowRpc();

        return new SaveEkipGrpcResponse { BookmarkId = bookmarkId.ToString("D") };
    }

    public override async Task<BookmarkOperationGrpcResponse> UnsaveEkip(
        UnsaveEkipGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();
        var ekipId = Guid.TryParse(request.EkipId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(new UnsaveEkipCommand(userId, ekipId), context.CancellationToken);
        result.EnsureSuccess();

        return new BookmarkOperationGrpcResponse { Success = true };
    }

    public override async Task<GetMySavedEkipsGrpcResponse> GetMySavedEkips(
        GetMySavedEkipsGrpcRequest request,
        ServerCallContext context)
    {
        var userId = context.GetAuthenticatedUserId();

        var query = new GetMySavedEkipsQuery(
            UserId: userId,
            Cursor: request.HasCursor ? request.Cursor : null,
            PageSize: request.PageSize);

        var result = await sender.Send(query, context.CancellationToken);
        var page = result.GetValueOrThrowRpc();

        var response = new GetMySavedEkipsGrpcResponse { HasMore = page.HasMore };
        if (page.NextCursor is not null)
            response.NextCursor = page.NextCursor;

        foreach (var item in page.Items)
        {
            var e = item.Ekip;
            var ekipDto = new SavedEkipFeedItemGrpcDto
            {
                Id = e.Id.ToString("D"),
                CreatorId = e.CreatorId.ToString("D"),
                CreatorUsername = e.CreatorUsername,
                Title = e.Title,
                Category = (int)e.Category,
                SubCategory = e.SubCategory,
                CityId = e.CityId.ToString("D"),
                LocationName = e.LocationName,
                IsDetailsPrivate = e.IsDetailsPrivate,
                PublicLatitude = e.PublicLatitude,
                PublicLongitude = e.PublicLongitude,
                HostComposition = (int)e.HostComposition,
                MinMembers = e.MinMembers,
                ApprovedMembersCount = e.ApprovedMembersCount,
                DurationHours = e.DurationHours,
                EventDateTimeUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(e.EventDateTimeUtc, DateTimeKind.Utc)),
                JoinDeadlineUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(e.JoinDeadlineUtc, DateTimeKind.Utc)),
                LifecycleStatus = (int)e.LifecycleStatus
            };

            if (e.CreatorAvatarAssetId.HasValue)
                ekipDto.CreatorAvatarAssetId = e.CreatorAvatarAssetId.Value.ToString("D");

            if (e.MaxMembers.HasValue)
                ekipDto.MaxMembers = e.MaxMembers.Value;

            if (e.EstimatedCost.HasValue)
                ekipDto.EstimatedCost = (double)e.EstimatedCost.Value;

            if (e.CoverMediaAssetId.HasValue)
                ekipDto.CoverMediaAssetId = e.CoverMediaAssetId.Value.ToString("D");

            ekipDto.Tags.AddRange(e.Tags);

            response.Items.Add(new SavedEkipItemGrpcDto
            {
                BookmarkId = item.BookmarkId.ToString("D"),
                SavedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.SavedAtUtc, DateTimeKind.Utc)),
                Ekip = ekipDto
            });
        }

        return response;
    }
}