using System.Net;

namespace StadensFall.Application.Dialogue;

/// <summary>
/// Local allow-list (R36.2, R36.3). Accepts only http or https endpoints whose host is the literal name
/// "localhost" or a literal loopback IP address. No name resolution happens here, and no connection is attempted.
/// </summary>
public static class LocalEndpointPolicy
{
    public static ProviderResult<Uri> Validate(string? endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint)
            || !Uri.TryCreate(endpoint.Trim(), UriKind.Absolute, out var uri))
        {
            return ProviderResult<Uri>.Fail(ProviderFailureKind.Rejected, "Endpoint is not a valid absolute URI.");
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return ProviderResult<Uri>.Fail(ProviderFailureKind.Rejected, $"Scheme '{uri.Scheme}' is not allowed.");
        }

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            return ProviderResult<Uri>.Fail(ProviderFailureKind.Rejected, "Endpoint must not contain user information.");
        }

        if (!IsLoopbackHost(uri.Host))
        {
            return ProviderResult<Uri>.Fail(
                ProviderFailureKind.Rejected,
                $"Host '{uri.Host}' is not a local endpoint. Only localhost and loopback addresses are allowed.");
        }

        return ProviderResult<Uri>.Success(uri);
    }

    public static bool IsLoopbackHost(string host)
    {
        if (string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var literal = host.TrimStart('[').TrimEnd(']');
        return IPAddress.TryParse(literal, out var ip) && IPAddress.IsLoopback(ip);
    }
}
