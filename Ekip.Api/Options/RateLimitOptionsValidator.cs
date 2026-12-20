using Microsoft.Extensions.Options;

namespace Ekip.Api.Options;

public sealed class RateLimitOptionsValidator : IValidateOptions<RateLimitOptions>
{
    public ValidateOptionsResult Validate(string? name, RateLimitOptions options)
    {
        var failures = new List<string>();

        if (!options.Enabled)
            return ValidateOptionsResult.Success;

        if (options.Policies.Count == 0)
        {
            failures.Add("RateLimiting:Policies must define at least one policy when enabled.");
            return ValidateOptionsResult.Fail(failures);
        }

        if (string.IsNullOrWhiteSpace(options.DefaultPolicy) ||
            !options.Policies.ContainsKey(options.DefaultPolicy))
        {
            failures.Add($"RateLimiting:DefaultPolicy '{options.DefaultPolicy}' was not found in Policies.");
        }

        foreach (var (policyName, policy) in options.Policies)
        {
            if (string.IsNullOrWhiteSpace(policyName))
                failures.Add("RateLimiting:Policies contains an empty policy name.");

            if (policy.Limit <= 0)
                failures.Add($"RateLimiting:Policies:{policyName}:Limit must be greater than 0.");

            if (policy.WindowSeconds <= 0)
                failures.Add($"RateLimiting:Policies:{policyName}:WindowSeconds must be greater than 0.");

            if (policy.Burst <= 0)
                failures.Add($"RateLimiting:Policies:{policyName}:Burst must be greater than 0.");

            if (!Enum.IsDefined(policy.KeyStrategy))
                failures.Add($"RateLimiting:Policies:{policyName}:KeyStrategy is invalid.");
        }

        foreach (var (pattern, policyName) in options.MethodPolicies)
        {
            if (string.IsNullOrWhiteSpace(pattern))
                failures.Add("RateLimiting:MethodPolicies contains an empty method pattern.");

            if (string.IsNullOrWhiteSpace(policyName) || !options.Policies.ContainsKey(policyName))
                failures.Add($"RateLimiting:MethodPolicies['{pattern}'] references unknown policy '{policyName}'.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}