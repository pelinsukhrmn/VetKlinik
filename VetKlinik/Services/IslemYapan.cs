using System.Security.Claims;
using VetKlinik.Models;

namespace VetKlinik.Services;

// İşlemi kimin yaptığı. Servis, HTTP isteğinden bağımsız çalışsın diye
// ClaimsPrincipal yerine bu küçük kaydı alır (MVC, API ve MCP aynı servisi kullanır).
public record IslemYapan(string KullaniciId, bool AdminMi, bool VeterinerMi);

public static class ClaimsPrincipalUzantilari
{
    public static IslemYapan IslemYapanOlarak(this ClaimsPrincipal kullanici) => new(
        kullanici.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Oturum açmış kullanıcı bulunamadı."),
        kullanici.IsInRole(Roller.Admin),
        kullanici.IsInRole(Roller.Veteriner));
}