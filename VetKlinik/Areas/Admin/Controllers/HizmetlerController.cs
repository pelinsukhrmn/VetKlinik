using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Areas.Admin.Controllers;

public class HizmetlerController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public HizmetlerController(ApplicationDbContext db)
    {
        _db = db;
    }

    // Önce aktif hizmetler gelecek şekilde listeyi hazırlıyoruz
    public async Task<IActionResult> Index()
    {
        var hizmetler = await _db.Hizmetler.AsNoTracking()
            .OrderByDescending(h => h.AktifMi).ThenBy(h => h.Ad)
            .Select(h => new HizmetListeSatiri(h.Id, h.Ad, h.SureDakika, h.Ucret, h.AktifMi,
                h.Veterinerler.Count, h.Randevular.Count))
            .ToListAsync();

        return View(hizmetler);
    }

    public IActionResult Create()
    {
        return View(new HizmetFormModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(HizmetFormModel model)
    {
        await AdBenzersizMiKontrolEt(model);
        if (!ModelState.IsValid)
            return View(model);

        // Yeni hizmeti oluşturup kaydediyoruz
        var hizmet = new Hizmet();
        FormuEntityeAktar(model, hizmet);
        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti eklendi.";
        return RedirectToAction(nameof(Index));
    }

    // Seçilen hizmetin bilgileri forma aktarılıyor
    public async Task<IActionResult> Edit(int id)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();

        return View(new HizmetFormModel
        {
            Id = hizmet.Id,
            Ad = hizmet.Ad,
            Aciklama = hizmet.Aciklama,
            SureDakika = hizmet.SureDakika,
            Ucret = hizmet.Ucret,
            AktifMi = hizmet.AktifMi
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, HizmetFormModel model)
    {
        var hizmet = await _db.Hizmetler.FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();

        // Düzenlenen kaydın id'sini formdan değil adresten alıyoruz
        model.Id = id;

        await AdBenzersizMiKontrolEt(model);
        if (!ModelState.IsValid)
            return View(model);

        FormuEntityeAktar(model, hizmet);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // Silme onay sayfası
    public async Task<IActionResult> Delete(int id)
    {
        var satir = await SatirGetirAsync(id);
        if (satir is null)
            return NotFound();

        return View(satir);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var hizmet = await _db.Hizmetler.FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();

        // Randevusu olan hizmeti silmiyoruz, pasif yapılmasını öneriyoruz
        if (await _db.Randevular.AnyAsync(r => r.HizmetId == id))
        {
            TempData["Hata"] = $"\"{hizmet.Ad}\" hizmetine ait randevular olduğu için silinemez. Bunun yerine pasif yapabilirsiniz.";
            return RedirectToAction(nameof(Index));
        }

        _db.Hizmetler.Remove(hizmet);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"\"{hizmet.Ad}\" hizmeti silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AktiflikDegistir(int id)
    {
        var hizmet = await _db.Hizmetler.FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
            return NotFound();

        // Aktif/pasif durumunu tersine çeviriyoruz
        hizmet.AktifMi = !hizmet.AktifMi;
        await _db.SaveChangesAsync();

        TempData["Basari"] = hizmet.AktifMi
            ? $"\"{hizmet.Ad}\" yeniden aktif."
            : $"\"{hizmet.Ad}\" pasif yapıldı. Yeni randevularda görünmeyecek, geçmiş kayıtlar korunuyor.";
        return RedirectToAction(nameof(Index));
    }

    // Tek hizmeti hekim ve randevu sayılarıyla getiriyoruz
    private Task<HizmetListeSatiri?> SatirGetirAsync(int id) =>
        _db.Hizmetler.AsNoTracking()
            .Where(h => h.Id == id)
            .Select(h => new HizmetListeSatiri(h.Id, h.Ad, h.SureDakika, h.Ucret, h.AktifMi,
                h.Veterinerler.Count, h.Randevular.Count))
            .FirstOrDefaultAsync();

    // Aynı adla başka hizmet varsa forma hata ekliyoruz
    private async Task AdBenzersizMiKontrolEt(HizmetFormModel model)
    {
        if (string.IsNullOrWhiteSpace(model.Ad))
            return;

        var ad = model.Ad.Trim();
        if (await _db.Hizmetler.AnyAsync(h => h.Ad == ad && h.Id != model.Id))
            ModelState.AddModelError(nameof(model.Ad), "Bu adla kayıtlı başka bir hizmet var.");
    }

    // Formdaki değerleri hizmet nesnesine yazıyoruz
    private static void FormuEntityeAktar(HizmetFormModel model, Hizmet hizmet)
    {
        hizmet.Ad = model.Ad.Trim();
        hizmet.Aciklama = string.IsNullOrWhiteSpace(model.Aciklama) ? null : model.Aciklama.Trim();
        hizmet.SureDakika = model.SureDakika;
        hizmet.Ucret = model.Ucret;
        hizmet.AktifMi = model.AktifMi;
    }
}