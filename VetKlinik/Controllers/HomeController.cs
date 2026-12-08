using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db)
    {
        _db = db;
    }

    // Herkese açık ana sayfa: aktif hizmetler, hekimler ve çalışma saatleri
    public async Task<IActionResult> Index()
    {
        var model = new AnaSayfaModel
        {
            Hizmetler = await _db.Hizmetler.AsNoTracking()
                .Where(h => h.AktifMi)
                .OrderBy(h => h.Ad)
                .Select(h => new AnaSayfaHizmet(h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
                .ToListAsync(),

            // Hekimleri uzmanlıklarıyla birlikte ada göre sıralıyoruz
            Hekimler = (await _db.Veterinerler.AsNoTracking()
                    .Include(v => v.Kullanici)
                    .Include(v => v.Uzmanliklar)
                    .ToListAsync())
                .Select(v => new AnaSayfaHekim(
                    TurkceAdlar.HekimAdi(v.Unvan, v.Kullanici!.Ad, v.Kullanici.Soyad),
                    v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList()))
                .OrderBy(h => h.AdSoyad)
                .ToList(),

            // Çalışma saatleri haftanın gün sırasıyla geliyor
            Saatler = (await _db.KlinikCalismaSaatleri.AsNoTracking().ToListAsync())
                .OrderBy(s => TurkceAdlar.Sira(s.Gun))
                .Select(s => new AnaSayfaSaat(s.Gun, s.AcilisSaati, s.KapanisSaati, s.KapaliMi))
                .ToList()
        };

        return View(model);
    }

    // Beklenmeyen hatalarda gösterilen sayfa
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
