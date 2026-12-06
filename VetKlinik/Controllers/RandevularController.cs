using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Üye, veteriner ve admin bu controller'ı ortak kullanır. Kim neyi görebilir sorusunun cevabı
// RandevuService.ErisilebilirRandevular'da; kim ne yapabilir sorusunun cevabı da yine serviste.
[Authorize]
public class RandevularController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IRandevuService _randevular;

    public RandevularController(ApplicationDbContext db, IRandevuService randevular)
    {
        _db = db;
        _randevular = randevular;
    }

    // "Randevularım": yaklaşan aktif randevular ve geri kalanlar ayrı tabloda
    public async Task<IActionResult> Index()
    {
        var yapan = User.IslemYapanOlarak();
        var simdi = DateTime.Now;

        var randevular = await DetayliSorgu(yapan)
            .OrderBy(r => r.Baslangic)
            .ToListAsync();

        bool yaklasanMi(Randevu r) => r.Baslangic >= simdi &&
            r.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi;

        ViewBag.Yaklasan = new RandevuTabloModel
        {
            Satirlar = randevular.Where(yaklasanMi).Select(r => Satir(r, yapan)).ToList(),
            BosMesaj = "Yaklaşan randevunuz yok."
        };
        ViewBag.Gecmis = new RandevuTabloModel
        {
            Satirlar = randevular.Where(r => !yaklasanMi(r)).OrderByDescending(r => r.Baslangic)
                .Select(r => Satir(r, yapan)).ToList(),
            BosMesaj = "Geçmiş randevu yok."
        };
        return View();
    }

    // ---------------- Randevu alma ----------------

    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Create(int? hayvanId)
    {
        var model = new RandevuFormModel
        {
            EvcilHayvanId = hayvanId,
            Tarih = DateOnly.FromDateTime(DateTime.Today.AddDays(1))
        };
        await SecenekleriDoldurAsync(model);

        if (model.Hayvanlar.Count == 0)
        {
            TempData["Hata"] = "Randevu alabilmek için önce evcil hayvanınızı ekleyin.";
            return RedirectToAction("Create", "EvcilHayvanlar");
        }
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Create(RandevuFormModel model)
    {
        if (ModelState.IsValid)
        {
            var istek = new RandevuIstegi(
                model.EvcilHayvanId!.Value,
                model.HizmetId!.Value,
                model.VeterinerId!.Value,
                model.Tarih!.Value.ToDateTime(model.Saat!.Value),
                model.SahipNotu);

            // Tüm iş kuralları (müsaitlik, izin, çakışma, sahiplik) serviste
            var sonuc = await _randevular.OlusturAsync(istek, User.IslemYapanOlarak());
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu talebiniz alındı. Hekim onayladığında durumu \"Onaylandı\" olacak.";
                return RedirectToAction(nameof(Details), new { id = sonuc.Veri!.Id });
            }

            // Servisin açıklayıcı mesajı formun üstünde gösterilir, girilen değerler korunur
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    // jQuery: hizmet değişince hekim listesini doldurmak için. GET /Randevular/Hekimler?hizmetId=3
    public async Task<IActionResult> Hekimler(int hizmetId)
    {
        var hekimler = await HekimSecenekleriAsync(hizmetId);
        return Json(hekimler.Select(h => new { id = h.Value, ad = h.Text }));
    }

    // jQuery: seçilen gün ve hekim için ilk boş saatler (bilgi amaçlı, kullanıcı saati yine kendi girer)
    public async Task<IActionResult> BosSaatler(int hizmetId, int veterinerId, DateOnly tarih)
    {
        var saatler = await _randevular.BosSaatleriGetirAsync(hizmetId, tarih, veterinerId);
        return Json(saatler.Take(12).Select(s => s.Baslangic.ToString("HH:mm")));
    }

    // ---------------- Detay ----------------

    public async Task<IActionResult> Details(int id)
    {
        var yapan = User.IslemYapanOlarak();

        // Başkasının randevusu sorguda yok: id değiştirilirse 404
        var r = await DetayliSorgu(yapan)
            .Include(x => x.MuayeneNotu)
            .Include(x => x.DurumGecmisi).ThenInclude(g => g.DegistirenKullanici)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();

        return View(new RandevuDetayModel
        {
            Randevu = r,
            HekimAdi = TurkceAdlar.HekimAdi(r.Veteriner!.Unvan, r.Veteriner.Kullanici!.Ad, r.Veteriner.Kullanici.Soyad),
            SahipAdi = $"{r.EvcilHayvan!.Sahip!.Ad} {r.EvcilHayvan.Sahip.Soyad}",
            Gecmis = r.DurumGecmisi
                .OrderBy(g => g.Tarih)
                .Select(g => new DurumGecmisiSatiri(g.Tarih, g.EskiDurum, g.YeniDurum,
                    $"{g.DegistirenKullanici!.Ad} {g.DegistirenKullanici.Soyad}", g.Aciklama))
                .ToList(),
            IptalEdebilir = _randevular.IslemYapabilirMi(r, RandevuDurumu.IptalEdildi, yapan),
            Onaylayabilir = _randevular.IslemYapabilirMi(r, RandevuDurumu.Onaylandi, yapan),
            NotGirebilir = _randevular.MuayeneNotuGirebilirMi(r, yapan),
            AdminMi = yapan.AdminMi
        });
    }

    // ---------------- Durum değişiklikleri ----------------
    // Düğmenin görünmesi yetmez: kurallar POST'ta serviste tekrar kontrol edilir.

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Onayla(int id, string? donus) =>
        DurumDegistirAsync(id, RandevuDurumu.Onaylandi, null, donus, "Randevu onaylandı.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reddet(int id, string? redNedeni, string? donus) =>
        DurumDegistirAsync(id, RandevuDurumu.Reddedildi, redNedeni, donus, "Randevu reddedildi.");

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Iptal(int id, string? aciklama, string? donus) =>
        DurumDegistirAsync(id, RandevuDurumu.IptalEdildi, aciklama, donus, "Randevu iptal edildi.");

    // ---------------- Muayene notu ----------------

    public async Task<IActionResult> MuayeneNotu(int id)
    {
        var yapan = User.IslemYapanOlarak();
        var r = await DetayliSorgu(yapan).Include(x => x.MuayeneNotu).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        if (!_randevular.MuayeneNotuGirebilirMi(r, yapan))
            return Forbid();   // görebiliyor (örn. hayvan sahibi) ama not giremez

        var olcum = await _db.KiloOlcumleri.AsNoTracking().FirstOrDefaultAsync(k => k.RandevuId == id);
        var model = new MuayeneNotuFormModel
        {
            Bulgular = r.MuayeneNotu?.Bulgular ?? string.Empty,
            Tedavi = r.MuayeneNotu?.Tedavi,
            Kilo = olcum?.Kilo
        };
        OzetDoldur(model, r);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MuayeneNotu(int id, MuayeneNotuFormModel model)
    {
        var yapan = User.IslemYapanOlarak();

        if (ModelState.IsValid)
        {
            var sonuc = await _randevular.MuayeneNotuKaydetAsync(id,
                new MuayeneNotuIstegi(model.Bulgular, model.Tedavi, model.Kilo), yapan);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Muayene notu kaydedildi.";
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError(string.Empty, sonuc.Hata!);
        }

        var r = await DetayliSorgu(yapan).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();
        OzetDoldur(model, r);
        return View(model);
    }

    // ---------------- Takvim dosyası (.ics) ----------------

    public async Task<IActionResult> Takvim(int id)
    {
        var yapan = User.IslemYapanOlarak();
        var r = await DetayliSorgu(yapan).FirstOrDefaultAsync(x => x.Id == id);
        if (r is null)
            return NotFound();

        if (r.Durum != RandevuDurumu.Onaylandi)
        {
            TempData["Hata"] = "Takvim dosyası sadece onaylanmış randevular için indirilebilir.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var hekim = TurkceAdlar.HekimAdi(r.Veteriner!.Unvan, r.Veteriner.Kullanici!.Ad, r.Veteriner.Kullanici.Soyad);
        var ics = TakvimDosyasi.Olustur(
            r.Id, r.Baslangic, r.Bitis,
            baslik: $"{r.Hizmet!.Ad} - {r.EvcilHayvan!.Ad}",
            aciklama: $"Hekim: {hekim}\nSüre: {r.SureDakika} dk\nÜcret: {r.Ucret:C}",
            olusturma: DateTime.Now);

        return File(Encoding.UTF8.GetBytes(ics), "text/calendar; charset=utf-8", $"randevu-{r.Id}.ics");
    }

    // ---------------- Yardımcılar ----------------

    // Listelerde ve detayda gereken ilişkiler. Her zaman erişim kuralından geçer.
    private IQueryable<Randevu> DetayliSorgu(IslemYapan yapan) =>
        _randevular.ErisilebilirRandevular(yapan).AsNoTracking()
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip);

    private RandevuSatiri Satir(Randevu r, IslemYapan yapan) => RandevuSatiri.Olustur(r, _randevular, yapan);

    private async Task<IActionResult> DurumDegistirAsync(int id, RandevuDurumu yeniDurum, string? aciklama,
        string? donus, string basariMesaji)
    {
        var sonuc = await _randevular.DurumDegistirAsync(id, yeniDurum, User.IslemYapanOlarak(), aciklama);
        if (sonuc.Basarili)
            TempData["Basari"] = basariMesaji;
        else
            TempData["Hata"] = sonuc.Hata;

        // Açık yönlendirme (open redirect) olmasın: sadece kendi sitemizin adresine dönülür
        if (!string.IsNullOrEmpty(donus) && Url.IsLocalUrl(donus))
            return LocalRedirect(donus);
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task SecenekleriDoldurAsync(RandevuFormModel model)
    {
        var kullaniciId = User.IslemYapanOlarak().KullaniciId;

        // Sadece kendi hayvanları listelenir (seçilmiş id başkasınınsa servis zaten reddeder)
        model.Hayvanlar = await _db.EvcilHayvanlar.AsNoTracking()
            .Where(h => h.SahipId == kullaniciId)
            .OrderBy(h => h.Ad)
            .Select(h => new SelectListItem(h.Ad, h.Id.ToString()))
            .ToListAsync();

        model.Hizmetler = await _db.Hizmetler.AsNoTracking()
            .Where(h => h.AktifMi)
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetSecenegi(h.Id, h.Ad, h.SureDakika, h.Ucret))
            .ToListAsync();

        model.HizmetId ??= model.Hizmetler.FirstOrDefault()?.Id;
        model.Hekimler = model.HizmetId is int hizmetId
            ? await HekimSecenekleriAsync(hizmetId)
            : new List<SelectListItem>();
    }

    // Seçilen hizmeti veren hekimler (uzmanlıklarıyla birlikte)
    private async Task<List<SelectListItem>> HekimSecenekleriAsync(int hizmetId)
    {
        var hekimler = await _db.Veterinerler.AsNoTracking()
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId && h.AktifMi))
            .OrderBy(v => v.Kullanici!.Ad)
            .Select(v => new
            {
                v.Id,
                v.Unvan,
                v.Kullanici!.Ad,
                v.Kullanici.Soyad,
                Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).ToList()
            })
            .ToListAsync();

        return hekimler.Select(v => new SelectListItem(
                TurkceAdlar.HekimAdi(v.Unvan, v.Ad, v.Soyad) +
                (v.Uzmanliklar.Count > 0 ? $" ({string.Join(", ", v.Uzmanliklar)})" : ""),
                v.Id.ToString()))
            .ToList();
    }

    private static void OzetDoldur(MuayeneNotuFormModel model, Randevu r)
    {
        model.RandevuId = r.Id;
        model.Tamamlanmis = r.Durum == RandevuDurumu.Tamamlandi;
        model.Ozet = $"{r.EvcilHayvan!.Ad} ({TurkceAdlar.Tur(r.EvcilHayvan.Tur)}) - {r.Hizmet!.Ad}, " +
                     $"{r.Baslangic:dd.MM.yyyy HH:mm}";
    }
}
