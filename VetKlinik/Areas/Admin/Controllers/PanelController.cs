using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models.Enums;

namespace VetKlinik.Areas.Admin.Controllers;

public class PanelController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public PanelController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        // Bugünün başı ve yarının başı arasını sayım için kullanıyoruz
        var bugun = DateTime.Today;
        var yarin = bugun.AddDays(1);

        // Paneldeki özet kartlarının sayıları
        var model = new PanelOzetModel
        {
            BekleyenRandevu = await _db.Randevular.CountAsync(r => r.Durum == RandevuDurumu.Bekliyor),
            BugunkuRandevu = await _db.Randevular.CountAsync(r =>
                r.Baslangic >= bugun && r.Baslangic < yarin &&
                (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)),
            HekimSayisi = await _db.Veterinerler.CountAsync(),
            AktifHizmetSayisi = await _db.Hizmetler.CountAsync(h => h.AktifMi)
        };

        return View(model);
    }
}