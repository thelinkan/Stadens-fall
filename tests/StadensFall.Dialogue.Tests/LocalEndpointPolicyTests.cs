using StadensFall.Application.Dialogue;
using Xunit;

namespace StadensFall.Dialogue.Tests;

/// <summary>Allow-list checks. No network call is made by any of these (R36.2).</summary>
public class LocalEndpointPolicyTests
{
    [Theory]
    [InlineData("http://localhost:11434")]
    [InlineData("http://LOCALHOST:11434/")]
    [InlineData("https://localhost")]
    [InlineData("http://127.0.0.1:11434")]
    [InlineData("http://127.1.2.3:8080")]
    [InlineData("http://[::1]:11434")]
    public void Accepts_loopback_forms(string endpoint) =>
        Assert.True(LocalEndpointPolicy.Validate(endpoint).IsSuccess);

    [Theory]
    [InlineData("http://192.168.1.10:11434")]
    [InlineData("http://10.0.0.5")]
    [InlineData("http://0.0.0.0:11434")]
    [InlineData("http://example.com")]
    [InlineData("https://api.openai.com/v1")]
    [InlineData("http://localhost.example.com")]
    [InlineData("http://localhost.:11434")]
    [InlineData("http://[2001:db8::1]:11434")]
    [InlineData("http://[fe80::1]")]
    [InlineData("http://user@localhost:11434")]
    [InlineData("ftp://localhost")]
    [InlineData("file:///C:/models")]
    [InlineData("localhost:11434")]
    [InlineData("")]
    [InlineData(null)]
    public void Rejects_everything_else(string? endpoint)
    {
        var result = LocalEndpointPolicy.Validate(endpoint);
        Assert.False(result.IsSuccess);
        Assert.Equal(ProviderFailureKind.Rejected, result.Failure!.Kind);
    }
}
