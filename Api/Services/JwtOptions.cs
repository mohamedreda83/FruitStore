namespace FruitStore.Api.Services;

/// <summary>Bound from the "Jwt" section of configuration.</summary>
public class JwtOptions
{
    public string Issuer { get; set; } = "FruitStore";
    public string Audience { get; set; } = "FruitStoreAdminApp";

    /// <summary>HMAC-SHA256 signing key. At least 32 characters. NEVER commit a real one.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Access-token lifetime. Default 12 hours.</summary>
    public int ExpiryMinutes { get; set; } = 720;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Key) && Key.Length >= 32;
}
