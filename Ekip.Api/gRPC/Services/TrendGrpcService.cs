using Ekip.Api.Grpc.Trend;
using Ekip.Application.Features.Trend.Commands.LogSearchQuery;
using Ekip.Application.Features.Trend.Commands.RefreshCityTrends;
using Ekip.Application.Features.Trend.Queries.GetCityTrends;
using Ekip.Application.Features.Trend.Queries.GetPopularSearchQueries;
using Ekip.Domain.Enums.Trend;
using Google.Protobuf.WellKnownTypes;
using Grpc.Core;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Ekip.Api.gRPC.Services;

public sealed class TrendGrpcService(ISender sender) : TrendGrpc.TrendGrpcBase
{
    public override async Task<GetCityTrendsGrpcResponse> GetCityTrends(
        GetCityTrendsGrpcRequest request,
        ServerCallContext context)
    {
        var cityId = Guid.TryParse(request.CityId, out var parsed) ? parsed : Guid.Empty;

        var query = new GetCityTrendsQuery(
            CityId: cityId,
            Type: request.HasType ? (TrendType)request.Type : null,
            Limit: request.Limit);

        var result = await sender.Send(query, context.CancellationToken);
        var items = result.GetValueOrThrowRpc();

        var response = new GetCityTrendsGrpcResponse();
        foreach (var item in items)
        {
            response.Items.Add(new CityTrendItemGrpcDto
            {
                Id = item.Id.ToString("D"),
                CityId = item.CityId.ToString("D"),
                Type = (int)item.Type,
                Keyword = item.Keyword,
                TrendScore = (double)item.TrendScore,
                ActiveEkipsCount = item.ActiveEkipsCount,
                Rank = item.Rank,
                CalculatedAtUtc = Timestamp.FromDateTime(DateTime.SpecifyKind(item.CalculatedAtUtc, DateTimeKind.Utc))
            });
        }

        return response;
    }

    public override async Task<GetPopularSearchQueriesGrpcResponse> GetPopularSearchQueries(
        GetPopularSearchQueriesGrpcRequest request,
        ServerCallContext context)
    {
        var cityId = Guid.TryParse(request.CityId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(
            new GetPopularSearchQueriesQuery(cityId, request.Limit),
            context.CancellationToken);

        var items = result.GetValueOrThrowRpc();

        var response = new GetPopularSearchQueriesGrpcResponse();
        foreach (var item in items)
        {
            response.Items.Add(new PopularSearchQueryGrpcDto
            {
                Query = item.Query,
                SearchCount = item.SearchCount
            });
        }

        return response;
    }

    public override async Task<LogSearchQueryGrpcResponse> LogSearchQuery(
        LogSearchQueryGrpcRequest request,
        ServerCallContext context)
    {
        var cityId = Guid.TryParse(request.CityId, out var parsed) ? parsed : Guid.Empty;
        var userId = context.TryGetAuthenticatedUserId();

        var result = await sender.Send(
            new LogSearchQueryCommand(cityId, request.Query, request.ResultsCount, userId),
            context.CancellationToken);

        result.EnsureSuccess();
        return new LogSearchQueryGrpcResponse { Success = true };
    }

    [Authorize(Policy = AdminAuthConstants.ModeratorOrAbovePolicy)]
    public override async Task<RefreshCityTrendsGrpcResponse> RefreshCityTrends(
        RefreshCityTrendsGrpcRequest request,
        ServerCallContext context)
    {
        var cityId = Guid.TryParse(request.CityId, out var parsed) ? parsed : Guid.Empty;

        var result = await sender.Send(new RefreshCityTrendsCommand(cityId), context.CancellationToken);
        var count = result.GetValueOrThrowRpc();

        return new RefreshCityTrendsGrpcResponse { GeneratedCount = count };
    }
}