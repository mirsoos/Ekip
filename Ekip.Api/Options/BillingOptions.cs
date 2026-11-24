using Ekip.Domain.Extensions;

namespace Ekip.Api.Options;

public sealed class BillingOptions
{
    public const string SectionName = "Billing";

    public string CallbackRedirectUri { get; init; } = string.Empty;

    public static BillingOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var options = new BillingOptions
        {
            CallbackRedirectUri = section[nameof(CallbackRedirectUri)]?.Trim() ?? string.Empty
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (!CallbackRedirectUri.IsSafeDeepLink())
            throw new InvalidOperationException("Billing:CallbackRedirectUri must be configured as a valid HTTPS or app deep link.");
    }
}