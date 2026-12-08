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

// Admin tarafında randevu listesi, tarih/hekim değiştirme ve silme işlemleri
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

        // Dolu olan her filtre sorguya ayrı bir Where olarak ekleniyor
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
            // Bitiş gününü de dahil etmek için ertesi günün başına kadar alıyoruz
            var bitZaman = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic < bitZaman);
        }

        // En yeni 300 randevuyu ilişkili verileriyle çekiyoruz
        var liste = await sorgu
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .OrderByDescending(r => r.Baslangic)
            .Take(300)
            .ToListAsync();

        // Tablo sahip ve işlem sütunlarıyla birlikte gösteriliyor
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

        // İptal edilmiş ya da tamamlanmış randevu düzenlenemiyor
        if (r.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi))
        {
            TempData["Hata"] = "Sadece onay bekleyen veya onaylanmış randevular düzenlenebilir.";
            return RedirectToAction("Details", "Randevular", new { area = "", id });
        }

        // Formu randevunun mevcut hekim, tarih ve saatiyle açıyoruz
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
            // Çakışma ve müsaitlik kontrollerini servis yapıyor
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
        // Silme işlemini servise bırakıp sonucu bildiriyoruz
        var sonuc = await _randevular.SilAsync(id, User.IslemYapanOlarak());
        if (sonuc.Basarili)
            TempData["Basari"] = "Randevu kaydı silindi.";
        else
            TempData["Hata"] = sonuc.Hata;

        return RedirectToAction(nameof(Index));
    }

    // Randevuyu hizmet, hayvan ve hekim bilgileriyle getiriyoruz
    private Task<Randevu?> DetayliGetirAsync(int id) =>
        _db.Randevular.AsNoTracking()
            .Include(r => r.Hizmet)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .FirstOrDefaultAsync(r => r.Id == id);

    // Düzenleme sayfasındaki özet metni ve hekim listesini dolduruyoruz
    private async Task SayfaBilgileriniDoldurAsync(RandevuDuzenleModel model, Randevu r)
    {
        model.Ozet = $"{r.EvcilHayvan!.Ad} ({r.EvcilHayvan.Sahip!.Ad} {r.EvcilHayvan.Sahip.Soyad}) - " +
                     $"{r.Hizmet!.Ad}, {r.SureDakika} dk";
        model.MevcutZaman = $"{r.Baslangic:dd.MM.yyyy HH:mm} - " +
                            TurkceAdlar.HekimAdi(r.Veteriner!.Unvan, r.Veteriner.Kullanici!.Ad, r.Veteriner.Kullanici.Soyad);
        // Listede sadece bu hizmeti veren hekimler çıkıyor
        model.Hekimler = await HekimSecenekleriAsync(r.HizmetId);
    }

    // Hizmet verilmişse ona göre süzülen hekim açılır listesi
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
