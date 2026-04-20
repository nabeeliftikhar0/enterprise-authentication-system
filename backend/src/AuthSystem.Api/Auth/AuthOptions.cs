namespace AuthSystem.Api.Auth;

public sealed class AuthOptions
{
    public required JwtOptions Jwt { get; init; }
    public required RefreshTokenOptions RefreshTokens { get; init; }
    public required B2COptions B2C { get; init; }
}

public sealed class JwtOptions
{
    public required string Issuer { get; init; }
    public required string Audience { get; init; }
    public required string SigningKey { get; init; }
    public int AccessTokenMinutes { get; init; } = 10;
}

public sealed class RefreshTokenOptions
{
    public required string CookieName { get; init; }
    public int RefreshTokenDays { get; init; } = 14;
}

public sealed class B2COptions
{
    public bool Enabled { get; init; }
    public string? Authority { get; init; }
    public string? Audience { get; init; }
}

