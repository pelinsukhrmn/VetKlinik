using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Areas.Admin.Controllers;

public class AsiSablonlariController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public AsiSablonlariController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var model = new AsiSablonuSayfaModel
        {
            Liste = await _db.AsiSablonlari.AsNoTracking()
                .OrderBy(s => s.Tur).ThenBy(s => s.AsiAdi)
                .Select(s => new AsiSablonuSatiri(s.Id, s.AsiAdi, s.Tur, s.TekrarAraligiGun,
                    s.Aciklama, s.AktifMi, s.AsiKayitlari.Count))
                .ToListAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "Yeni")] AsiSablonuFormModel model)
    {
        await BenzersizMiKontrolEt(model);
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Index));
        }

        var sablon = new AsiSablonu();
        FormuEntityeAktar(model, sablon);
        _db.AsiSablonlari.Add(sablon);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{sablon.AsiAdi}\" şablonu eklendi.";
        return RedirectToAction(nameof(Index));
    }

    public async Task<IActionResult> Edit(int id)
    {
        var s = await _db.AsiSablonlari.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (s is null)
            return NotFound();

        return View(new AsiSablonuFormModel
        {
            Id = s.Id,
            AsiAdi = s.AsiAdi,
            Tur = s.Tur,
            TekrarAraligiGun = s.TekrarAraligiGun,
            Aciklama = s.Aciklama,
            AktifMi = s.AktifMi
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AsiSablonuFormModel model)
    {
        var s = await _db.AsiSablonlari.FirstOrDefaultAsync(x => x.Id == id);
        if (s is null)
            return NotFound();

        model.Id = id;
        await BenzersizMiKontrolEt(model);
        if (!ModelState.IsValid)
            return View(model);

        FormuEntityeAktar(model, s);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{s.AsiAdi}\" şablonu güncellendi. Daha önce girilmiş aşı kayıtlarının tarihleri değişmez.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _db.AsiSablonlari.FirstOrDefaultAsync(x => x.Id == id);
        if (s is null)
            return NotFound();

        // Aşı kayıtları silinmez; SetNull ile sadece şablon bağlantıları boşaltılır
        _db.AsiSablonlari.Remove(s);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{s.AsiAdi}\" şablonu silindi. Bu şablonla girilmiş aşı kayıtları korunuyor.";
        return RedirectToAction(nameof(Index));
    }

    private async Task BenzersizMiKontrolEt(AsiSablonuFormModel model)
    {
        if (string.IsNullOrWhiteSpace(model.AsiAdi))
            return;

        var ad = model.AsiAdi.Trim();
        if (await _db.AsiSablonlari.AnyAsync(s => s.Tur == model.Tur && s.AsiAdi == ad && s.Id != model.Id))
            ModelState.AddModelError(nameof(model.AsiAdi), "Bu tür için aynı adla bir şablon zaten var.");
    }

    private static void FormuEntityeAktar(AsiSablonuFormModel model, AsiSablonu s)
    {
        s.AsiAdi = model.AsiAdi.Trim();
        s.Tur = model.Tur;
        s.TekrarAraligiGun = model.TekrarAraligiGun;
        s.Aciklama = string.IsNullOrWhiteSpace(model.Aciklama) ? null : model.Aciklama.Trim();
        s.AktifMi = model.AktifMi;
    }
}