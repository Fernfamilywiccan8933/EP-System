namespace EProcurement.Infrastructure.Configuration;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string Issuer { get; set; } = "eprocurement";

    public string Audience { get; set; } = "eprocurement-api";

    public string SigningKey { get; set; } = "";

    public int AccessTokenMinutes { get; set; } = 15;

    public int RefreshTokenDays { get; set; } = 7;

    public int LoginPermitLimit { get; set; } = 20;

    public int LoginWindowSeconds { get; set; } = 60;
}
