using System.ComponentModel.DataAnnotations;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Services;
using FruitStore.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FruitStore.Api.Controllers;

public record SettingsPasswordRequest([Required(ErrorMessage = "اكتب باسورد الإعدادات"), MaxLength(100)] string Password);
public record EmailSettingsDto(bool Enabled, string Host, int Port, string? User, string? SenderName, string? NotifyEmail,
    bool HasPassword, DateTime? LastSentAt, string? LastError);
public record WalletSettingsDto(bool Enabled, string? Number, string? Holder, string? InstaPay);
public record AiSettingsDto(bool HasKey, string Model);

/// <summary>
/// The settings lock, the wallet, the email account and the AI key. POST unlock returns a token that goes in the
/// X-Settings-Token header of every settings call; each answer carries a renewed one. Secrets are never returned.
/// </summary>
[Route("api/admin/settings")]
public class AdminProtectedSettingsController(
    IntegrationSettingsService integration, ISiteSettingsRepository site, StoreMailer mailer, IAiChatService ai) : AdminApiControllerBase
{
    [HttpPost("unlock"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Unlock([FromBody] SettingsPasswordRequest request)
    {
        if (!await integration.HasPasswordAsync())
            return Problem(statusCode: 409, title: "اختار باسورد الإعدادات الأول من لوحة الإدارة على الموقع.");
        if (!await integration.CheckPasswordAsync(request.Password))
            return Problem(statusCode: 400, title: "باسورد الإعدادات مش صحيح.");
        return Ok(new { token = await integration.CreateTokenAsync(CurrentUserId!) });
    }

    /// <summary>Change the settings password. Every earlier unlock stops working, so the answer carries a new token.</summary>
    [HttpPost("password"), SettingsUnlocked, EnableRateLimiting("auth")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangeSettingsPasswordViewModel request)
    {
        if (!await integration.CheckPasswordAsync(request.Current))
            return Problem(statusCode: 400, title: "باسورد الإعدادات الحالي مش صحيح.");
        await integration.SetPasswordAsync(request.New);
        return Ok(new { token = await integration.CreateTokenAsync(CurrentUserId!) });
    }

    [HttpGet("email"), SettingsUnlocked]
    public async Task<EmailSettingsDto> GetEmail()
    {
        var s = await integration.GetAsync();
        return new(s.EmailEnabled, s.SmtpHost, s.SmtpPort, s.SmtpUser, s.SenderName ?? (await site.GetAsync()).SiteName, s.NotifyEmail,
            !string.IsNullOrEmpty(s.SmtpPasswordEncrypted), s.LastEmailSentAt.AsUtc(), s.LastEmailError);
    }

    [HttpPut("email"), SettingsUnlocked]
    public async Task<ActionResult<EmailSettingsDto>> SaveEmail([FromBody] EmailSettingsViewModel request)
    {
        var s = await integration.GetAsync();
        if (integration.ApplyEmail(s, request) is { } error) return Problem(statusCode: 400, title: error);
        await integration.SaveAsync();
        return await GetEmail();
    }

    [HttpPost("email/test"), SettingsUnlocked, EnableRateLimiting("support")]
    public async Task<IActionResult> TestEmail() =>
        await mailer.SendTestAsync(HttpContext.RequestAborted) is { } error ? Problem(statusCode: 400, title: error) : NoContent();

    [HttpGet("payment"), SettingsUnlocked]
    public async Task<WalletSettingsDto> GetPayment()
    {
        var s = await integration.GetAsync();
        return new(s.WalletEnabled, s.WalletNumber, s.WalletHolder, s.InstaPayAddress);
    }

    [HttpPut("payment"), SettingsUnlocked]
    public async Task<WalletSettingsDto> SavePayment([FromBody] WalletSettingsViewModel request)
    {
        await integration.SaveWalletAsync(request);
        return await GetPayment();
    }

    [HttpGet("ai"), SettingsUnlocked]
    public async Task<AiSettingsDto> GetAi()
    {
        var (key, model) = await integration.GetAiAsync();
        return new(key.Length > 0, model);
    }

    [HttpPut("ai"), SettingsUnlocked]
    public async Task<AiSettingsDto> SaveAi([FromBody] AiSettingsViewModel request)
    {
        await integration.SaveAiAsync(request);
        return await GetAi();
    }

    [HttpPost("ai/test"), SettingsUnlocked, EnableRateLimiting("ai")]
    public async Task<IActionResult> TestAi()
    {
        var (reply, reason) = await ai.GetReplyWithDiagnosticsAsync("قول أهلاً في جملة واحدة", "تجربة اتصال", [], HttpContext.RequestAborted);
        return reply == null ? Problem(statusCode: 400, title: reason) : Ok(new { reply });
    }
}
