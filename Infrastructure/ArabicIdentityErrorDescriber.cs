using Microsoft.AspNetCore.Identity;

namespace FruitStore.Infrastructure;

public class ArabicIdentityErrorDescriber : IdentityErrorDescriber
{
    private static IdentityError E(string code, string text) => new() { Code = code, Description = text };

    public override IdentityError DefaultError() => E(nameof(DefaultError), "حدث خطأ غير متوقع، حاول مرة أخرى.");
    public override IdentityError ConcurrencyFailure() => E(nameof(ConcurrencyFailure), "تم تعديل البيانات من مكان آخر، حدّث الصفحة وحاول مرة أخرى.");
    public override IdentityError PasswordMismatch() => E(nameof(PasswordMismatch), "كلمة المرور الحالية غير صحيحة.");
    public override IdentityError DuplicateEmail(string email) => E(nameof(DuplicateEmail), "هذا البريد الإلكتروني مسجّل بالفعل.");
    public override IdentityError DuplicateUserName(string userName) => E(nameof(DuplicateUserName), "هذا البريد الإلكتروني مسجّل بالفعل.");
    public override IdentityError InvalidEmail(string? email) => E(nameof(InvalidEmail), "البريد الإلكتروني غير صحيح.");
    public override IdentityError InvalidUserName(string? userName) => E(nameof(InvalidUserName), "البريد الإلكتروني يحتوي على رموز غير مسموحة.");
    public override IdentityError PasswordTooShort(int length) => E(nameof(PasswordTooShort), $"كلمة المرور يجب ألا تقل عن {length} أحرف.");
    public override IdentityError PasswordRequiresDigit() => E(nameof(PasswordRequiresDigit), "كلمة المرور يجب أن تحتوي على رقم.");
    public override IdentityError PasswordRequiresLower() => E(nameof(PasswordRequiresLower), "كلمة المرور يجب أن تحتوي على حرف إنجليزي صغير.");
    public override IdentityError PasswordRequiresUpper() => E(nameof(PasswordRequiresUpper), "كلمة المرور يجب أن تحتوي على حرف إنجليزي كبير.");
}
