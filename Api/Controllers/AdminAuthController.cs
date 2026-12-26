using FruitStore.Api.Dtos;
using FruitStore.Api.Services;
using FruitStore.Models;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FruitStore.Api.Controllers;

[Route("api/admin/auth")]
public class AdminAuthController : ApiControllerBase
{
    private const string AdminRole = "Admin";

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly JwtTokenService _jwt;

    public AdminAuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        JwtTokenService jwt)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _jwt = jwt;
    }

    /// <summary>Admin login → JWT. Same lockout rules as the website (5 failed attempts = 15 min).</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth")]
    [ProducesResponseType(typeof(LoginResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status423Locked)]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] AdminLoginRequest request)
    {
        if (!_jwt.IsConfigured)
            return Problem(statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "إعدادات الـ API غير مكتملة (Jwt:Key).");

        var user = await _userManager.FindByEmailAsync(request.Email.Trim())
                   ?? await _userManager.FindByNameAsync(request.Email.Trim());
        if (user == null)
            return Problem(statusCode: StatusCodes.Status401Unauthorized,
                title: "البريد الإلكتروني أو كلمة المرور غير صحيحة.");

        var result = await _signInManager.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return Problem(statusCode: StatusCodes.Status423Locked,
                title: "الحساب محظور مؤقتاً. حاول لاحقاً.");
        if (!result.Succeeded)
            return Problem(statusCode: StatusCodes.Status401Unauthorized,
                title: "البريد الإلكتروني أو كلمة المرور غير صحيحة.");

        var roles = await _userManager.GetRolesAsync(user);
        if (!roles.Contains(AdminRole))
            return Problem(statusCode: StatusCodes.Status403Forbidden,
                title: "هذا الحساب ليس حساب مدير.");

        var (token, expires) = _jwt.CreateToken(user, roles);
        return new LoginResponse(token, "Bearer", expires, user.ToAdminDto());
    }

    /// <summary>The currently logged-in admin.</summary>
    [HttpGet("me")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = AdminRole)]
    public async Task<ActionResult<AdminUserDto>> Me()
    {
        var user = await _userManager.FindByIdAsync(CurrentUserId!);
        if (user == null) return Unauthorized();
        return user.ToAdminDto();
    }

    /// <summary>
    /// Swaps a still-valid token for a fresh one, so the app stays signed in without ever storing the password.
    /// The old token is checked against the security stamp first: a blocked or demoted admin gets 401 here.
    /// </summary>
    [HttpPost("refresh")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = AdminRole)]
    public async Task<ActionResult<LoginResponse>> Refresh()
    {
        var user = await _userManager.FindByIdAsync(CurrentUserId!);
        if (user == null) return Unauthorized();
        var (token, expires) = _jwt.CreateToken(user, await _userManager.GetRolesAsync(user));
        return new LoginResponse(token, "Bearer", expires, user.ToAdminDto());
    }

    /// <summary>Changes the password. Old tokens stop working, so a fresh token is returned.</summary>
    [HttpPost("change-password")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme, Roles = AdminRole)]
    public async Task<ActionResult<LoginResponse>> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var user = await _userManager.FindByIdAsync(CurrentUserId!);
        if (user == null) return Unauthorized();

        var result = await _userManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(e.Code, e.Description);
            return ValidationProblem(ModelState);
        }

        var roles = await _userManager.GetRolesAsync(user);
        var (token, expires) = _jwt.CreateToken(user, roles);
        return new LoginResponse(token, "Bearer", expires, user.ToAdminDto());
    }
}
