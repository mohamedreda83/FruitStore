using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Api.Controllers;

[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    protected string? CurrentUserId => User.FindFirstValue(JwtRegisteredClaimNames.Sub);
}

/// <summary>Every endpoint under it requires a valid Bearer token belonging to an Admin.</summary>
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = "Admin")]
public abstract class AdminApiControllerBase : ApiControllerBase
{
    private const long MaxImageBytes = 5 * 1024 * 1024;
    private const int MaxFilesPerRequest = 10;
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    /// <summary>Checks extension / size / count BEFORE anything is written. Returns null when everything is fine.</summary>
    protected ActionResult? ValidateImageFiles(string field, IEnumerable<IFormFile> files)
    {
        var list = files.ToList();

        if (list.Count > MaxFilesPerRequest)
            ModelState.AddModelError(field, $"الحد الأقصى {MaxFilesPerRequest} صور في الطلب الواحد.");

        foreach (var file in list)
        {
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!AllowedExtensions.Contains(ext))
                ModelState.AddModelError(field, $"الملف '{file.FileName}' غير مدعوم. الصيغ المسموحة: jpg, jpeg, png, webp.");
            else if (file.Length == 0)
                ModelState.AddModelError(field, $"الملف '{file.FileName}' فارغ.");
            else if (file.Length > MaxImageBytes)
                ModelState.AddModelError(field, $"الملف '{file.FileName}' أكبر من 5 ميجابايت.");
        }

        return ModelState.IsValid ? null : ValidationProblem(ModelState);
    }
}
