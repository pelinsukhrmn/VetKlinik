using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.ViewModels;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

[Authorize]
public class EvcilHayvanlarController : Controller
{
    // Fotoğraf için izin verilen uzantılar ve en büyük boyut
    private static readonly string[] IzinliUzantilar = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaksimumFotografBoyutu = 2 * 1024 * 1024;   // 2 MB

    private readonly ApplicationDbContext _db;
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly IRandevuService _randevular;
    private readonly IWebHostEnvironment _ortam;

    public EvcilHayvanlarController(ApplicationDbContext db, IEvcilHayvanService hayvanlar,
        IRandevuService randevular, IWebHostEnvironment ortam)
    {
        _db = db;
        _hayvanlar = hayvanlar;
        _randevular = randevular;
        _ortam = ortam;
    }

    // Kullanıcının görebildiği hayvanları kart olarak listeliyoruz
    public async Task<IActionResult> Index()
    {
        var yapan = User.IslemYapanOlarak();

        var liste = await _hayvanlar.ErisilebilirHayvanlar(yapan).AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new EvcilHayvanKart
            {
                Id = h.Id,
                Ad = h.Ad,
                Tur = h.Tur,
                Irk = h.Irk,
                DogumTarihi = h.DogumTarihi,
                Kilo = h.Kilo,
                FotografYolu = h.FotografYolu,
                SahipAdi = h.Sahip!.Ad + " " + h.Sahip.Soyad,
                KendisininMi = h.SahipId == yapan.KullaniciId
            })
            .ToListAsync();

