using System.Text;
using EProcurement.Api.Auth;
using Microsoft.Extensions.Configuration;

namespace EProcurement.UnitTests;

public sealed class JwtSigningKeyTests
{
    [Fact]
    public void Resolve_ProductionWithoutKey_Throws()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var exception = Assert.Throws<InvalidOperationException>(() => JwtSigningKey.Resolve(configuration, allowEphemeralDevelopmentKey: false));
        Assert.Contains("Auth:SigningKey is required", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Resolve_NonDevelopmentWithShortKey_Throws()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Auth:SigningKey"] = "short" })
            .Build();
        var exception = Assert.Throws<InvalidOperationException>(() => JwtSigningKey.Resolve(configuration, allowEphemeralDevelopmentKey: false));
        Assert.Contains("at least", exception.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_DevelopmentWithoutKey_GeneratesEphemeralKey()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var key = JwtSigningKey.Resolve(configuration, allowEphemeralDevelopmentKey: true);
        Assert.True(Encoding.UTF8.GetByteCount(key) >= JwtSigningKey.MinimumKeyBytes);
    }

    [Fact]
    public void Resolve_WithValidConfiguredKey_ReturnsConfiguredValue()
    {
        const string configured = "integration-test-signing-key-32b!";
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Auth:SigningKey"] = configured })
            .Build();
        Assert.Equal(configured, JwtSigningKey.Resolve(configuration, allowEphemeralDevelopmentKey: false));
    }
}
