namespace FruitStore.Api.Services;

/// <summary>Bound from the "Jwt" section of configuration.</summary>
public class JwtOptions
{
    public string Issuer { get; set; } = "FruitStore";
    public string Audience { get; set; } = "FruitStoreAdminApp";

    /// <summary>HMAC-SHA256 signing key. At least 32 characters. NEVER commit a real one.</summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>
    /// Access-token lifetime. Default 30 days, renewed each time the app opens. Safe to be long because every
    /// request re-checks the security stamp: a password change, block or role change ends the token at once.
    /// </summary>
    public int ExpiryMinutes { get; set; } = 43200;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Key) && Key.Length >= 32;
}
