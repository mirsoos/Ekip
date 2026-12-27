using Ekip.Application.Interfaces;
using Ekip.Application.Interfaces.Queries.Admin;
using Ekip.Application.Interfaces.Queries.AI;
using Ekip.Application.Interfaces.Queries.Billing;
using Ekip.Application.Interfaces.Queries.Configuration;
using Ekip.Application.Interfaces.Queries.Discount;
using Ekip.Application.Interfaces.Queries.Ekip;
using Ekip.Application.Interfaces.Queries.Gamification;
using Ekip.Application.Interfaces.Queries.Location;
using Ekip.Application.Interfaces.Queries.Media;
using Ekip.Application.Interfaces.Queries.Messaging;
using Ekip.Application.Interfaces.Queries.Notification;
using Ekip.Application.Interfaces.Queries.Support;
using Ekip.Application.Interfaces.Queries.Trend;
using Ekip.Application.Interfaces.Queries.User;
using Ekip.Application.Interfaces.Repositories.Admin;
using Ekip.Application.Interfaces.Repositories.AI;
using Ekip.Application.Interfaces.Repositories.Billing;
using Ekip.Application.Interfaces.Repositories.Configuration;
using Ekip.Application.Interfaces.Repositories.Discount;
using Ekip.Application.Interfaces.Repositories.Ekip;
using Ekip.Application.Interfaces.Repositories.EkipApplication;
using Ekip.Application.Interfaces.Repositories.Gamification;
using Ekip.Application.Interfaces.Repositories.Location;
using Ekip.Application.Interfaces.Repositories.Media;
using Ekip.Application.Interfaces.Repositories.Messaging;
using Ekip.Application.Interfaces.Repositories.Moderation;
using Ekip.Application.Interfaces.Repositories.Notification;
using Ekip.Application.Interfaces.Repositories.Review;
using Ekip.Application.Interfaces.Repositories.Subscription;
using Ekip.Application.Interfaces.Repositories.Support;
using Ekip.Application.Interfaces.Repositories.Trend;
using Ekip.Application.Interfaces.Repositories.User;
using Ekip.Persistence.Context;
using Ekip.Persistence.Interceptors;
using Ekip.Persistence.Queries.Admin;
using Ekip.Persistence.Queries.AI;
using Ekip.Persistence.Queries.Billing;
using Ekip.Persistence.Queries.Configuration;
using Ekip.Persistence.Queries.Discount;
using Ekip.Persistence.Queries.Ekip;
using Ekip.Persistence.Queries.Gamification;
using Ekip.Persistence.Queries.Location;
using Ekip.Persistence.Queries.Media;
using Ekip.Persistence.Queries.Messaging;
using Ekip.Persistence.Queries.Notification;
using Ekip.Persistence.Queries.Support;
using Ekip.Persistence.Queries.Trend;
using Ekip.Persistence.Queries.User;
using Ekip.Persistence.Repositories;
using Ekip.Persistence.Repositories.Admin;
using Ekip.Persistence.Repositories.AI;
using Ekip.Persistence.Repositories.Billing;
using Ekip.Persistence.Repositories.Configuration;
using Ekip.Persistence.Repositories.Discount;
using Ekip.Persistence.Repositories.Ekip;
using Ekip.Persistence.Repositories.EkipApplication;
using Ekip.Persistence.Repositories.Gamification;
using Ekip.Persistence.Repositories.Location;
using Ekip.Persistence.Repositories.Media;
using Ekip.Persistence.Repositories.Messaging;
using Ekip.Persistence.Repositories.Moderation;
using Ekip.Persistence.Repositories.Notification;
using Ekip.Persistence.Repositories.Review;
using Ekip.Persistence.Repositories.Subscription;
using Ekip.Persistence.Repositories.Support;
using Ekip.Persistence.Repositories.Trend;
using Ekip.Persistence.Repositories.User;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using Pgvector.Npgsql;

namespace Ekip.Persistence;

public static class DependencyInjection
{
    public static IServiceCollection AddPersistenceServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<AuditableAndSoftDeleteInterceptor>();

