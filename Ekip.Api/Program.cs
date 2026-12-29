using Ekip.Api.gRPC;
using Ekip.Api.gRPC.Services;
using Ekip.Api.Middlewares;
using Ekip.Api.Options;
using Ekip.Api.Realtime;
using Ekip.Api.Seed;
using Ekip.Application;
using Ekip.Application.Interfaces;
using Ekip.Domain.Enums.Admin;
using Ekip.Infrastructure;
using Ekip.Infrastructure.Security.Jwt;
using Ekip.Persistence;
using Ekip.Persistence.Context;
using Ekip.ServiceDefaults;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using System.Text;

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

var jwtOptions = JwtOptions.FromConfiguration(builder.Configuration);
var adminJwtOptions = AdminJwtOptions.FromConfiguration(builder.Configuration);
var billingOptions = BillingOptions.FromConfiguration(builder.Configuration);
builder.Services.AddSingleton(billingOptions);

var corsOptions = CorsOptions.FromConfiguration(builder.Configuration);

builder.Services.AddOptions<RateLimitOptions>()
    .Bind(builder.Configuration.GetSection(RateLimitOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddSingleton<Microsoft.Extensions.Options.IValidateOptions<RateLimitOptions>, RateLimitOptionsValidator>();

builder.Services.AddSingleton(corsOptions);

builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsOptions.PolicyName, policy =>
    {
        policy.WithOrigins([.. corsOptions.AllowedOrigins])
            .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
            .WithHeaders([.. corsOptions.AllowedHeaders])
            .WithExposedHeaders([.. corsOptions.ExposedHeaders])
            .SetPreflightMaxAge(TimeSpan.FromMinutes(corsOptions.PreflightMaxAgeMinutes));

        if (corsOptions.AllowCredentials)
            policy.AllowCredentials();
    });
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub
        };
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments(EkipHub.HubPath))
                    context.Token = accessToken;

                return Task.CompletedTask;
            }
        };
    })
    .AddJwtBearer(AdminAuthConstants.AuthenticationScheme, options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = adminJwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = adminJwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(adminJwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            NameClaimType = JwtRegisteredClaimNames.Sub,
            RoleClaimType = AdminAuthConstants.RoleClaim
        };
    });

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(AdminAuthConstants.AdminBasicPolicy, policy =>
    {
        policy.AddAuthenticationSchemes(AdminAuthConstants.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(AdminAuthConstants.ActorTypeClaim, AdminAuthConstants.AdminActorTypeValue);
    })
    .AddPolicy(AdminAuthConstants.AdminMfaPolicy, policy =>
    {
        policy.AddAuthenticationSchemes(AdminAuthConstants.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(AdminAuthConstants.ActorTypeClaim, AdminAuthConstants.AdminActorTypeValue);
        policy.RequireClaim(AdminAuthConstants.MfaVerifiedClaim, "true");
    })
    .AddPolicy(AdminAuthConstants.SuperAdminMfaPolicy, policy =>
    {
        policy.AddAuthenticationSchemes(AdminAuthConstants.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(AdminAuthConstants.ActorTypeClaim, AdminAuthConstants.AdminActorTypeValue);
        policy.RequireClaim(AdminAuthConstants.MfaVerifiedClaim, "true");
        policy.RequireRole(nameof(AdminRole.SuperAdmin));
    })
    .AddPolicy(AdminAuthConstants.ModeratorOrAbovePolicy, policy =>
    {
        policy.AddAuthenticationSchemes(AdminAuthConstants.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(AdminAuthConstants.ActorTypeClaim, AdminAuthConstants.AdminActorTypeValue);
        policy.RequireClaim(AdminAuthConstants.MfaVerifiedClaim, "true");
        policy.RequireRole(nameof(AdminRole.SuperAdmin), nameof(AdminRole.Moderator));
    })
    .AddPolicy(AdminAuthConstants.SupportOrAbovePolicy, policy =>
    {
        policy.AddAuthenticationSchemes(AdminAuthConstants.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(AdminAuthConstants.ActorTypeClaim, AdminAuthConstants.AdminActorTypeValue);
        policy.RequireClaim(AdminAuthConstants.MfaVerifiedClaim, "true");
        policy.RequireRole(nameof(AdminRole.SuperAdmin), nameof(AdminRole.SupportAgent));
    })
    .AddPolicy(AdminAuthConstants.CommercialOrAbovePolicy, policy =>
    {
        policy.AddAuthenticationSchemes(AdminAuthConstants.AuthenticationScheme);
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(AdminAuthConstants.ActorTypeClaim, AdminAuthConstants.AdminActorTypeValue);
        policy.RequireClaim(AdminAuthConstants.MfaVerifiedClaim, "true");
        policy.RequireRole(nameof(AdminRole.SuperAdmin), nameof(AdminRole.CommercialAgent));
    });

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddGrpc(options =>
{
    options.Interceptors.Add<GrpcExceptionInterceptor>();
    options.Interceptors.Add<GrpcRateLimitInterceptor>();
});

var redisConnectionString = builder.Configuration.GetConnectionString("redis")
    ?? throw new InvalidOperationException("Connection string 'redis' was not found.");

builder.Services.AddSignalR()
    .AddStackExchangeRedis(redisConnectionString, options =>
    {
        options.Configuration.ChannelPrefix = RedisChannel.Literal("ekip:signalr");
    });

builder.Services.AddSingleton<IRealtimeNotifier, SignalRRealtimeNotifier>();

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
    await DevelopmentDataSeeder.SeedAsync(app.Services);
}

app.UseRouting();
app.UseGrpcWeb(new GrpcWebOptions { DefaultEnabled = true });
app.UseCors(CorsOptions.PolicyName);
app.UseAuthentication();
app.UseAuthorization();

app.MapGrpcService<UserGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<GamificationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<EkipGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<EkipApplicationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<UserRelationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<ProfileReviewGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<MessagingGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<NotificationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<PromoCodeGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<ModerationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<SupportGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<AiGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<LocationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<BillingGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<AdminGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<ConfigurationGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<BookmarkGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<TrendGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapGrpcService<MediaGrpcService>().RequireCors(CorsOptions.PolicyName);
app.MapHub<EkipHub>(EkipHub.HubPath).RequireCors(CorsOptions.PolicyName);
app.MapControllers().RequireCors(CorsOptions.PolicyName);

app.Run();
public partial class Program;