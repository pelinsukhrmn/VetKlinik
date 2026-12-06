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

        // Başkasının hayvanı bu sorguda yoktur, bu yüzden 404 döner.
        // AsSplitQuery: iki koleksiyon (aşı, kilo) tek JOIN'de birleşince satırlar çarpılır; ayrı sorgular daha verimli.
        var hayvan = await _hayvanlar.ErisilebilirHayvanlar(yapan).AsNoTracking()
            .Include(h => h.Sahip)
            .Include(h => h.AsiKayitlari)
            .Include(h => h.KiloOlcumleri)
            .AsSplitQuery()
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();

        // Randevu geçmişi de randevu erişim kuralından geçer: hekim sadece kendi randevularını görür
        var randevular = await _randevular.ErisilebilirRandevular(yapan).AsNoTracking()
            .Where(r => r.EvcilHayvanId == id)
            .Include(r => r.Hizmet)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h!.Sahip)
            .OrderByDescending(r => r.Baslangic)
            .Take(20)
            .ToListAsync();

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

    // Hayvan sadece üye tarafından, kendi adına eklenir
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
            // Sahip asla formdan alınmaz, oturumdaki kullanıcıdır
            SahipId = User.IslemYapanOlarak().KullaniciId
        };
        FormuEntityeAktar(model, hayvan);
        KiloOlcumuEkle(hayvan, model.Kilo!.Value);

        if (model.Fotograf is not null)
            hayvan.FotografYolu = await FotografKaydetAsync(model.Fotograf);

        _db.EvcilHayvanlar.Add(hayvan);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{hayvan.Ad} eklendi.";
        return RedirectToAction(nameof(Details), new { id = hayvan.Id });
    }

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

        model.Id = id;
        model.MevcutFotografYolu = hayvan.FotografYolu;

        EkKontrolleriYap(model);
        if (!ModelState.IsValid)
            return View(model);

        FormuEntityeAktar(model, hayvan);

        // Kilo değiştiyse kilo geçmişine de bugünün ölçümü olarak yazılır (6C'deki grafik bunu kullanacak)
        if (hayvan.Kilo != model.Kilo!.Value)
            KiloOlcumuEkle(hayvan, model.Kilo.Value);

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

        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvanId == id))
        {
            TempData["Hata"] = $"{hayvan.Ad} için randevu kayıtları olduğu için silinemez. Muayene geçmişi korunmalıdır.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Aşı kayıtları ve kilo ölçümleri Cascade ile birlikte silinir
        FotografSil(hayvan.FotografYolu);
        _db.EvcilHayvanlar.Remove(hayvan);
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{hayvan.Ad} silindi.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------- Yardımcılar ----------------

    // Görülemeyen hayvan: 404. Görülebilen ama düzenlenemeyen (hekimin hastası): 403.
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
        // "Gelecekte olamaz" kuralı form modelindeki [GelecekTarihOlamaz] attribute'unda
        if (model.DogumTarihi is DateOnly dogum && dogum < DateOnly.FromDateTime(DateTime.Today).AddYears(-50))
            ModelState.AddModelError(nameof(model.DogumTarihi), "Doğum tarihi 50 yıldan eski olamaz.");

        if (model.Fotograf is not null)
        {
            var uzanti = Path.GetExtension(model.Fotograf.FileName).ToLowerInvariant();
            if (!IzinliUzantilar.Contains(uzanti))
                ModelState.AddModelError(nameof(model.Fotograf), "Sadece JPG, PNG veya WEBP yüklenebilir.");
            else if (model.Fotograf.Length > MaksimumFotografBoyutu)
                ModelState.AddModelError(nameof(model.Fotograf), "Fotoğraf en fazla 2 MB olabilir.");
        }
    }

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

        // Aynı gün içinde birden fazla düzeltme yapılırsa tek ölçüm olarak tutulur
        var bugunku = hayvan.KiloOlcumleri.FirstOrDefault(k => k.OlcumTarihi == bugun && k.RandevuId == null);
        if (bugunku is null)
            hayvan.KiloOlcumleri.Add(new KiloOlcumu { OlcumTarihi = bugun, Kilo = kilo });
        else
            bugunku.Kilo = kilo;

        hayvan.Kilo = kilo;
    }

    private async Task<string> FotografKaydetAsync(IFormFile dosya)
    {
        // Kullanıcının verdiği dosya adı kullanılmaz; rastgele bir ad üretilir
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