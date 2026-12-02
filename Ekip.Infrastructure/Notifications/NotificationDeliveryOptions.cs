using Ekip.Domain.Enums.User;
using Microsoft.Extensions.Configuration;

namespace Ekip.Infrastructure.Notifications;

public sealed class NotificationDeliveryOptions
{
    public const string SectionName = "NotificationDelivery";

    public SmsProvider SmsProvider { get; init; } = SmsProvider.Deterministic;
    public EmailProvider EmailProvider { get; init; } = EmailProvider.Deterministic;

    // SMS.ir settings
    public string SmsIrVerifyEndpoint { get; init; } = "https://api.sms.ir/v1/send/verify";
    public string SmsIrApiKey { get; init; } = string.Empty;
    public string SmsIrParameterName { get; init; } = "CODE";
    public int SmsIrTimeoutSeconds { get; init; } = 10;
    public IReadOnlyDictionary<OtpPurpose, int> SmsIrTemplateIds { get; init; } = new Dictionary<OtpPurpose, int>();

    // SMTP settings
    public string SmtpHost { get; init; } = string.Empty;
    public int SmtpPort { get; init; } = 587;
    public bool SmtpEnableSsl { get; init; } = true;
    public string SmtpUsername { get; init; } = string.Empty;
    public string SmtpPassword { get; init; } = string.Empty;
    public string SmtpFromAddress { get; init; } = string.Empty;
    public string SmtpFromName { get; init; } = "Ekip";
    public int SmtpTimeoutSeconds { get; init; } = 15;

    public static NotificationDeliveryOptions FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var smsIr = section.GetSection("SmsIr");
        var smtp = section.GetSection("Smtp");

        var smsProviderRaw = section[nameof(SmsProvider)]?.Trim();
        var smsProvider = string.IsNullOrWhiteSpace(smsProviderRaw)
            ? SmsProvider.Deterministic
            : Enum.TryParse<SmsProvider>(smsProviderRaw, ignoreCase: true, out var parsedSms)
                ? parsedSms
                : throw new InvalidOperationException($"NotificationDelivery:SmsProvider '{smsProviderRaw}' is invalid.");

        var emailProviderRaw = section[nameof(EmailProvider)]?.Trim();
        var emailProvider = string.IsNullOrWhiteSpace(emailProviderRaw)
            ? EmailProvider.Deterministic
            : Enum.TryParse<EmailProvider>(emailProviderRaw, ignoreCase: true, out var parsedEmail)
                ? parsedEmail
                : throw new InvalidOperationException($"NotificationDelivery:EmailProvider '{emailProviderRaw}' is invalid.");

        var templateIds = new Dictionary<OtpPurpose, int>();
        foreach (var child in smsIr.GetSection("TemplateIds").GetChildren())
        {
            if (!Enum.TryParse<OtpPurpose>(child.Key, ignoreCase: true, out var purpose) || !Enum.IsDefined(purpose))
                throw new InvalidOperationException($"NotificationDelivery:SmsIr:TemplateIds contains invalid OtpPurpose '{child.Key}'.");

            if (!int.TryParse(child.Value, out var templateId) || templateId <= 0)
                throw new InvalidOperationException($"NotificationDelivery:SmsIr:TemplateIds:{child.Key} must be a positive integer.");

            templateIds[purpose] = templateId;
        }

        var options = new NotificationDeliveryOptions
        {
            SmsProvider = smsProvider,
            EmailProvider = emailProvider,
            SmsIrVerifyEndpoint = string.IsNullOrWhiteSpace(smsIr["VerifyEndpoint"])
                ? "https://api.sms.ir/v1/send/verify"
                : smsIr["VerifyEndpoint"]!.Trim(),
            SmsIrApiKey = smsIr["ApiKey"]?.Trim() ?? string.Empty,
            SmsIrParameterName = string.IsNullOrWhiteSpace(smsIr["ParameterName"])
                ? "CODE"
                : smsIr["ParameterName"]!.Trim(),
            SmsIrTimeoutSeconds = int.TryParse(smsIr["TimeoutSeconds"], out var smsTimeout) ? smsTimeout : 10,
            SmsIrTemplateIds = templateIds,
            SmtpHost = smtp["Host"]?.Trim() ?? string.Empty,
            SmtpPort = int.TryParse(smtp["Port"], out var smtpPort) ? smtpPort : 587,
            SmtpEnableSsl = !bool.TryParse(smtp["EnableSsl"], out var ssl) || ssl,
            SmtpUsername = smtp["Username"]?.Trim() ?? string.Empty,
            SmtpPassword = smtp["Password"] ?? string.Empty,
            SmtpFromAddress = smtp["FromAddress"]?.Trim() ?? string.Empty,
            SmtpFromName = string.IsNullOrWhiteSpace(smtp["FromName"]) ? "Ekip" : smtp["FromName"]!.Trim(),
            SmtpTimeoutSeconds = int.TryParse(smtp["TimeoutSeconds"], out var smtpTimeout) ? smtpTimeout : 15
        };

        options.Validate();
        return options;
    }

    public void Validate()
    {
        if (!Enum.IsDefined(SmsProvider))
            throw new InvalidOperationException("NotificationDelivery:SmsProvider is invalid.");

        if (!Enum.IsDefined(EmailProvider))
            throw new InvalidOperationException("NotificationDelivery:EmailProvider is invalid.");

        if (SmsIrTimeoutSeconds is < 3 or > 60)
            throw new InvalidOperationException("NotificationDelivery:SmsIr:TimeoutSeconds must be between 3 and 60.");

        if (SmtpTimeoutSeconds is < 3 or > 60)
            throw new InvalidOperationException("NotificationDelivery:Smtp:TimeoutSeconds must be between 3 and 60.");

        if (SmsProvider == SmsProvider.SmsIr)
        {
            if (!Uri.TryCreate(SmsIrVerifyEndpoint, UriKind.Absolute, out var uri) ||
                !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("NotificationDelivery:SmsIr:VerifyEndpoint must be a valid HTTPS URI.");
            }

            if (string.IsNullOrWhiteSpace(SmsIrApiKey))
                throw new InvalidOperationException("NotificationDelivery:SmsIr:ApiKey must be configured when SmsProvider is SmsIr.");

            foreach (var purpose in Enum.GetValues<OtpPurpose>())
            {
                if (!SmsIrTemplateIds.TryGetValue(purpose, out var templateId) || templateId <= 0)
                    throw new InvalidOperationException($"NotificationDelivery:SmsIr:TemplateIds is missing a valid templateId for '{purpose}'.");
            }
        }

        if (EmailProvider == EmailProvider.Smtp)
        {
            if (string.IsNullOrWhiteSpace(SmtpHost))
                throw new InvalidOperationException("NotificationDelivery:Smtp:Host must be configured when EmailProvider is Smtp.");

            if (SmtpPort is < 1 or > 65535)
                throw new InvalidOperationException("NotificationDelivery:Smtp:Port must be between 1 and 65535.");

            if (string.IsNullOrWhiteSpace(SmtpFromAddress))
                throw new InvalidOperationException("NotificationDelivery:Smtp:FromAddress must be configured when EmailProvider is Smtp.");
        }
    }
}