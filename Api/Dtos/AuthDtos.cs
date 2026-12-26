using System.ComponentModel.DataAnnotations;

namespace FruitStore.Api.Dtos;

public class AdminLoginRequest
{
    /// <summary>Email or user name.</summary>
    [Required(ErrorMessage = "البريد الإلكتروني أو اسم المستخدم مطلوب")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور مطلوبة")]
    public string Password { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    [Required(ErrorMessage = "كلمة المرور الحالية مطلوبة")]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "كلمة المرور الجديدة مطلوبة"), MinLength(8, ErrorMessage = "8 أحرف على الأقل")]
    public string NewPassword { get; set; } = string.Empty;

    [Required(ErrorMessage = "تأكيد كلمة المرور مطلوب")]
    [Compare(nameof(NewPassword), ErrorMessage = "كلمتا المرور غير متطابقتين")]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}

public record AdminUserDto(string Id, string Email, string FirstName, string LastName, string FullName, string? PhoneNumber);

public record LoginResponse(string Token, string TokenType, DateTime ExpiresAtUtc, AdminUserDto User);
