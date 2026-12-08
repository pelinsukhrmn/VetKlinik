using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Areas.Admin.Models;
using VetKlinik.Data;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Areas.Admin.Controllers;

public class VeterinerlerController : AdminControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinerlerController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    // Hekim listesi sayfası
    public async Task<IActionResult> Index()
    {
        var liste = await SatirSorgusu().ToListAsync();
        return View(liste);
    }

    // Yeni hekim formunu uzmanlık ve hizmet seçenekleriyle açıyoruz
    public async Task<IActionResult> Create()
    {
        var model = new VeterinerOlusturModel();
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VeterinerOlusturModel model)
    {
        if (!ModelState.IsValid)
        {
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        // Hesap, rol ve hekim kaydı tek transaction içinde oluşturuluyor
        await using var islem = await _db.Database.BeginTransactionAsync();

        var kullanici = new ApplicationUser
        {
            UserName = model.Email.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
            Ad = model.Ad.Trim(),
            Soyad = model.Soyad.Trim()
        };

        // Identity hesabı açılamazsa hataları forma yazıyoruz
        var sonuc = await _userManager.CreateAsync(kullanici, model.Sifre);
        if (!sonuc.Succeeded)
        {
            foreach (var hata in sonuc.Errors)
                ModelState.AddModelError(string.Empty, hata.Description);
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        // Hesaba hekim rolü verip hekim kaydını bağlıyoruz
        await _userManager.AddToRoleAsync(kullanici, Roller.Veteriner);

        var veteriner = new Veteriner
        {
            KullaniciId = kullanici.Id,
            Unvan = Temizle(model.Unvan),
            Biyografi = Temizle(model.Biyografi)
        };
        await IliskileriGuncelleAsync(veteriner, model);

        _db.Veterinerler.Add(veteriner);
        await _db.SaveChangesAsync();
        await islem.CommitAsync();

        TempData["Basari"] = $"{kullanici.Ad} {kullanici.Soyad} eklendi. Şimdi çalışma saatlerini tanımlayın.";
        return RedirectToAction(nameof(Details), new { id = veteriner.Id });
    }

    // Düzenleme formu hekimin mevcut seçimleriyle doluyor
    public async Task<IActionResult> Edit(int id)
    {
        var v = await _db.Veterinerler.AsNoTracking()
            .Include(x => x.Kullanici)
            .Include(x => x.Uzmanliklar)
            .Include(x => x.Hizmetler)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null)
            return NotFound();

        var model = new VeterinerFormModel
        {
            Id = v.Id,
            Ad = v.Kullanici!.Ad,
            Soyad = v.Kullanici.Soyad,
            Unvan = v.Unvan,
            Biyografi = v.Biyografi,
            KayitliEmail = v.Kullanici.Email,
            SeciliUzmanlikIdleri = v.Uzmanliklar.Select(u => u.Id).ToList(),
            SeciliHizmetIdleri = v.Hizmetler.Select(h => h.Id).ToList()
        };
        await SecenekleriDoldurAsync(model);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VeterinerFormModel model)
    {
        var v = await _db.Veterinerler
            .Include(x => x.Kullanici)
            .Include(x => x.Uzmanliklar)
            .Include(x => x.Hizmetler)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null)
            return NotFound();

        // E-posta formda değişmiyor, kayıtlı olanı geri koyuyoruz
        model.Id = id;
        model.KayitliEmail = v.Kullanici!.Email;

        if (!ModelState.IsValid)
        {
            await SecenekleriDoldurAsync(model);
            return View(model);
        }

        // Ad, unvan, biyografi ve seçimler güncelleniyor
        v.Kullanici.Ad = model.Ad.Trim();
        v.Kullanici.Soyad = model.Soyad.Trim();
        v.Unvan = Temizle(model.Unvan);
        v.Biyografi = Temizle(model.Biyografi);
        await IliskileriGuncelleAsync(v, model);

        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{v.Kullanici.Ad} {v.Kullanici.Soyad} güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // Detay sayfası: hekimin çalışma saatleri ve izinleri
    public async Task<IActionResult> Details(int id)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        var v = await _db.Veterinerler.AsNoTracking()
            .Include(x => x.Kullanici)
            .Include(x => x.Uzmanliklar)
            .Include(x => x.Hizmetler)
            .Include(x => x.Musaitlikler)
            .Include(x => x.Izinler)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null)
            return NotFound();

        // Saatler gün sırasına göre diziliyor
        var model = new VeterinerDetayModel
        {
            Id = v.Id,
            AdSoyad = $"{v.Kullanici!.Ad} {v.Kullanici.Soyad}",
            Unvan = v.Unvan,
            Email = v.Kullanici.Email ?? string.Empty,
            Biyografi = v.Biyografi,
            Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList(),
            Hizmetler = v.Hizmetler.Select(h => h.Ad).OrderBy(a => a).ToList(),
            Musaitlikler = v.Musaitlikler
                .OrderBy(m => TurkceAdlar.Sira(m.Gun)).ThenBy(m => m.BaslangicSaati).ToList(),
            // Bitmiş izinleri göstermiyoruz
            Izinler = v.Izinler
                .Where(i => i.BitisTarihi >= bugun)
                .OrderBy(i => i.BaslangicTarihi).ToList()
        };
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikEkle(int id, [Bind(Prefix = "YeniMusaitlik")] MusaitlikFormModel model)
    {
        if (!await _db.Veterinerler.AnyAsync(v => v.Id == id))
            return NotFound();

        // Saatler klinik saatlerine uymuyorsa ya da çakışıyorsa ekleme yapılmıyor
        var hata = ModelState.IsValid ? await MusaitlikHatasiAsync(id, model) : "Girilen saatler geçersiz.";
        if (hata is not null)
        {
            TempData["Hata"] = hata;
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.VeterinerMusaitlikleri.Add(new VeterinerMusaitlik
        {
            VeterinerId = id,
            Gun = model.Gun,
            BaslangicSaati = model.BaslangicSaati,
            BitisSaati = model.BitisSaati
        });
        await _db.SaveChangesAsync();

        TempData["Basari"] = $"{TurkceAdlar.Gun(model.Gun)} {model.BaslangicSaati:HH:mm}-{model.BitisSaati:HH:mm} eklendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MusaitlikSil(int id, int musaitlikId)
    {
        // Kaydın bu hekime ait olup olmadığına da bakıyoruz
        var m = await _db.VeterinerMusaitlikleri
            .FirstOrDefaultAsync(x => x.Id == musaitlikId && x.VeterinerId == id);
        if (m is null)
            return NotFound();

        _db.VeterinerMusaitlikleri.Remove(m);
        await _db.SaveChangesAsync();

        TempData["Basari"] = "Çalışma aralığı silindi. Mevcut randevular etkilenmez, sadece yeni randevular bu aralığa alınamaz.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IzinEkle(int id, [Bind(Prefix = "YeniIzin")] IzinFormModel model)
    {
        if (!await _db.Veterinerler.AnyAsync(v => v.Id == id))
            return NotFound();

        // Tarihler hatalıysa ya da başka izinle çakışıyorsa geri dönüyoruz
        var hata = ModelState.IsValid ? await IzinHatasiAsync(id, model) : "Girilen tarihler geçersiz.";
        if (hata is not null)
        {
            TempData["Hata"] = hata;
            return RedirectToAction(nameof(Details), new { id });
        }

        _db.VeterinerIzinleri.Add(new VeterinerIzin
        {
            VeterinerId = id,
            BaslangicTarihi = model.BaslangicTarihi,
            BitisTarihi = model.BitisTarihi,
            Aciklama = Temizle(model.Aciklama)
        });
        await _db.SaveChangesAsync();

        // İzin günlerine düşen aktif randevuları sayıp admini uyarıyoruz
        var aralikBasi = model.BaslangicTarihi.ToDateTime(TimeOnly.MinValue);
        var aralikSonu = model.BitisTarihi.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var etkilenen = await _db.Randevular.CountAsync(r =>
            r.VeterinerId == id &&
            (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) &&
            r.Baslangic >= aralikBasi && r.Baslangic < aralikSonu);

        TempData["Basari"] = etkilenen == 0
            ? "İzin eklendi."
            : $"İzin eklendi. Dikkat: bu tarihlerde {etkilenen} aktif randevu var. Bunlar otomatik iptal edilmedi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IzinSil(int id, int izinId)
    {
        // Sadece bu hekime ait izin silinebiliyor
        var izin = await _db.VeterinerIzinleri
            .FirstOrDefaultAsync(x => x.Id == izinId && x.VeterinerId == id);
        if (izin is null)
            return NotFound();

        _db.VeterinerIzinleri.Remove(izin);
        await _db.SaveChangesAsync();

        TempData["Basari"] = "İzin silindi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // Silme onay sayfası
    public async Task<IActionResult> Delete(int id)
    {
        var satir = await SatirSorgusu().FirstOrDefaultAsync(v => v.Id == id);
        if (satir is null)
            return NotFound();

        return View(satir);
    }

    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var v = await _db.Veterinerler.Include(x => x.Kullanici).FirstOrDefaultAsync(x => x.Id == id);
        if (v is null)
            return NotFound();

        // Randevu geçmişi olan hekim silinmiyor
        if (await _db.Randevular.AnyAsync(r => r.VeterinerId == id))
        {
            TempData["Hata"] = "Bu hekime ait randevular olduğu için silinemez. Randevu geçmişi korunmalıdır.";
            return RedirectToAction(nameof(Index));
        }

        var kullanici = v.Kullanici!;

        // Çalışma saatleri, izinler ve bağlantılar hekimle birlikte siliniyor
        _db.Veterinerler.Remove(v);
        await _db.SaveChangesAsync();

        // Kullanıcı hesabını silmiyoruz; hekimlik yetkisini alıp üye yapıyoruz
        await _userManager.RemoveFromRoleAsync(kullanici, Roller.Veteriner);
        if (!await _userManager.IsInRoleAsync(kullanici, Roller.Uye))
            await _userManager.AddToRoleAsync(kullanici, Roller.Uye);

        TempData["Basari"] = $"{kullanici.Ad} {kullanici.Soyad} hekim kaydı silindi. Kullanıcı hesabı korunuyor ve üye rolüne alındı.";
        return RedirectToAction(nameof(Index));
    }

    // Liste ve silme sayfasında kullanılan ortak satır sorgusu
    private IQueryable<VeterinerListeSatiri> SatirSorgusu()
    {
        var bugun = DateTime.Today;
        return _db.Veterinerler.AsNoTracking()
            .OrderBy(v => v.Kullanici!.Ad).ThenBy(v => v.Kullanici!.Soyad)
            .Select(v => new VeterinerListeSatiri
            {
                Id = v.Id,
                AdSoyad = v.Kullanici!.Ad + " " + v.Kullanici.Soyad,
                Unvan = v.Unvan,
                Email = v.Kullanici.Email ?? "",
                Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).ToList(),
                HizmetSayisi = v.Hizmetler.Count,
                YaklasanRandevuSayisi = v.Randevular.Count(r => r.Baslangic >= bugun &&
                    (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)),
                ToplamRandevuSayisi = v.Randevular.Count
            });
    }

    // Formdaki uzmanlık ve hizmet kutucuklarının seçenekleri
    private async Task SecenekleriDoldurAsync(VeterinerFormModel model)
    {
        model.UzmanlikSecenekleri = await _db.UzmanlikAlanlari.AsNoTracking()
            .OrderBy(u => u.Ad)
            .Select(u => new SecimOgesi(u.Id, u.Ad, true))
            .ToListAsync();

        model.HizmetSecenekleri = await _db.Hizmetler.AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new SecimOgesi(h.Id, h.Ad, h.AktifMi))
            .ToListAsync();
    }

    private async Task IliskileriGuncelleAsync(Veteriner v, VeterinerFormModel model)
    {
        // Seçilen id'lere karşılık gelen kayıtları veritabanından çekiyoruz
        var uzmanliklar = await _db.UzmanlikAlanlari
            .Where(u => model.SeciliUzmanlikIdleri.Contains(u.Id)).ToListAsync();
        var hizmetler = await _db.Hizmetler
            .Where(h => model.SeciliHizmetIdleri.Contains(h.Id)).ToListAsync();

        KoleksiyonuEsitle(v.Uzmanliklar, uzmanliklar, u => u.Id);
        KoleksiyonuEsitle(v.Hizmetler, hizmetler, h => h.Id);
    }

    // Seçilmeyenleri çıkarıp yeni seçilenleri koleksiyona ekliyoruz
    private static void KoleksiyonuEsitle<T>(ICollection<T> mevcut, List<T> secilenler, Func<T, int> idAl)
    {
        var secilenIdler = secilenler.Select(idAl).ToHashSet();
        foreach (var oge in mevcut.Where(o => !secilenIdler.Contains(idAl(o))).ToList())
            mevcut.Remove(oge);

        var mevcutIdler = mevcut.Select(idAl).ToHashSet();
        foreach (var oge in secilenler.Where(s => !mevcutIdler.Contains(idAl(s))))
            mevcut.Add(oge);
    }

    // Çalışma aralığı geçerli değilse hata mesajı, geçerliyse null dönüyor
    private async Task<string?> MusaitlikHatasiAsync(int veterinerId, MusaitlikFormModel m)
    {
        if (m.BitisSaati <= m.BaslangicSaati)
            return "Bitiş saati başlangıç saatinden sonra olmalıdır.";

        var gunAdi = TurkceAdlar.Gun(m.Gun);
        var klinik = await _db.KlinikCalismaSaatleri.AsNoTracking().FirstOrDefaultAsync(k => k.Gun == m.Gun);
        if (klinik is null || klinik.KapaliMi)
            return $"Klinik {gunAdi} günü kapalı.";

        if (m.BaslangicSaati < klinik.AcilisSaati || m.BitisSaati > klinik.KapanisSaati)
            return $"Klinik {gunAdi} günü {klinik.AcilisSaati:HH:mm}-{klinik.KapanisSaati:HH:mm} arasında açık. Çalışma saati bu aralıkta olmalıdır.";

        // Aynı gündeki başka bir aralıkla çakışma var mı bakıyoruz
        var cakisiyor = await _db.VeterinerMusaitlikleri.AnyAsync(x =>
            x.VeterinerId == veterinerId && x.Gun == m.Gun &&
            x.BaslangicSaati < m.BitisSaati && m.BaslangicSaati < x.BitisSaati);
        if (cakisiyor)
            return $"{gunAdi} günü için girilen saatler mevcut bir çalışma aralığıyla çakışıyor.";

        return null;
    }

    // İzin tarihlerini sıra, geçmiş tarih ve çakışma açısından kontrol ediyoruz
    private async Task<string?> IzinHatasiAsync(int veterinerId, IzinFormModel m)
    {
        if (m.BitisTarihi < m.BaslangicTarihi)
            return "Bitiş tarihi başlangıç tarihinden önce olamaz.";

        if (m.BitisTarihi < DateOnly.FromDateTime(DateTime.Today))
            return "Geçmiş tarihli izin eklenemez.";

        // Başlangıç ve bitiş günleri dahil olduğu için <= kullandık
        var cakisiyor = await _db.VeterinerIzinleri.AnyAsync(i =>
            i.VeterinerId == veterinerId &&
            i.BaslangicTarihi <= m.BitisTarihi && m.BaslangicTarihi <= i.BitisTarihi);
        if (cakisiyor)
            return "Bu tarihlerle çakışan bir izin zaten var.";

        return null;
    }

    // Boş metni null yapıyor, doluysa kenar boşluklarını kırpıyor
    private static string? Temizle(string? metin) =>
        string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();
}