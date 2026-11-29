namespace RodongSinmunUnspun.Services;

/// <summary>
/// Settings read from the environment. The service only fetches pages from the hosts listed
/// in UNSPUN_ALLOWED_HOSTS, so it cannot be used to reach any other address, and when
/// UNSPUN_TOKEN is set every /api request must send it in the X-Unspun-Token header.
/// </summary>
public sealed record UnspunOptions(IReadOnlySet<string> AllowedHosts, string? ApiToken)
{
    public const string TokenHeader = "X-Unspun-Token";

    private const string DefaultHosts = "rodong.rep.kp,www.rodong.rep.kp";

    public static UnspunOptions FromEnvironment()
    {
        var hosts = (Environment.GetEnvironmentVariable("UNSPUN_ALLOWED_HOSTS") ?? DefaultHosts)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(h => h.ToLowerInvariant())
            .ToHashSet();

        var token = Environment.GetEnvironmentVariable("UNSPUN_TOKEN");

        return new UnspunOptions(hosts, string.IsNullOrWhiteSpace(token) ? null : token.Trim());
    }

    public bool IsAllowed(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && AllowedHosts.Contains(uri.Host.ToLowerInvariant());
}
