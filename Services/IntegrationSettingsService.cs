using System.Security.Cryptography;
using System.Text;
using FruitStore.Data;
using FruitStore.Models;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FruitStore.Services;

public record SmtpAccount(string Host, int Port, string User, string Password, string SenderName, string NotifyEmail);

/// <summary>Where a customer sends the money. At least one of the two addresses is set.</summary>
public record WalletInfo(string? Number, string? Holder, string? InstaPay);

/// <summary>Reads and writes the protected settings, and keeps the lock in front of the settings pages.</summary>
public class IntegrationSettingsService
{
    public const string TokenHeader = "X-Settings-Token";
    public static readonly TimeSpan UnlockTime = TimeSpan.FromMinutes(15);
    private const string DefaultAiModel = "google/gemini-2.5-flash";

    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly IDataProtector _secrets;
    private readonly ITimeLimitedDataProtector _tokens;
    private readonly PasswordHasher<IntegrationSettings> _hasher = new();

    public IntegrationSettingsService(AppDbContext db, IConfiguration config, IDataProtectionProvider protection)
    {
        _db = db;
        _config = config;
        _secrets = protection.CreateProtector("FruitStore.IntegrationSecrets.v1");
        _tokens = protection.CreateProtector("FruitStore.SettingsUnlock.v1").ToTimeLimitedDataProtector();
    }

    public async Task<IntegrationSettings> GetAsync()
    {
        var row = await _db.IntegrationSettings.OrderBy(s => s.Id).FirstOrDefaultAsync();
        if (row == null) _db.IntegrationSettings.Add(row = new IntegrationSettings());
        return row;
    }

    public Task SaveAsync() => _db.SaveChangesAsync();

    // ── Secrets ─────────────────────────────────────
    private string? Decrypt(string? cipher)
    {
        if (string.IsNullOrEmpty(cipher)) return null;
        try { return _secrets.Unprotect(cipher); }
        catch (CryptographicException) { return null; } // the server's keys were replaced: enter the secret again
    }

    /// <summary>The sending account, or null while email is switched off or incomplete.</summary>
    public async Task<SmtpAccount?> GetSmtpAsync(bool evenIfDisabled = false)
    {
        var s = await _db.IntegrationSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync();
        if (s == null || (!s.EmailEnabled && !evenIfDisabled)) return null;
        var password = Decrypt(s.SmtpPasswordEncrypted);
        if (string.IsNullOrWhiteSpace(s.SmtpUser) || string.IsNullOrEmpty(password)) return null;
        return new SmtpAccount(s.SmtpHost, s.SmtpPort, s.SmtpUser, password, s.SenderName ?? "",
            string.IsNullOrWhiteSpace(s.NotifyEmail) ? s.SmtpUser : s.NotifyEmail);
    }

    /// <summary>The key saved from the admin panel; until there is one, the key in the server's own settings file.</summary>
    public async Task<(string Key, string Model)> GetAiAsync()
    {
        var s = await _db.IntegrationSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync();
        var key = Decrypt(s?.AiApiKeyEncrypted) ?? _config["AiChat:OpenRouter:ApiKey"] ?? "";
        var model = !string.IsNullOrWhiteSpace(s?.AiModel) ? s.AiModel : _config["AiChat:OpenRouter:Model"];
        return (key.Trim(), string.IsNullOrWhiteSpace(model) ? DefaultAiModel : model.Trim());
    }

    /// <summary>Null while wallet payment is off. An order already waiting for a transfer still needs the address.</summary>
    public async Task<WalletInfo?> GetWalletAsync(bool evenIfDisabled = false)
    {
        var s = await _db.IntegrationSettings.AsNoTracking().OrderBy(x => x.Id).FirstOrDefaultAsync();
        if (s == null || (!s.WalletEnabled && !evenIfDisabled) || (s.WalletNumber == null && s.InstaPayAddress == null)) return null;
        return new WalletInfo(s.WalletNumber, s.WalletHolder, s.InstaPayAddress);
    }

