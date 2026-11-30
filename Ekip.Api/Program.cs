using System.Text;
using Ekip.Api.gRPC;
using Ekip.Api.gRPC.Services;
using Ekip.Api.Middlewares;
using Ekip.Api.Options;
using Ekip.Application;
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

app.UseAuthentication();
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
app.MapGrpcService<LocationGrpcService>();
app.MapGrpcService<BillingGrpcService>();
app.MapGrpcService<AdminGrpcService>();
app.MapGrpcService<ConfigurationGrpcService>();
app.MapGrpcService<BookmarkGrpcService>();
app.MapGrpcService<TrendGrpcService>();
app.MapGrpcService<MediaGrpcService>();
app.MapControllers();

app.Run();
public partial class Program;