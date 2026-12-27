using Ekip.Application.Behaviors;
using Ekip.Application.Interfaces;
using Ekip.Application.Services.Auth;
using Ekip.Application.Services.Billing;
using Ekip.Application.Services.Trend;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Ekip.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        var assembly = typeof(DependencyInjection).Assembly;

        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssembly(assembly);
            cfg.AddOpenBehavior(typeof(LoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        services.AddValidatorsFromAssembly(assembly, includeInternalTypes: true);
        services.AddScoped<IPendingPaymentExpirationProcessor, PendingPaymentExpirationProcessor>();
        services.AddScoped<ICityTrendCalculationProcessor, CityTrendCalculationProcessor>();
        services.AddScoped<IUserSessionIssuer, UserSessionIssuer>();
        services.AddScoped<RegistrationProofs>();
        services.AddScoped<TwoFactorLogin>();
        services.AddScoped<IOtpService, OtpService>();
        return services;
    }
}