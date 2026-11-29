using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Services;

public class RandevuService : IRandevuService
{
    // Boş saat listesinde adaylar 15 dakikada bir denenir
    private const int SlotAraligiDakika = 15;

    private readonly ApplicationDbContext _db;

    public RandevuService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IslemSonucu<Randevu>> OlusturAsync(RandevuIstegi istek, IslemYapan yapan)
    {
        // Hayvan yoksa da başkasınınsa da aynı mesaj: başka üyelerin hayvan id'lerini tahmin etmeye yaramasın
        var hayvan = await _db.EvcilHayvanlar.FirstOrDefaultAsync(h => h.Id == istek.EvcilHayvanId);
        if (hayvan is null || (!yapan.AdminMi && hayvan.SahipId != yapan.KullaniciId))
            return Hata("Evcil hayvan bulunamadı.");

        var hizmet = await _db.Hizmetler.FirstOrDefaultAsync(h => h.Id == istek.HizmetId && h.AktifMi);
        if (hizmet is null)
            return Hata("Hizmet bulunamadı veya şu an verilmiyor.");

        var hekimVeriyor = await _db.Veterinerler.AnyAsync(v =>
            v.Id == istek.VeterinerId && v.Hizmetler.Any(h => h.Id == hizmet.Id));
        if (!hekimVeriyor)
            return Hata("Seçilen hekim bu hizmeti vermiyor.");

        var baslangic = DakikayaYuvarla(istek.Baslangic);
        var bitis = baslangic.AddMinutes(hizmet.SureDakika);   // hizmet süresi burada hesaba giriyor

        var engel = await EngelBulAsync(istek.VeterinerId, baslangic, bitis);
        if (engel is not null)
            return Hata(engel);

        var hayvanMesgul = await _db.Randevular.AnyAsync(r =>
            r.EvcilHayvanId == hayvan.Id &&
            (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) &&
            r.Baslangic < bitis && baslangic < r.Bitis);
        if (hayvanMesgul)
            return Hata($"{hayvan.Ad} için bu saatlerde başka bir randevu var.");

        var randevu = new Randevu
        {
            EvcilHayvanId = hayvan.Id,
            VeterinerId = istek.VeterinerId,
            HizmetId = hizmet.Id,
            Baslangic = baslangic,
            Bitis = bitis,
            SureDakika = hizmet.SureDakika,   // randevu anındaki süre ve ücret saklanır
            Ucret = hizmet.Ucret,
            Durum = RandevuDurumu.Bekliyor,
            SahipNotu = string.IsNullOrWhiteSpace(istek.SahipNotu) ? null : istek.SahipNotu.Trim()
        };

        randevu.DurumGecmisi.Add(new RandevuDurumGecmisi
        {
            EskiDurum = null,
            YeniDurum = RandevuDurumu.Bekliyor,
            DegistirenKullaniciId = yapan.KullaniciId,
            Aciklama = "Randevu oluşturuldu."
        });

        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();

        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public async Task<string?> UygunlukKontrolAsync(int veterinerId, int hizmetId, DateTime baslangic)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.AktifMi);
        if (hizmet is null)
            return "Hizmet bulunamadı veya şu an verilmiyor.";

        var hekimVeriyor = await _db.Veterinerler.AnyAsync(v =>
            v.Id == veterinerId && v.Hizmetler.Any(h => h.Id == hizmetId));
        if (!hekimVeriyor)
            return "Seçilen hekim bu hizmeti vermiyor.";

