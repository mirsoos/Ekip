using Ekip.Application.Interfaces;
using Ekip.Infrastructure.AI;
using Ekip.Infrastructure.Billing;
using Ekip.Infrastructure.Caching.Redis;
using Ekip.Infrastructure.ExternalChecks.Images;
using Ekip.Infrastructure.ExternalChecks.Text;
using Ekip.Infrastructure.FaceRecognization;
using Ekip.Infrastructure.Notifications;
using Ekip.Infrastructure.RateLimiting;
using Ekip.Infrastructure.Realtime;
using Ekip.Infrastructure.Security.Jwt;
using Ekip.Infrastructure.Security.OAuth;
using Ekip.Infrastructure.Security.Otp;
using Ekip.Infrastructure.Security.Password;
using Ekip.Infrastructure.Security.ReferralCode;
using Ekip.Infrastructure.Security.Totp;
using Ekip.Infrastructure.Storage;
using Ekip.Infrastructure.Trend;
using Ekip.Persistence.Context;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Npgsql;
namespace Ekip.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructureServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<ICacheService, RedisCacheService>();
        services.AddSingleton<IIdempotencyService, RedisIdempotencyService>();
        services.AddSingleton<IRateLimiterService, RedisGcraRateLimiter>();
        services.AddSingleton<IPasswordHasher, Argon2PasswordHasher>();
        services.AddSingleton<IReferralCodeGenerator, ReferralCodeGenerator>();
        services.AddSingleton<IPaymentGatewayService, DeterministicPaymentGatewayService>();
        services.AddSingleton<ISearchQueryAggregator, RedisSearchQueryAggregator>();
        services.AddHostedService<CityTrendSnapshotWorker>();
        services.AddHostedService<PendingPaymentExpirationWorker>();
        var rabbitConnectionString = configuration.GetConnectionString("rabbitmq")
            ?? throw new InvalidOperationException("Connection string 'rabbitmq' was not found.");

        services.AddSingleton<IPresenceService, RedisPresenceService>();

        services.AddOptions<PushNotificationOptions>()
            .Bind(configuration.GetSection(PushNotificationOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<PushNotificationOptions>, PushNotificationOptionsValidator>();

        var pushProviderMode = configuration.GetSection(PushNotificationOptions.SectionName).Get<PushNotificationOptions>()?.Provider
            ?? PushNotificationProviderMode.Deterministic;

        if (pushProviderMode == PushNotificationProviderMode.Fcm)
            services.AddSingleton<IPushNotificationSender, FcmPushNotificationSender>();
        else
            services.AddSingleton<IPushNotificationSender, DeterministicPushNotificationSender>();

        services.AddOptions<AiOptions>()
            .Bind(configuration.GetSection(AiOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<AiOptions>, AiOptionsValidator>();

        var aiProviderMode = configuration.GetSection(AiOptions.SectionName).Get<AiOptions>()?.Provider
            ?? AiProviderMode.Deterministic;

        if (aiProviderMode == AiProviderMode.OpenAiCompatible)
        {
            services.AddSingleton<IEmbeddingService, OpenAiCompatibleEmbeddingService>();
            services.AddSingleton<IAiCompanionService, OpenAiCompatibleAiCompanionService>();
            services.AddSingleton<IAiMemoryExtractionService, OpenAiCompatibleAiMemoryExtractionService>();
        }
        else
        {
            services.AddSingleton<IEmbeddingService, DeterministicEmbeddingService>();
            services.AddSingleton<IAiCompanionService, DeterministicAiCompanionService>();
            services.AddSingleton<IAiMemoryExtractionService, DeterministicAiMemoryExtractionService>();
        }

        services.AddOptions<TextModerationOptions>()
            .Bind(configuration.GetSection(TextModerationOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<TextModerationOptions>, TextModerationOptionsValidator>();

        var textModerationMode = configuration.GetSection(TextModerationOptions.SectionName).Get<TextModerationOptions>()?.Provider
            ?? TextModerationProviderMode.Deterministic;

        if (textModerationMode == TextModerationProviderMode.Deterministic)
            services.AddSingleton<ITextModerationService, DeterministicTextModerationService>();
        else
            services.AddSingleton<ITextModerationService, OpenAiCompatibleTextModerationService>();

        services.AddOptions<FaceVerificationOptions>()
            .Bind(configuration.GetSection(FaceVerificationOptions.SectionName))
            .ValidateOnStart();
        services.AddSingleton<IValidateOptions<FaceVerificationOptions>, FaceVerificationOptionsValidator>();

        var faceProviderMode = configuration.GetSection(FaceVerificationOptions.SectionName).Get<FaceVerificationOptions>()?.Provider
            ?? FaceVerificationProviderMode.Deterministic;

        if (faceProviderMode == FaceVerificationProviderMode.InsightFace)
        {
            services.AddSingleton<InsightFaceEngine>();
            services.AddSingleton<IFaceVerificationService, InsightFaceVerificationService>();
        }
        else
        {
            services.AddSingleton<IFaceVerificationService, DeterministicFaceVerificationService>();
        }

        var jwtOptions = JwtOptions.FromConfiguration(configuration);
        services.AddSingleton(jwtOptions);
        services.AddSingleton<ITokenService, JwtTokenService>();

        var adminJwtOptions = AdminJwtOptions.FromConfiguration(configuration);
        services.AddSingleton(adminJwtOptions);
        services.AddSingleton<IAdminTokenService, AdminJwtTokenService>();
        services.AddSingleton<ITotpService, Rfc6238TotpService>();

        var oauthOptions = OAuthOptions.FromConfiguration(configuration);
        services.AddSingleton(oauthOptions);
        services.AddSingleton<IOAuthTokenValidator, GoogleOAuthTokenValidator>();

        var otpOptions = OtpOptions.FromConfiguration(configuration);
        services.AddSingleton(otpOptions);
        services.AddSingleton<IOtpCodeGenerator, CryptoOtpCodeGenerator>();

        var deliveryOptions = NotificationDeliveryOptions.FromConfiguration(configuration);
        services.AddSingleton(deliveryOptions);
        services.AddSingleton<DeterministicOtpStore>();

        if (deliveryOptions.SmsProvider == SmsProvider.SmsIr)
            services.AddSingleton<ISmsSender, SmsIrSmsSender>();
        else
            services.AddSingleton<ISmsSender, DeterministicSmsSender>();

        if (deliveryOptions.EmailProvider == EmailProvider.Smtp)
            services.AddSingleton<IEmailSender, SmtpEmailSender>();
        else
            services.AddSingleton<IEmailSender, DeterministicEmailSender>();

        var objectStorageOptions = ObjectStorageOptions.FromConfiguration(configuration);
        services.AddSingleton(objectStorageOptions);
        services.AddSingleton<IObjectStorageService, S3ObjectStorageService>();

        var nsfwModerationOptions = NsfwModerationOptions.FromConfiguration(configuration);
        services.AddSingleton(nsfwModerationOptions);

        if (nsfwModerationOptions.Provider == NsfwScannerProvider.OpenAi)
            services.AddSingleton<IImageNsfwScanner, OpenAiImageNsfwScanner>();
        else
            services.AddSingleton<IImageNsfwScanner, DeterministicImageNsfwScanner>();

        services.AddMassTransit(x =>
        {
            x.SetKebabCaseEndpointNameFormatter();
            x.AddConsumers(typeof(Application.DependencyInjection).Assembly);

            x.AddEntityFrameworkOutbox<EkipDbContext>(o =>
            {
                o.UsePostgres();
                o.QueryDelay = TimeSpan.FromSeconds(1);
                o.UseBusOutbox();
            });

            x.AddConfigureEndpointsCallback((context, name, cfg) =>
            {
                // Partition before the inbox transaction takes its snapshot. Other
                // replicas are still protected by the unique keys and transaction retry.
                if (name == "user-profile-updated-semantic-vector")
                    cfg.UsePartitioner<Ekip.Domain.Events.User.UserProfileUpdatedDomainEvent>(
                        cfg.CreatePartitioner(32), c => c.Message.UserId);
                if (name == "reputation-event-applied-progress")
                    cfg.UsePartitioner<Ekip.Domain.Events.Gamification.ReputationEventAppliedDomainEvent>(
                        cfg.CreatePartitioner(32), c => c.Message.UserId);

                cfg.UseMessageRetry(r =>
                {
                    r.Exponential(
                        retryLimit: 5,
                        minInterval: TimeSpan.FromMilliseconds(100),
                        maxInterval: TimeSpan.FromSeconds(3),
                        intervalDelta: TimeSpan.FromMilliseconds(100));

                    r.Handle<NpgsqlException>(ex => ex.IsTransient);

                    r.Handle<PostgresException>(ex => ex.IsTransient);

                    r.Handle<DbUpdateConcurrencyException>();
                    r.Handle<DbUpdateException>(e => e.InnerException is PostgresException pg &&
                        (pg.IsTransient || (pg.SqlState == PostgresErrorCodes.UniqueViolation &&
                            pg.ConstraintName is "pk_user_identity_vector"
                                or "ix_user_badge_user_id_badge_id"
                                or "ix_user_mission_progress_user_id_mission_id_period_key")));

                    r.Handle<TimeoutException>();
                    r.Handle<Ekip.Application.Consumers.AI.EmbeddingUnavailableException>();

                    r.Ignore<ArgumentException>();
                    r.Ignore<InvalidOperationException>();
                });

                cfg.UseEntityFrameworkOutbox<EkipDbContext>(context);
            });

            x.UsingRabbitMq((context, cfg) =>
            {
                cfg.Host(rabbitConnectionString);
                cfg.ConfigureEndpoints(context);
            });
        });

        return services;
    }
}