        var connectionString = configuration.GetConnectionString("EkipDatabase")
            ?? throw new InvalidOperationException("Connection string 'EkipDatabase' was not found.");

        services.AddSingleton(sp =>
        {
            var dataSourceBuilder = new NpgsqlDataSourceBuilder(connectionString);
            dataSourceBuilder.UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>());
            dataSourceBuilder.UseVector();
            dataSourceBuilder.UseNetTopologySuite();
            return dataSourceBuilder.Build();
        });

        services.AddDbContextPool<EkipDbContext>((sp, options) =>
        {
            var dataSource = sp.GetRequiredService<NpgsqlDataSource>();
            var interceptor = sp.GetRequiredService<AuditableAndSoftDeleteInterceptor>();

            options.UseNpgsql(dataSource, npgsql =>
            {
                npgsql.MigrationsAssembly(typeof(EkipDbContext).Assembly.FullName);
                npgsql.UseVector();
                npgsql.UseNetTopologySuite();
                npgsql.CommandTimeout(30);
            });

            options.UseSnakeCaseNamingConvention();
            options.AddInterceptors(interceptor);

#if DEBUG
            options.EnableDetailedErrors();
            options.EnableSensitiveDataLogging();
#endif
        });

        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        services.AddScoped<IUserQueries, UserQueries>();
        services.AddScoped<IAiQueries, AiQueries>();
        services.AddScoped<IEkipQueries, EkipQueries>();
        services.AddScoped<ITicketQueries, TicketQueries>();
        services.AddScoped<IPromoCodeQueries, PromoCodeQueries>();
        services.AddScoped<IAdminQueries, AdminQueries>();
        services.AddScoped<ISavedEkipQueries, SavedEkipQueries>();
        services.AddScoped<ITrendQueries, TrendQueries>();
        services.AddScoped<IMessagingQueries, MessagingQueries>();
        services.AddScoped<IMediaQueries, MediaQueries>();
        services.AddScoped<ILocationQueries, LocationQueries>();
        services.AddScoped<ISystemSettingQueries, SystemSettingQueries>();
        services.AddScoped<IBillingQueries, BillingQueries>();
        services.AddScoped<INotificationQueries, NotificationQueries>();
        services.AddScoped<IGamificationQueries, GamificationQueries>();
        services.AddScoped<IEkipRepository, EkipRepository>();
        services.AddScoped<IEkipMemberRepository, EkipMemberRepository>();
        services.AddScoped<IEkipApplicationRepository, EkipApplicationRepository>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IGamificationRepository, GamificationRepository>();
        services.AddScoped<IUserRelationRepository, UserRelationRepository>();
        services.AddScoped<IProfileReviewRepository, ProfileReviewRepository>();
        services.AddScoped<IRecurringEkipRepository, RecurringEkipRepository>();
        services.AddScoped<IEkipSemanticVectorRepository, EkipSemanticVectorRepository>();
        services.AddScoped<IMessagingRepository, MessagingRepository>();
        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<IPromoCodeRepository, PromoCodeRepository>();
        services.AddScoped<IAbuseReportRepository, AbuseReportRepository>();
        services.AddScoped<ITicketRepository, TicketRepository>();
        services.AddScoped<IAiConversationRepository, AiConversationRepository>();
        services.AddScoped<IUserIdentityVectorRepository, UserIdentityVectorRepository>();
        services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
        services.AddScoped<IUserDeviceSessionRepository, UserDeviceSessionRepository>();
        services.AddScoped<IUserDeviceSessionQueries, UserDeviceSessionQueries>();
        services.AddScoped<ILocationRepository, LocationRepository>();
        services.AddScoped<IBillingRepository, BillingRepository>();
        services.AddScoped<IAdminRepository, AdminRepository>();
        services.AddScoped<ISystemSettingRepository, SystemSettingRepository>();
        services.AddScoped<ISavedEkipRepository, SavedEkipRepository>();
        services.AddScoped<ITrendRepository, TrendRepository>();
        services.AddScoped<IMediaRepository, MediaRepository>();
        services.AddScoped<IFaceVerificationRepository, FaceVerificationRepository>();

        return services;
    }
}