        baslangic = DakikayaYuvarla(baslangic);
        return await EngelBulAsync(veterinerId, baslangic, baslangic.AddMinutes(hizmet.SureDakika));
    }

    public async Task<List<BosSaat>> BosSaatleriGetirAsync(int hizmetId, DateOnly tarih, int? veterinerId = null)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.AktifMi);
        if (hizmet is null)
            return new List<BosSaat>();

        var hekimler = await _db.Veterinerler.AsNoTracking()
            .Include(v => v.Kullanici)
            .Where(v => v.Hizmetler.Any(h => h.Id == hizmetId))
            .Where(v => veterinerId == null || v.Id == veterinerId)
            .ToListAsync();

        var simdi = DateTime.Now;
        var sonuc = new List<BosSaat>();

        foreach (var hekim in hekimler)
        {
            var gun = await GunVerisiGetirAsync(hekim.Id, tarih);
            var hekimAdi = $"{hekim.Unvan} {hekim.Kullanici!.Ad} {hekim.Kullanici.Soyad}".Trim();

            foreach (var blok in gun.Musaitlikler)
            {
                var blokBaslangic = tarih.ToDateTime(blok.BaslangicSaati);
                var blokBitis = tarih.ToDateTime(blok.BitisSaati);

                for (var aday = blokBaslangic;
                     aday.AddMinutes(hizmet.SureDakika) <= blokBitis;
                     aday = aday.AddMinutes(SlotAraligiDakika))
                {
                    var adayBitis = aday.AddMinutes(hizmet.SureDakika);

                    // Randevu oluştururken kullanılan kuralın aynısı: kurallar tek yerde
                    if (EngelNedeni(gun, aday, adayBitis, simdi) is null)
                        sonuc.Add(new BosSaat(hekim.Id, hekimAdi, aday, adayBitis));
                }
            }
        }

        return sonuc.OrderBy(s => s.Baslangic).ThenBy(s => s.VeterinerAdi).ToList();
    }

    public async Task<IslemSonucu<Randevu>> DurumDegistirAsync(int randevuId, RandevuDurumu yeniDurum,
        IslemYapan yapan, string? aciklama = null)
    {
        var randevu = await _db.Randevular
            .Include(r => r.Veteriner)
            .Include(r => r.EvcilHayvan)
            .FirstOrDefaultAsync(r => r.Id == randevuId);

        if (randevu is null || !GorebilirMi(randevu, yapan))
            return Hata("Randevu bulunamadı.");

        if (!GecisGecerliMi(randevu.Durum, yeniDurum))
            return Hata($"'{randevu.Durum}' durumundaki bir randevu '{yeniDurum}' durumuna alınamaz.");

        if (!YetkiliMi(randevu, yeniDurum, yapan))
            return Hata("Bu işlem için yetkiniz yok.");

        if (yeniDurum == RandevuDurumu.Reddedildi && string.IsNullOrWhiteSpace(aciklama))
            return Hata("Red nedeni yazılmalıdır.");

        if (yeniDurum == RandevuDurumu.Tamamlandi && randevu.Baslangic > DateTime.Now)
            return Hata("Saati gelmemiş bir randevu tamamlanamaz.");

        var eskiDurum = randevu.Durum;
        randevu.Durum = yeniDurum;

        if (yeniDurum == RandevuDurumu.Reddedildi)
            randevu.RedNedeni = aciklama!.Trim();

        randevu.DurumGecmisi.Add(new RandevuDurumGecmisi
        {
            EskiDurum = eskiDurum,
            YeniDurum = yeniDurum,
            DegistirenKullaniciId = yapan.KullaniciId,
            Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim()
        });

        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    // ---------------- Yardımcılar ----------------

    private record DoluAralik(DateTime Baslangic, DateTime Bitis);

    private record GunVerisi(
        KlinikCalismaSaati? Klinik,
        List<VeterinerMusaitlik> Musaitlikler,
        bool IzinliMi,
        List<DoluAralik> DoluAraliklar);

    private async Task<string?> EngelBulAsync(int veterinerId, DateTime baslangic, DateTime bitis)
    {
        var gun = await GunVerisiGetirAsync(veterinerId, DateOnly.FromDateTime(baslangic));
        return EngelNedeni(gun, baslangic, bitis, DateTime.Now);
    }

    // Bir hekimin bir gününe ait kararı verecek tüm veriyi tek seferde yükler
    private async Task<GunVerisi> GunVerisiGetirAsync(int veterinerId, DateOnly tarih)
    {
        var haftaninGunu = tarih.DayOfWeek;
        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var gunSonu = gunBasi.AddDays(1);

        var klinik = await _db.KlinikCalismaSaatleri.AsNoTracking()
            .FirstOrDefaultAsync(k => k.Gun == haftaninGunu);

        var musaitlikler = await _db.VeterinerMusaitlikleri.AsNoTracking()
            .Where(m => m.VeterinerId == veterinerId && m.Gun == haftaninGunu)
            .OrderBy(m => m.BaslangicSaati)
            .ToListAsync();

        var izinliMi = await _db.VeterinerIzinleri.AnyAsync(i =>
            i.VeterinerId == veterinerId && i.BaslangicTarihi <= tarih && tarih <= i.BitisTarihi);

        // Reddedilen ve iptal edilen randevular saati kapatmaz
        var doluAraliklar = await _db.Randevular.AsNoTracking()
            .Where(r => r.VeterinerId == veterinerId &&
                        (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) &&
                        r.Baslangic < gunSonu && r.Bitis > gunBasi)
            .Select(r => new DoluAralik(r.Baslangic, r.Bitis))
            .ToListAsync();

        return new GunVerisi(klinik, musaitlikler, izinliMi, doluAraliklar);
    }

    // Tüm çakışma kuralları burada. Uygunsa null, değilse kullanıcıya gösterilecek nedeni döndürür.
    private static string? EngelNedeni(GunVerisi gun, DateTime baslangic, DateTime bitis, DateTime simdi)
    {
        if (baslangic <= simdi)
            return "Geçmiş bir saate randevu alınamaz.";

        if (bitis.Date != baslangic.Date)
            return "Randevu aynı gün içinde bitmelidir.";

        var basSaat = TimeOnly.FromDateTime(baslangic);
        var bitSaat = TimeOnly.FromDateTime(bitis);

        if (gun.Klinik is null || gun.Klinik.KapaliMi)
            return "Klinik bu gün kapalıdır.";

        if (basSaat < gun.Klinik.AcilisSaati || bitSaat > gun.Klinik.KapanisSaati)
            return $"Klinik bu gün {gun.Klinik.AcilisSaati:HH:mm}-{gun.Klinik.KapanisSaati:HH:mm} arasında açıktır.";

        if (gun.IzinliMi)
            return "Hekim bu tarihte izinlidir.";

        if (gun.Musaitlikler.Count == 0)
            return "Hekim bu gün çalışmıyor.";

        // Randevunun tamamı tek bir çalışma aralığına sığmalı (hizmet süresi dahil)
        if (!gun.Musaitlikler.Any(m => m.BaslangicSaati <= basSaat && bitSaat <= m.BitisSaati))
        {
            var saatler = string.Join(", ", gun.Musaitlikler
                .Select(m => $"{m.BaslangicSaati:HH:mm}-{m.BitisSaati:HH:mm}"));
            return $"Hekim bu saat aralığında çalışmıyor. Bu günkü çalışma saatleri: {saatler}.";
        }

        // İki aralık çakışır <=> A.baslangic < B.bitis VE B.baslangic < A.bitis
        var cakisan = gun.DoluAraliklar.FirstOrDefault(d => d.Baslangic < bitis && baslangic < d.Bitis);
        if (cakisan is not null)
            return $"Hekimin {cakisan.Baslangic:HH:mm}-{cakisan.Bitis:HH:mm} arasında başka bir randevusu var.";

        return null;
    }

    private static bool GecisGecerliMi(RandevuDurumu eski, RandevuDurumu yeni) => (eski, yeni) switch
    {
        (RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi) => true,
        (RandevuDurumu.Bekliyor, RandevuDurumu.Reddedildi) => true,
        (RandevuDurumu.Bekliyor, RandevuDurumu.IptalEdildi) => true,
        (RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi) => true,
        (RandevuDurumu.Onaylandi, RandevuDurumu.IptalEdildi) => true,
        _ => false
    };

    private static bool GorebilirMi(Randevu r, IslemYapan yapan) =>
        yapan.AdminMi ||
        r.Veteriner!.KullaniciId == yapan.KullaniciId ||
        r.EvcilHayvan!.SahipId == yapan.KullaniciId;

    private static bool YetkiliMi(Randevu r, RandevuDurumu yeniDurum, IslemYapan yapan)
    {
        if (yapan.AdminMi)
            return true;

        var randevununHekimi = r.Veteriner!.KullaniciId == yapan.KullaniciId;
        var hayvaninSahibi = r.EvcilHayvan!.SahipId == yapan.KullaniciId;

        return yeniDurum switch
        {
            // Sahip sadece saati gelmemiş randevusunu iptal edebilir
            RandevuDurumu.IptalEdildi => randevununHekimi || (hayvaninSahibi && r.Baslangic > DateTime.Now),
            // Onay, red ve tamamlama sadece randevunun hekimine ait
            _ => randevununHekimi
        };
    }

    private static DateTime DakikayaYuvarla(DateTime t) =>
        new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);

    private static IslemSonucu<Randevu> Hata(string mesaj) => IslemSonucu<Randevu>.Basarisiz(mesaj);
}