    public async Task SaveWalletAsync(WalletSettingsViewModel m)
    {
        static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        var s = await GetAsync();
        (s.WalletEnabled, s.WalletNumber, s.WalletHolder, s.InstaPayAddress) = (m.Enabled, Clean(m.Number), Clean(m.Holder), Clean(m.InstaPay));
        await SaveAsync();
    }

    /// <summary>Copies the form into the row. Returns what is wrong, or null. The caller saves.</summary>
    public string? ApplyEmail(IntegrationSettings s, EmailSettingsViewModel m)
    {
        // Google shows app passwords in groups of four; the spaces are not part of them.
        var password = m.Host.EndsWith("gmail.com", StringComparison.OrdinalIgnoreCase) ? m.Password?.Replace(" ", "") : m.Password;
        if (string.IsNullOrEmpty(password))
        {
            if (string.IsNullOrEmpty(s.SmtpPasswordEncrypted)) return m.Enabled ? "اكتب باسورد التطبيقات." : Copy();
            // Otherwise the stored password could be sent to a server of someone else's choosing.
            if (s.SmtpHost != m.Host || s.SmtpUser != m.User) return "غيّرت السيرفر أو الإيميل، فاكتب الباسورد تاني.";
        }
        else s.SmtpPasswordEncrypted = _secrets.Protect(password);
        return Copy();

        string? Copy()
        {
            (s.EmailEnabled, s.SmtpHost, s.SmtpPort, s.SmtpUser) = (m.Enabled, m.Host, m.Port, m.User);
            (s.SenderName, s.NotifyEmail) = (m.SenderName?.Trim(), m.NotifyEmail?.Trim());
            s.LastEmailError = null;
            return null;
        }
    }

    public async Task SaveAiAsync(AiSettingsViewModel m)
    {
        var s = await GetAsync();
        if (!string.IsNullOrWhiteSpace(m.ApiKey)) s.AiApiKeyEncrypted = _secrets.Protect(m.ApiKey.Trim());
        s.AiModel = m.ModelName.Trim();
        await SaveAsync();
    }

    public Task RecordEmailResultAsync(string? error)
    {
        var now = DateTime.UtcNow;
        if (error is { Length: > 500 }) error = error[..500];
        return error == null
            ? _db.IntegrationSettings.ExecuteUpdateAsync(x => x.SetProperty(s => s.LastEmailSentAt, now).SetProperty(s => s.LastEmailError, (string?)null))
            : _db.IntegrationSettings.ExecuteUpdateAsync(x => x.SetProperty(s => s.LastEmailErrorAt, now).SetProperty(s => s.LastEmailError, error));
    }

    // ── The settings password ───────────────────────
    public async Task<bool> HasPasswordAsync() => (await HashAsync()) != null;

    public async Task<bool> CheckPasswordAsync(string? password)
    {
        var hash = await HashAsync();
        return hash != null && !string.IsNullOrEmpty(password) &&
               _hasher.VerifyHashedPassword(new IntegrationSettings(), hash, password) != PasswordVerificationResult.Failed;
    }

    public async Task SetPasswordAsync(string password)
    {
        var row = await GetAsync();
        row.SettingsPasswordHash = _hasher.HashPassword(row, password);
        await SaveAsync();
    }

    /// <summary>Proof that this admin entered the settings password. Changing the password cancels every earlier one.</summary>
    public async Task<string> CreateTokenAsync(string userId) =>
        _tokens.Protect($"{userId}|{Fingerprint(await HashAsync())}", UnlockTime);

    public async Task<bool> IsUnlockedAsync(string? token, string? userId)
    {
        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(userId)) return false;
        var hash = await HashAsync();
        if (hash == null) return false;
        try { return _tokens.Unprotect(token) == $"{userId}|{Fingerprint(hash)}"; }
        catch (CryptographicException) { return false; }
    }

    private Task<string?> HashAsync() =>
        _db.IntegrationSettings.AsNoTracking().OrderBy(s => s.Id).Select(s => s.SettingsPasswordHash).FirstOrDefaultAsync();

    private static string Fingerprint(string? hash) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hash ?? "")))[..24];
}
