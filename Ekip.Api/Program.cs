using Ekip.Api.gRPC;
using Ekip.Api.gRPC.Services;
using Ekip.Api.Middlewares;
using Ekip.Application;
using Ekip.Infrastructure;
using Ekip.Persistence;
using Ekip.Persistence.Context;
using Ekip.ServiceDefaults;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

builder.Services.AddApplicationServices();
builder.Services.AddPersistenceServices(builder.Configuration);
builder.EnrichNpgsqlDbContext<EkipDbContext>(settings =>
{
    settings.DisableRetry = false;
    settings.DisableHealthChecks = false;
    settings.DisableTracing = false;
});

builder.AddRedisClient("redis");
builder.Services.AddInfrastructureServices(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<GrpcExceptionInterceptor>();
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

app.MapDefaultEndpoints();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    using var scope = app.Services.CreateScope();
    var dbContext = scope.ServiceProvider.GetRequiredService<EkipDbContext>();
    await dbContext.Database.MigrateAsync();

    app.UseHttpsRedirection();
}

app.UseAuthorization();
app.MapGrpcService<UserGrpcService>();
app.MapGrpcService<GamificationGrpcService>();
app.MapGrpcService<EkipGrpcService>();
app.MapGrpcService<EkipApplicationGrpcService>();
app.MapGrpcService<UserRelationGrpcService>();
app.MapGrpcService<ProfileReviewGrpcService>();
app.MapGrpcService<MessagingGrpcService>();
app.MapGrpcService<NotificationGrpcService>();
app.MapGrpcService<PromoCodeGrpcService>();
app.MapGrpcService<ModerationGrpcService>();
app.MapGrpcService<SupportGrpcService>();
app.MapGrpcService<AiGrpcService>();
app.MapControllers();

app.Run();
public partial class Program;