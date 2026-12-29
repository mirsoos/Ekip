using Microsoft.Extensions.Options;

namespace Ekip.Infrastructure.Notifications;

public enum PushNotificationProviderMode
{
    Deterministic = 1,
    Fcm = 2
}

public sealed class PushNotificationOptions
{
    public const string SectionName = "PushNotifications";

    public PushNotificationProviderMode Provider { get; set; } = PushNotificationProviderMode.Deterministic;
    public string FirebaseServiceAccountPath { get; set; } = string.Empty;
}

public sealed class PushNotificationOptionsValidator : IValidateOptions<PushNotificationOptions>
{
    public ValidateOptionsResult Validate(string? name, PushNotificationOptions options)
    {
        var failures = new List<string>();

        if (!Enum.IsDefined(options.Provider))
            failures.Add("PushNotifications:Provider is invalid.");

        if (options.Provider == PushNotificationProviderMode.Fcm)
        {
            if (string.IsNullOrWhiteSpace(options.FirebaseServiceAccountPath))
                failures.Add("PushNotifications:FirebaseServiceAccountPath must be configured when Provider is Fcm.");
            else if (!File.Exists(options.FirebaseServiceAccountPath))
                failures.Add($"Firebase service account file was not found at '{options.FirebaseServiceAccountPath}'.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}