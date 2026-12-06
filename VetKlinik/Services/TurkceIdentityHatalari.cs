using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Services;

// Identity'nin hata mesajları varsayılan olarak İngilizcedir ("Passwords must have at least one digit").
// Program.cs'te .AddErrorDescriber<TurkceIdentityHatalari>() ile bu sınıf kullanılır.
// Kullanıcı adı olarak e-posta kullandığımız için kullanıcı adı mesajları da e-postadan söz eder.
public class TurkceIdentityHatalari : IdentityErrorDescriber
{
    public override IdentityError DefaultError() =>
        Hata(nameof(DefaultError), "Bilinmeyen bir hata oluştu.");

    public override IdentityError ConcurrencyFailure() =>
        Hata(nameof(ConcurrencyFailure), "Kayıt başka biri tarafından değiştirildi. Sayfayı yenileyip tekrar deneyin.");

    public override IdentityError PasswordMismatch() =>
        Hata(nameof(PasswordMismatch), "Şifre hatalı.");

    public override IdentityError InvalidToken() =>
        Hata(nameof(InvalidToken), "Geçersiz veya süresi dolmuş bağlantı.");

    public override IdentityError LoginAlreadyAssociated() =>
        Hata(nameof(LoginAlreadyAssociated), "Bu giriş yöntemi başka bir hesaba bağlı.");

    public override IdentityError InvalidUserName(string? userName) =>
        Hata(nameof(InvalidUserName), $"'{userName}' geçerli bir kullanıcı adı değil.");

    public override IdentityError InvalidEmail(string? email) =>
        Hata(nameof(InvalidEmail), $"'{email}' geçerli bir e-posta adresi değil.");

    public override IdentityError DuplicateUserName(string userName) =>
        Hata(nameof(DuplicateUserName), $"'{userName}' adresiyle kayıtlı bir hesap zaten var.");

    public override IdentityError DuplicateEmail(string email) =>
        Hata(nameof(DuplicateEmail), $"'{email}' adresiyle kayıtlı bir hesap zaten var.");

    public override IdentityError InvalidRoleName(string? role) =>
        Hata(nameof(InvalidRoleName), $"'{role}' geçerli bir rol adı değil.");

    public override IdentityError DuplicateRoleName(string role) =>
        Hata(nameof(DuplicateRoleName), $"'{role}' rolü zaten var.");

    public override IdentityError UserAlreadyHasPassword() =>
        Hata(nameof(UserAlreadyHasPassword), "Kullanıcının zaten bir şifresi var.");

    public override IdentityError UserLockoutNotEnabled() =>
        Hata(nameof(UserLockoutNotEnabled), "Bu kullanıcı için hesap kilitleme açık değil.");

    public override IdentityError UserAlreadyInRole(string role) =>
        Hata(nameof(UserAlreadyInRole), $"Kullanıcı zaten '{role}' rolünde.");

    public override IdentityError UserNotInRole(string role) =>
        Hata(nameof(UserNotInRole), $"Kullanıcı '{role}' rolünde değil.");

    public override IdentityError PasswordTooShort(int length) =>
        Hata(nameof(PasswordTooShort), $"Şifre en az {length} karakter olmalıdır.");

    public override IdentityError PasswordRequiresUniqueChars(int uniqueChars) =>
        Hata(nameof(PasswordRequiresUniqueChars), $"Şifrede en az {uniqueChars} farklı karakter olmalıdır.");

    public override IdentityError PasswordRequiresNonAlphanumeric() =>
        Hata(nameof(PasswordRequiresNonAlphanumeric), "Şifrede en az bir özel karakter (örn. !, *, .) olmalıdır.");

    public override IdentityError PasswordRequiresDigit() =>
        Hata(nameof(PasswordRequiresDigit), "Şifrede en az bir rakam (0-9) olmalıdır.");

    public override IdentityError PasswordRequiresLower() =>
        Hata(nameof(PasswordRequiresLower), "Şifrede en az bir küçük harf (a-z) olmalıdır.");

    public override IdentityError PasswordRequiresUpper() =>
        Hata(nameof(PasswordRequiresUpper), "Şifrede en az bir büyük harf (A-Z) olmalıdır.");

    public override IdentityError RecoveryCodeRedemptionFailed() =>
        Hata(nameof(RecoveryCodeRedemptionFailed), "Kurtarma kodu kullanılamadı.");

    private static IdentityError Hata(string kod, string aciklama) => new() { Code = kod, Description = aciklama };
}
