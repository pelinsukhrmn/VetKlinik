using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Areas.Admin.Controllers;

public class UzmanliklarController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public UzmanliklarController(ApplicationDbContext db)
    {
        _db = db;
    }

    // Uzmanlık alanlarını kaç hekimde olduklarıyla listeliyoruz
    public async Task<IActionResult> Index()
    {
        var model = new UzmanlikSayfaModel
        {
            Liste = await _db.UzmanlikAlanlari.AsNoTracking()
                .OrderBy(u => u.Ad)
                .Select(u => new UzmanlikSatiri(u.Id, u.Ad, u.Veterinerler.Count))
                .ToListAsync()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create([Bind(Prefix = "Yeni")] UzmanlikFormModel model)
    {
        await AdBenzersizMiKontrolEt(model);
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkHata();
            return RedirectToAction(nameof(Index));
        }

        // Geçerliyse yeni alanı ekliyoruz
        _db.UzmanlikAlanlari.Add(new UzmanlikAlani { Ad = model.Ad.Trim() });
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{model.Ad.Trim()}\" eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // Düzenleme formu için alanın adını getiriyoruz
    public async Task<IActionResult> Edit(int id)
    {
        var u = await _db.UzmanlikAlanlari.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (u is null)
            return NotFound();

        return View(new UzmanlikFormModel { Id = u.Id, Ad = u.Ad });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UzmanlikFormModel model)
    {
        var u = await _db.UzmanlikAlanlari.FirstOrDefaultAsync(x => x.Id == id);
        if (u is null)
            return NotFound();

        model.Id = id;
        await AdBenzersizMiKontrolEt(model);
        if (!ModelState.IsValid)
            return View(model);

        // Yeni adı kaydediyoruz
        u.Ad = model.Ad.Trim();
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{u.Ad}\" güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var u = await _db.UzmanlikAlanlari.Include(x => x.Veterinerler).FirstOrDefaultAsync(x => x.Id == id);
        if (u is null)
            return NotFound();

        var hekimSayisi = u.Veterinerler.Count;

        // Alan silinince sadece hekimlerle olan bağlantıları da gidiyor
        _db.UzmanlikAlanlari.Remove(u);
        await _db.SaveChangesAsync();

        TempData["Basari"] = hekimSayisi == 0
            ? $"\"{u.Ad}\" silindi."
            : $"\"{u.Ad}\" silindi ve {hekimSayisi} hekimin uzmanlık listesinden kaldırıldı.";
        return RedirectToAction(nameof(Index));
    }

    // Aynı adda ikinci bir uzmanlık alanı olmasın
    private async Task AdBenzersizMiKontrolEt(UzmanlikFormModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Ad))
            return;

        var ad = model.Ad.Trim();
        if (await _db.UzmanlikAlanlari.AnyAsync(u => u.Ad == ad && u.Id != model.Id))
            ModelState.AddModelError(nameof(model.Ad), "Bu adla bir uzmanlık alanı zaten var.");
    }
}