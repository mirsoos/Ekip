namespace Ekip.Api.Options;

public enum RateLimitKeyStrategy
{
    Ip = 1,
    UserId = 2,
    UserOrIp = 3
}

public sealed class RateLimitPolicyOptions
{
    public int Limit { get; set; } = 120;
    public int WindowSeconds { get; set; } = 60;
    public int Burst { get; set; } = 30;
    public RateLimitKeyStrategy KeyStrategy { get; set; } = RateLimitKeyStrategy.UserOrIp;
    public bool FailClosed { get; set; }
}

public sealed class RateLimitOptions
{
    public const string SectionName = "RateLimiting";

    public bool Enabled { get; set; } = true;
    public string DefaultPolicy { get; set; } = "read-default";
    public Dictionary<string, RateLimitPolicyOptions> Policies { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    // Maps exact gRPC method ("/pkg.Service/Method") or service prefix ("/pkg.Service/") to a policy name.
    public Dictionary<string, string> MethodPolicies { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}