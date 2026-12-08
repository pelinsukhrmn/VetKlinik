using System.Security.Claims;
using VetKlinik.Models;

namespace VetKlinik.Services;

// Servise ClaimsPrincipal yerine işlemi yapanın sade bilgilerini veriyoruz
public record IslemYapan(string KullaniciId, bool AdminMi, bool VeterinerMi);

public static class ClaimsPrincipalUzantilari
{
    // Oturumdaki kullanıcıdan IslemYapan oluşturuyor
    public static IslemYapan IslemYapanOlarak(this ClaimsPrincipal kullanici) => new(
        kullanici.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Oturum açmış kullanıcı bulunamadı."),
        kullanici.IsInRole(Roller.Admin),
        kullanici.IsInRole(Roller.Veteriner));
}