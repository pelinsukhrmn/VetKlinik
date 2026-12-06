using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Areas.Admin.Controllers;

// Admin randevu yönetimi. Onay/red ve detay sayfası ortak RandevularController'da (area'sız);
// burada tüm randevuların listesi, tarih/hekim değiştirme ve silme var.
public class RandevularController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IRandevuService _randevular;

    public RandevularController(ApplicationDbContext db, IRandevuService randevular)
    {
        _db = db;
        _randevular = randevular;
    }

    public async Task<IActionResult> Index([FromQuery] RandevuFiltreModel filtre)
    {
        var yapan = User.IslemYapanOlarak();

        // LINQ: her filtre doluysa sorguya bir Where daha eklenir; SQL'e tek sorgu olarak çevrilir
        var sorgu = _randevular.ErisilebilirRandevular(yapan).AsNoTracking();

        if (filtre.Durum is RandevuDurumu durum)
            sorgu = sorgu.Where(r => r.Durum == durum);

        if (filtre.VeterinerId is int veterinerId)
            sorgu = sorgu.Where(r => r.VeterinerId == veterinerId);

        if (filtre.Baslangic is DateOnly bas)
        {
            var basZaman = bas.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= basZaman);
        }

        if (filtre.Bitis is DateOnly bit)
        {
            // Bitiş günü dahil: ertesi günün 00:00'ından önce başlayanlar
            var bitZaman = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic < bitZaman);
        }

        var liste = await sorgu
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .OrderByDescending(r => r.Baslangic)
            .Take(300)
            .ToListAsync();

        var model = new RandevuYonetimModel
        {
            Filtre = filtre,
            Hekimler = await HekimSecenekleriAsync(hizmetId: null),
            Tablo = new RandevuTabloModel
            {
                Satirlar = liste.Select(r => RandevuSatiri.Olustur(r, _randevular, yapan)).ToList(),
                SahipSutunu = true,
                IslemSutunu = true,
                BosMesaj = "Filtrelere uyan randevu yok."
            }
        };
        return View(model);
    }

    public async Task<IActionResult> Edit(int id)
    {
        var r = await DetayliGetirAsync(id);
        if (r is null)
            return NotFound();

        if (r.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi))
        {
            TempData["Hata"] = "Sadece onay bekleyen veya onaylanmış randevular düzenlenebilir.";
            return RedirectToAction("Details", "Randevular", new { area = "", id });
        }

        var model = new RandevuDuzenleModel
        {
            Id = r.Id,
            VeterinerId = r.VeterinerId,
            Tarih = DateOnly.FromDateTime(r.Baslangic),
            Saat = TimeOnly.FromDateTime(r.Baslangic)
        };
        await SayfaBilgileriniDoldurAsync(model, r);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, RandevuDuzenleModel model)
    {
        var r = await DetayliGetirAsync(id);
        if (r is null)
            return NotFound();

        model.Id = id;
        if (ModelState.IsValid)
        {
            // Çakışma, müsaitlik, izin kuralları serviste; randevunun kendi eski saati hesaba katılmaz
            var sonuc = await _randevular.GuncelleAsync(id, model.VeterinerId!.Value,
                model.Tarih!.Value.ToDateTime(model.Saat!.Value), User.IslemYapanOlarak());
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu güncellendi. Değişiklik durum geçmişine yazıldı.";
                return RedirectToAction("Details", "Randevular", new { area = "", id });
            }
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        await SayfaBilgileriniDoldurAsync(model, r);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var sonuc = await _randevular.SilAsync(id, User.IslemYapanOlarak());
        if (sonuc.Basarili)
            TempData["Basari"] = "Randevu kaydı silindi.";
        else
            TempData["Hata"] = sonuc.Hata;

        return RedirectToAction(nameof(Index));
    }

    // ---------------- Yardımcılar ----------------

    private Task<Randevu?> DetayliGetirAsync(int id) =>
        _db.Randevular.AsNoTracking()
            .Include(r => r.Hizmet)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .FirstOrDefaultAsync(r => r.Id == id);

    private async Task SayfaBilgileriniDoldurAsync(RandevuDuzenleModel model, Randevu r)
    {
        model.Ozet = $"{r.EvcilHayvan!.Ad} ({r.EvcilHayvan.Sahip!.Ad} {r.EvcilHayvan.Sahip.Soyad}) - " +
                     $"{r.Hizmet!.Ad}, {r.SureDakika} dk";
        model.MevcutZaman = $"{r.Baslangic:dd.MM.yyyy HH:mm} - " +
                            TurkceAdlar.HekimAdi(r.Veteriner!.Unvan, r.Veteriner.Kullanici!.Ad, r.Veteriner.Kullanici.Soyad);
        // Sadece bu randevunun hizmetini veren hekimler
        model.Hekimler = await HekimSecenekleriAsync(r.HizmetId);
    }

    private async Task<List<SelectListItem>> HekimSecenekleriAsync(int? hizmetId)
    {
        var hekimler = await _db.Veterinerler.AsNoTracking()
            .Where(v => hizmetId == null || v.Hizmetler.Any(h => h.Id == hizmetId))
            .OrderBy(v => v.Kullanici!.Ad)
            .Select(v => new { v.Id, v.Unvan, v.Kullanici!.Ad, v.Kullanici.Soyad })
            .ToListAsync();

        return hekimler
            .Select(v => new SelectListItem(TurkceAdlar.HekimAdi(v.Unvan, v.Ad, v.Soyad), v.Id.ToString()))
            .ToList();
    }
}
