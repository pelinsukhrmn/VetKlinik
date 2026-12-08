using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Hekim paneli, veterinere sadece kendisine alınmış randevuları gösteriyor
[Authorize(Roles = Roller.Veteriner)]
public class HekimPaneliController : Controller
{
    private readonly IRandevuService _randevular;

    public HekimPaneliController(IRandevuService randevular)
    {
        _randevular = randevular;
    }

    // Filtre bugün, bekleyen, işlem, yaklaşan ya da geçmiş olabiliyor
    public async Task<IActionResult> Index(string filtre = "bugun")
    {
        var yapan = User.IslemYapanOlarak();
        var simdi = DateTime.Now;
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);

        // Sadece hekimi giriş yapan veteriner olan randevular
        var benim = _randevular.ErisilebilirRandevular(yapan)
            .Where(r => r.Veteriner!.KullaniciId == yapan.KullaniciId);

        // Onaylanmış, saati geçmiş ama tamamlanmamış randevular
        var islemBekleyen = benim.Where(r => r.Durum == RandevuDurumu.Onaylandi && r.Baslangic <= simdi);

        // Seçilen filtreye göre sorguyu ve sıralamayı belirliyoruz
        IQueryable<Randevu> secili = filtre switch
        {
            "bekleyen" => benim.Where(r => r.Durum == RandevuDurumu.Bekliyor).OrderBy(r => r.Baslangic),
            "islem" => islemBekleyen.OrderBy(r => r.Baslangic),
            "yaklasan" => benim.Where(r => r.Baslangic >= simdi &&
                    (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi))
                .OrderBy(r => r.Baslangic),
            "gecmis" => benim.Where(r => r.Baslangic < bugun).OrderByDescending(r => r.Baslangic),
            _ => benim.Where(r => r.Baslangic >= bugun && r.Baslangic < yarin).OrderBy(r => r.Baslangic)
        };

        var liste = await secili.AsNoTracking()
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Take(200)
            .ToListAsync();

        // Sekmelerdeki sayaçlar ve tablo ayarları
        var model = new HekimPaneliModel
        {
            Filtre = filtre is "bekleyen" or "islem" or "yaklasan" or "gecmis" ? filtre : "bugun",
            BekleyenSayisi = await benim.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
            NotBekleyenSayisi = await islemBekleyen.CountAsync(),
            Tablo = new RandevuTabloModel
            {
                Satirlar = liste.Select(r => RandevuSatiri.Olustur(r, _randevular, yapan)).ToList(),
                SahipSutunu = true,
                HekimSutunu = false,
                IslemSutunu = true,
                BosMesaj = "Bu filtrede randevu yok."
            }
        };
        return View(model);
    }
}
