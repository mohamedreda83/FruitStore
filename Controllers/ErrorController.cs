using FruitStore.Interfaces;
using FruitStore.Models;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace FruitStore.Controllers;

public class ErrorController : Controller
{
    private readonly ILogger<ErrorController> _logger;
    private readonly IAdminNotificationService _notifier;

    public ErrorController(ILogger<ErrorController> logger, IAdminNotificationService notifier)
    {
        _logger = logger;
        _notifier = notifier;
    }

    /// <summary>
    /// Handles HTTP status code errors (404, 403, etc.)
    /// Route: /Error/{statusCode}
    /// </summary>
    [ActionName("StatusCode")]
    [IgnoreAntiforgeryToken]
    public IActionResult ShowStatusCode(int? statusCode)
    {
        var code = statusCode ?? 500;
        var errorId = Guid.NewGuid().ToString("N")[..8].ToUpper();

        var reExecuteFeature = HttpContext.Features.Get<IStatusCodeReExecuteFeature>();
        var originalPath = reExecuteFeature?.OriginalPath ?? "unknown";

        _logger.LogWarning("HTTP {StatusCode} | ErrorId: {ErrorId} | Path: {Path}", code, errorId, originalPath);

        var (title, description) = code switch
        {
            404 => ("Page Not Found",
                    "The page you are looking for might have been removed, renamed, or is temporarily unavailable."),
            403 => ("Access Forbidden",
                    "You do not have permission to access this resource."),
            401 => ("Authentication Required",
                    "You must be signed in to access this resource."),
            408 => ("Request Timeout",
                    "The server timed out waiting for the request."),
            429 => ("Too Many Requests",
                    "You have sent too many requests. Please wait a moment and try again."),
            _ => ("Request Error",
                  "An error occurred while processing your request.")
        };

        ViewBag.StatusCode = code;
        ViewBag.Title = title;
        ViewBag.Description = description;
        ViewBag.ErrorId = errorId;

        return View("Error");
    }

    /// <summary>
    /// Handles unhandled exceptions (500).
    /// Route: /Error  (configured via UseExceptionHandler)
    /// </summary>
    public async Task<IActionResult> HandleException()
    {
        var errorId = Guid.NewGuid().ToString("N")[..8].ToUpper();
        var exceptionFeature = HttpContext.Features.Get<IExceptionHandlerPathFeature>();

        if (exceptionFeature?.Error != null)
        {
            _logger.LogError(
                exceptionFeature.Error,
                "Unhandled exception | ErrorId: {ErrorId} | Path: {Path}",
                errorId,
                exceptionFeature.Path);

            // Something broke on a customer-facing page — tell the admin right
            // away instead of leaving them to discover it in the logs later.
            await _notifier.NotifyAsync(
                AdminNotificationType.UserSideError,
                "خطأ في جزء المستخدم",
                $"حدث خطأ غير متوقع على صفحة: {exceptionFeature.Path} (رمز الخطأ: {errorId})");
        }

        ViewBag.StatusCode = 500;
        ViewBag.Title = "Internal Server Error";
        ViewBag.Description = "An unexpected error occurred on our server. Our team has been notified. Please try again shortly.";
        ViewBag.ErrorId = errorId;

        return View("Error");
    }
}