        return View(liste);
    }

    public async Task<IActionResult> Details(int id)
    {
        var yapan = User.IslemYapanOlarak();

        // Hayvanı aşı ve kilo kayıtlarıyla çekiyoruz, başkasınınsa 404
        var hayvan = await _hayvanlar.ErisilebilirHayvanlar(yapan).AsNoTracking()
            .Include(h => h.Sahip)
            .Include(h => h.AsiKayitlari)
            .Include(h => h.KiloOlcumleri)
            .AsSplitQuery()
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();

        // Son 20 randevu, hekim sadece kendi randevularını görüyor
        var randevular = await _randevular.ErisilebilirRandevular(yapan).AsNoTracking()
            .Where(r => r.EvcilHayvanId == id)
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .OrderByDescending(r => r.Baslangic)
            .Take(20)
            .ToListAsync();

        // Yetkiler, aşı takvimi ve kilo grafiği verisi modele ekleniyor
        return View(new EvcilHayvanDetayModel
        {
            Hayvan = hayvan,
            SahipAdi = $"{hayvan.Sahip!.Ad} {hayvan.Sahip.Soyad}",
            Duzenleyebilir = _hayvanlar.DuzenleyebilirMi(hayvan, yapan),
            AsiGirebilir = _hayvanlar.AsiGirebilirMi(hayvan, yapan),
            RandevuAlabilir = hayvan.SahipId == yapan.KullaniciId && User.IsInRole(Roller.Uye),
            Asilar = AsiTakvimi.Hesapla(hayvan.AsiKayitlari, DateOnly.FromDateTime(DateTime.Today)),
            KiloNoktalari = hayvan.KiloOlcumleri
                .OrderBy(k => k.OlcumTarihi)
                .Select(k => new KiloNoktasi(k.OlcumTarihi.ToString("dd.MM.yyyy"), k.Kilo, k.RandevuId != null))
                .ToList(),
            Randevular = randevular.Select(r => RandevuSatiri.Olustur(r, _randevular, yapan)).ToList()
        });
    }

    // Hayvanı sadece üye kendi adına ekleyebiliyor
    [Authorize(Roles = Roller.Uye)]
    public IActionResult Create()
    {
        return View(new EvcilHayvanFormModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = Roller.Uye)]
    public async Task<IActionResult> Create(EvcilHayvanFormModel model)
    {
        EkKontrolleriYap(model);
        if (!ModelState.IsValid)
            return View(model);

        var hayvan = new EvcilHayvan
        {
            // Sahibi formdan değil oturumdaki kullanıcıdan alıyoruz
            SahipId = User.IslemYapanOlarak().KullaniciId
        };
        FormuEntityeAktar(model, hayvan);
        KiloOlcumuEkle(hayvan, model.Kilo!.Value);

        // Fotoğraf seçildiyse diske kaydediyoruz
        if (model.Fotograf is not null)
            hayvan.FotografYolu = await FotografKaydetAsync(model.Fotograf);

        _db.EvcilHayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{hayvan.Ad} eklendi.";
        return RedirectToAction(nameof(Details), new { id = hayvan.Id });
    }

    // Düzenleme formunu hayvanın mevcut bilgileriyle açıyoruz
    public async Task<IActionResult> Edit(int id)
    {
        var (hayvan, sonuc) = await DuzenlenecekHayvaniGetirAsync(id, izle: false);
        if (hayvan is null)
            return sonuc!;

        return View(new EvcilHayvanFormModel
        {
            Id = hayvan.Id,
            Ad = hayvan.Ad,
            Tur = hayvan.Tur,
            Irk = hayvan.Irk,
            DogumTarihi = hayvan.DogumTarihi,
            Kilo = hayvan.Kilo,
            MevcutFotografYolu = hayvan.FotografYolu
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EvcilHayvanFormModel model)
    {
        var (hayvan, sonuc) = await DuzenlenecekHayvaniGetirAsync(id, izle: true);
        if (hayvan is null)
            return sonuc!;

        // Form hatalı dönerse mevcut fotoğraf yine görünsün
        model.Id = id;
        model.MevcutFotografYolu = hayvan.FotografYolu;

        EkKontrolleriYap(model);
        if (!ModelState.IsValid)
            return View(model);

        FormuEntityeAktar(model, hayvan);

        // Kilo değiştiyse bugünün ölçümü olarak kilo geçmişine ekliyoruz
        if (hayvan.Kilo != model.Kilo!.Value)
            KiloOlcumuEkle(hayvan, model.Kilo.Value);

        // Yeni fotoğraf eskisinin yerine geçiyor ya da istenirse kaldırılıyor
        if (model.Fotograf is not null)
        {
            FotografSil(hayvan.FotografYolu);
            hayvan.FotografYolu = await FotografKaydetAsync(model.Fotograf);
        }
        else if (model.FotografiKaldir)
        {
            FotografSil(hayvan.FotografYolu);
            hayvan.FotografYolu = null;
        }

        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{hayvan.Ad} güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Delete(int id)
    {
        var (hayvan, sonuc) = await DuzenlenecekHayvaniGetirAsync(id, izle: false);
        if (hayvan is null)
            return sonuc!;

        // Onay sayfasında randevu sayısını da gösteriyoruz
        ViewBag.RandevuSayisi = await _db.Randevular.CountAsync(r => r.EvcilHayvanId == id);
        return View(hayvan);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var (hayvan, sonuc) = await DuzenlenecekHayvaniGetirAsync(id, izle: true);
        if (hayvan is null)
            return sonuc!;

        // Randevu geçmişi olan hayvan silinemiyor
        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvanId == id))
        {
            TempData["Hata"] = $"{hayvan.Ad} için randevu kayıtları olduğu için silinemez. Muayene geçmişi korunmalıdır.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Fotoğrafı da silip hayvanı aşı ve kilo kayıtlarıyla birlikte kaldırıyoruz
        FotografSil(hayvan.FotografYolu);
        _db.EvcilHayvanlar.Remove(hayvan);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // Göremediği hayvanda 404, görüp düzenleyemediğinde 403 dönüyoruz
    private async Task<(EvcilHayvan? Hayvan, IActionResult? Sonuc)> DuzenlenecekHayvaniGetirAsync(int id, bool izle)
    {
        var yapan = User.IslemYapanOlarak();
        var sorgu = _hayvanlar.ErisilebilirHayvanlar(yapan).Include(h => h.KiloOlcumleri);
        var hayvan = izle
            ? await sorgu.FirstOrDefaultAsync(h => h.Id == id)
            : await sorgu.AsNoTracking().FirstOrDefaultAsync(h => h.Id == id);

        if (hayvan is null)
            return (null, NotFound());
        if (!_hayvanlar.DuzenleyebilirMi(hayvan, yapan))
            return (null, Forbid());

        return (hayvan, null);
    }

    private void EkKontrolleriYap(EvcilHayvanFormModel model)
    {
        // Doğum tarihi 50 yıldan eski olamaz
        if (model.DogumTarihi is DateOnly dogum && dogum < DateOnly.FromDateTime(DateTime.Today).AddYears(-50))
            ModelState.AddModelError(nameof(model.DogumTarihi), "Doğum tarihi 50 yıldan eski olamaz.");

        // Fotoğrafın uzantısını ve boyutunu kontrol ediyoruz
        if (model.Fotograf is not null)
        {
            var uzanti = Path.GetExtension(model.Fotograf.FileName).ToLowerInvariant();
            if (!IzinliUzantilar.Contains(uzanti))
                ModelState.AddModelError(nameof(model.Fotograf), "Sadece JPG, PNG veya WEBP yüklenebilir.");
            else if (model.Fotograf.Length > MaksimumFotografBoyutu)
                ModelState.AddModelError(nameof(model.Fotograf), "Fotoğraf en fazla 2 MB olabilir.");
        }
    }

    // Formdaki temel bilgileri hayvana aktarıyoruz
    private static void FormuEntityeAktar(EvcilHayvanFormModel model, EvcilHayvan hayvan)
    {
        hayvan.Ad = model.Ad.Trim();
        hayvan.Tur = model.Tur;
        hayvan.Irk = string.IsNullOrWhiteSpace(model.Irk) ? null : model.Irk.Trim();
        hayvan.DogumTarihi = model.DogumTarihi!.Value;
    }

    private static void KiloOlcumuEkle(EvcilHayvan hayvan, decimal kilo)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        // Aynı gün tekrar düzeltilirse yeni ölçüm yerine o günkü güncelleniyor
        var bugunku = hayvan.KiloOlcumleri.FirstOrDefault(k => k.OlcumTarihi == bugun && k.RandevuId == null);
        if (bugunku is null)
            hayvan.KiloOlcumleri.Add(new KiloOlcumu { OlcumTarihi = bugun, Kilo = kilo });
        else
            bugunku.Kilo = kilo;

        hayvan.Kilo = kilo;
    }

    private async Task<string> FotografKaydetAsync(IFormFile dosya)
    {
        // Dosyaya kullanıcının verdiği ad yerine rastgele bir ad veriyoruz
        var uzanti = Path.GetExtension(dosya.FileName).ToLowerInvariant();
        var klasor = Path.Combine(_ortam.WebRootPath, "uploads", "hayvanlar");
        Directory.CreateDirectory(klasor);

        var dosyaAdi = $"{Guid.NewGuid():N}{uzanti}";
        await using var akis = System.IO.File.Create(Path.Combine(klasor, dosyaAdi));
        await dosya.CopyToAsync(akis);

        return $"/uploads/hayvanlar/{dosyaAdi}";
    }

    private void FotografSil(string? yol)
    {
        // Sadece kendi yükleme klasörümüzdeki dosyaları siliyoruz
        if (string.IsNullOrEmpty(yol) || !yol.StartsWith("/uploads/hayvanlar/"))
            return;

        var tamYol = Path.Combine(_ortam.WebRootPath, yol.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(tamYol))
            System.IO.File.Delete(tamYol);
    }
}