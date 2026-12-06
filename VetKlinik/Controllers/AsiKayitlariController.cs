using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Aşı kayıtları her zaman bir hayvana bağlıdır. Hayvana erişim kuralı EvcilHayvanService'te:
// göremediği hayvan -> 404, görüp aşı giremediği hayvan -> 403.
[Authorize]
public class AsiKayitlariController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IEvcilHayvanService _hayvanlar;

    public AsiKayitlariController(ApplicationDbContext db, IEvcilHayvanService hayvanlar)
    {
        _db = db;
        _hayvanlar = hayvanlar;
    }

    // GET /AsiKayitlari/Create?hayvanId=5
    public async Task<IActionResult> Create(int hayvanId)
    {
        var (hayvan, sonuc) = await HayvanGetirAsync(hayvanId);
        if (hayvan is null)
            return sonuc!;

        var model = new AsiKaydiFormModel { YapilmaTarihi = DateOnly.FromDateTime(DateTime.Today) };
        await SayfaBilgileriniDoldurAsync(model, hayvan, mevcutSablonId: null);

        // Varsayılan olarak listedeki ilk şablon seçili gelsin
        model.AsiSablonuId = model.Sablonlar.FirstOrDefault()?.Id;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int hayvanId, AsiKaydiFormModel model)
    {
        var (hayvan, sonuc) = await HayvanGetirAsync(hayvanId);
        if (hayvan is null)
            return sonuc!;

        var sablon = await KontrolEtAsync(model, hayvan, mevcutSablonId: null);
        if (!ModelState.IsValid)
        {
            await SayfaBilgileriniDoldurAsync(model, hayvan, mevcutSablonId: null);
            return View(model);
        }

        var kayit = new AsiKaydi { EvcilHayvanId = hayvan.Id };
        FormuEntityeAktar(model, kayit, sablon);
        _db.AsiKayitlari.Add(kayit);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{kayit.AsiAdi} aşısı {hayvan.Ad} için kaydedildi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = hayvan.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var (kayit, hayvan, sonuc) = await KayitGetirAsync(id);
        if (kayit is null)
            return sonuc!;

        var model = new AsiKaydiFormModel
        {
            Id = kayit.Id,
            AsiSablonuId = kayit.AsiSablonuId,
            AsiAdi = kayit.AsiAdi,
            YapilmaTarihi = kayit.YapilmaTarihi,
            SonrakiDozTarihi = kayit.SonrakiDozTarihi,
            Notlar = kayit.Notlar
        };
        await SayfaBilgileriniDoldurAsync(model, hayvan!, kayit.AsiSablonuId);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AsiKaydiFormModel model)
    {
        var (kayit, hayvan, sonuc) = await KayitGetirAsync(id);
        if (kayit is null)
            return sonuc!;

        model.Id = id;
        var sablon = await KontrolEtAsync(model, hayvan!, kayit.AsiSablonuId);
        if (!ModelState.IsValid)
        {
            await SayfaBilgileriniDoldurAsync(model, hayvan!, kayit.AsiSablonuId);
            return View(model);
        }

        FormuEntityeAktar(model, kayit, sablon);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{kayit.AsiAdi} kaydı güncellendi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = hayvan!.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var (kayit, hayvan, sonuc) = await KayitGetirAsync(id);
        if (kayit is null)
            return sonuc!;

        _db.AsiKayitlari.Remove(kayit);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{kayit.AsiAdi} kaydı silindi.";
        return RedirectToAction("Details", "EvcilHayvanlar", new { id = hayvan!.Id });
    }

    // ---------------- Yardımcılar ----------------

    private async Task<(EvcilHayvan? Hayvan, IActionResult? Sonuc)> HayvanGetirAsync(int hayvanId)
    {
        var yapan = User.IslemYapanOlarak();
        var hayvan = await _hayvanlar.ErisilebilirHayvanlar(yapan).AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == hayvanId);

        if (hayvan is null)
            return (null, NotFound());
        if (!_hayvanlar.AsiGirebilirMi(hayvan, yapan))
            return (null, Forbid());

        return (hayvan, null);
    }

    // Kayıt id'si adres çubuğunda değiştirilirse: önce kaydın hayvanı bulunur, sonra o hayvana
    // erişim aynı kuralla kontrol edilir. Başkasının aşı kaydı için de 404 döner.
    private async Task<(AsiKaydi? Kayit, EvcilHayvan? Hayvan, IActionResult? Sonuc)> KayitGetirAsync(int id)
    {
        var kayit = await _db.AsiKayitlari.FirstOrDefaultAsync(a => a.Id == id);
        if (kayit is null)
            return (null, null, NotFound());

        var (hayvan, sonuc) = await HayvanGetirAsync(kayit.EvcilHayvanId);
        return hayvan is null ? (null, null, sonuc) : (kayit, hayvan, null);
    }

    // Sunucu tarafı kuralları. Geçerliyse seçilen şablonu (veya null) döndürür.
    private async Task<AsiSablonu?> KontrolEtAsync(AsiKaydiFormModel model, EvcilHayvan hayvan, int? mevcutSablonId)
    {
        AsiSablonu? sablon = null;

        if (model.AsiSablonuId is int sablonId)
        {
            // Şablon hayvanın türüne ait ve aktif olmalı. Düzenlemede, kayıt zaten pasif bir
            // şablona bağlıysa o şablon korunabilir.
            sablon = await _db.AsiSablonlari.AsNoTracking().FirstOrDefaultAsync(s =>
                s.Id == sablonId && s.Tur == hayvan.Tur && (s.AktifMi || s.Id == mevcutSablonId));
            if (sablon is null)
                ModelState.AddModelError(nameof(model.AsiSablonuId), "Seçilen aşı bu hayvanın türü için tanımlı değil.");
        }
        else if (string.IsNullOrWhiteSpace(model.AsiAdi))
        {
            ModelState.AddModelError(nameof(model.AsiAdi), "Listede olmayan bir aşı için aşı adını yazın.");
        }

        if (model.YapilmaTarihi is DateOnly yapilma)
        {
            // "Gelecekte olamaz" kuralı form modelindeki [GelecekTarihOlamaz] attribute'unda
            if (yapilma < hayvan.DogumTarihi)
                ModelState.AddModelError(nameof(model.YapilmaTarihi),
                    $"Aşı tarihi, hayvanın doğum tarihinden ({hayvan.DogumTarihi:dd.MM.yyyy}) önce olamaz.");

            if (model.SonrakiDozTarihi is DateOnly sonraki && sonraki <= yapilma)
                ModelState.AddModelError(nameof(model.SonrakiDozTarihi),
                    "Sonraki doz tarihi, aşının yapıldığı tarihten sonra olmalıdır.");
        }

        return sablon;
    }

    private static void FormuEntityeAktar(AsiKaydiFormModel model, AsiKaydi kayit, AsiSablonu? sablon)
    {
        var yapilma = model.YapilmaTarihi!.Value;

        // Şablon seçildiyse ad şablondan gelir (formdan gelen ad dikkate alınmaz)
        kayit.AsiSablonuId = sablon?.Id;
        kayit.AsiAdi = sablon?.AsiAdi ?? model.AsiAdi!.Trim();
        kayit.YapilmaTarihi = yapilma;

        // Sonraki doz boş bırakıldıysa şablonun tekrar aralığından sunucuda hesaplanır.
        // JavaScript de öneri yapıyor ama kapalıysa veya atlatılırsa sonuç yine doğru olsun.
        kayit.SonrakiDozTarihi = model.SonrakiDozTarihi
            ?? (sablon?.TekrarAraligiGun is int gun ? yapilma.AddDays(gun) : null);

        kayit.Notlar = string.IsNullOrWhiteSpace(model.Notlar) ? null : model.Notlar.Trim();
    }

    private async Task SayfaBilgileriniDoldurAsync(AsiKaydiFormModel model, EvcilHayvan hayvan, int? mevcutSablonId)
    {
        model.EvcilHayvanId = hayvan.Id;
        model.HayvanAdi = hayvan.Ad;
        model.Sablonlar = await _db.AsiSablonlari.AsNoTracking()
            .Where(s => s.Tur == hayvan.Tur && (s.AktifMi || s.Id == mevcutSablonId))
            .OrderBy(s => s.AsiAdi)
            .Select(s => new AsiSablonSecenegi(s.Id, s.AsiAdi, s.TekrarAraligiGun))
            .ToListAsync();
    }
}
