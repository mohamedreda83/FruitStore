using FruitStore.Api.Dtos;
using FruitStore.Infrastructure;
using FruitStore.Interfaces;
using FruitStore.Services;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Api.Controllers;

[Route("api/admin/settings"), SettingsUnlocked]
public class AdminSettingsController : AdminApiControllerBase
{
    private readonly ISiteSettingsRepository _settingsRepo;
    private readonly ImageService _imageService;

    public AdminSettingsController(ISiteSettingsRepository settingsRepo, ImageService imageService)
    {
        _settingsRepo = settingsRepo;
        _imageService = imageService;
    }

    [HttpGet]
    public async Task<ActionResult<SiteSettingsDto>> Get()
    {
        var settings = await _settingsRepo.GetAsync();
        return settings.ToDto(Request);
    }

    /// <summary>Update the store settings. multipart/form-data because of the optional logo.</summary>
    [HttpPut]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<SiteSettingsDto>> Update([FromForm] SiteSettingsRequest request)
    {
        var files = request.LogoFile is null ? Array.Empty<IFormFile>() : new[] { request.LogoFile };
        if (request.FreeDeliveryStart > request.FreeDeliveryEnd)
        {
            ModelState.AddModelError(nameof(request.FreeDeliveryEnd), "نهاية التوصيل المجاني لازم تكون بعد البداية");
            return ValidationProblem(ModelState);
        }

        var invalid = ValidateImageFiles(nameof(request.LogoFile), files);
        if (invalid != null) return invalid;

        var settings = await _settingsRepo.GetAsync();
        settings.SiteName = request.SiteName.Trim();
        settings.Slogan = request.Slogan ?? string.Empty;
        settings.ShippingFee = request.ShippingFee;
        settings.WelcomeDiscountEnabled = request.WelcomeDiscountEnabled;
        settings.WelcomeDiscountPercent = request.WelcomeDiscountPercent;
        settings.ContactEmail = request.ContactEmail?.Trim() ?? string.Empty;
        settings.ContactPhone = request.ContactPhone ?? string.Empty;
        settings.Address = request.Address;
        // An empty form field arrives as null, so ask the form itself whether it was sent.
        if (Request.Form.ContainsKey("googleVerification")) settings.GoogleVerification = FruitStore.Controllers.SettingsController.VerificationCode(request.GoogleVerification);

        if (request.FreeDeliveryEnabled is { } freeDelivery)
        {
            settings.FreeDeliveryEnabled = freeDelivery;
            settings.FreeDeliveryStartUtc = request.FreeDeliveryStart.AsUtc();
            settings.FreeDeliveryEndUtc = request.FreeDeliveryEnd.AsUtc();
        }

        if (request.RemoveLogo && request.LogoFile == null)
        {
            _imageService.DeleteImage(settings.LogoPath);
            settings.LogoPath = null;
        }

        if (request.LogoFile != null)
        {
            var newPath = await _imageService.SaveImageAsync(request.LogoFile, "logos");
            if (newPath != null)
            {
                _imageService.DeleteImage(settings.LogoPath);
                settings.LogoPath = newPath;
            }
        }

        await _settingsRepo.UpdateAsync(settings);
        return settings.ToDto(Request);
    }
}
