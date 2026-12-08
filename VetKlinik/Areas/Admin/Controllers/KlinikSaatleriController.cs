using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;

namespace VetKlinik.Areas.Admin.Controllers;

public class KlinikSaatleriController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;

    public KlinikSaatleriController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var kayitlar = await _db.KlinikCalismaSaatleri.AsNoTracking().ToListAsync();

        // Hafta Pazartesi'den başlıyor, kaydı olmayan gün kapalı görünüyor
        var model = new KlinikSaatleriModel
        {
            Satirlar = TurkceAdlar.HaftaSirasi.Select(gun =>
            {
                var k = kayitlar.FirstOrDefault(x => x.Gun == gun);
                return new KlinikSaatSatiri
                {
                    Gun = gun,
                    AcilisSaati = k?.AcilisSaati ?? new TimeOnly(9, 0),
                    KapanisSaati = k?.KapanisSaati ?? new TimeOnly(18, 0),
                    KapaliMi = k?.KapaliMi ?? true
                };
            }).ToList()
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(KlinikSaatleriModel model)
    {
        // Açık günlerde kapanış saati açılıştan önce olamaz
        for (var i = 0; i < model.Satirlar.Count; i++)
        {
            var s = model.Satirlar[i];
            if (!s.KapaliMi && s.KapanisSaati <= s.AcilisSaati)
                ModelState.AddModelError($"Satirlar[{i}].KapanisSaati",
                    $"{TurkceAdlar.Gun(s.Gun)}: kapanış saati açılıştan sonra olmalıdır.");
        }

        if (!ModelState.IsValid)
            return View(model);

        // Her gün için kayıt varsa güncelliyor, yoksa yenisini ekliyoruz
        var kayitlar = await _db.KlinikCalismaSaatleri.ToListAsync();
        foreach (var s in model.Satirlar)
        {
            var k = kayitlar.FirstOrDefault(x => x.Gun == s.Gun);
            if (k is null)
            {
                k = new KlinikCalismaSaati { Gun = s.Gun };
                _db.KlinikCalismaSaatleri.Add(k);
            }
            k.AcilisSaati = s.AcilisSaati;
            k.KapanisSaati = s.KapanisSaati;
            k.KapaliMi = s.KapaliMi;
        }
        await _db.SaveChangesAsync();

        // Yeni saatlerin dışında kalan hekim aralıklarını sayıp admini uyarıyoruz
        var musaitlikler = await _db.VeterinerMusaitlikleri.AsNoTracking().ToListAsync();
        var disariTasan = musaitlikler.Count(m =>
        {
            var s = model.Satirlar.First(x => x.Gun == m.Gun);
            return s.KapaliMi || m.BaslangicSaati < s.AcilisSaati || m.BitisSaati > s.KapanisSaati;
        });

        TempData["Basari"] = disariTasan == 0
            ? "Klinik çalışma saatleri kaydedildi."
            : $"Klinik çalışma saatleri kaydedildi. Dikkat: {disariTasan} hekim çalışma aralığı yeni klinik saatlerinin dışında kalıyor. Bu aralıklara randevu verilmeyecek; hekim sayfalarından düzenleyebilirsiniz.";
        return RedirectToAction(nameof(Index));
    }
}