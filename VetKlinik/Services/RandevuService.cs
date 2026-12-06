using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models;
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

    public IQueryable<Randevu> ErisilebilirRandevular(IslemYapan yapan)
    {
        var kullaniciId = yapan.KullaniciId;
        var sorgu = _db.Randevular.AsQueryable();

        if (yapan.AdminMi)
            return sorgu;

        // Veteriner kendi randevularını (ve varsa kendi hayvanlarınınkini) görür
        if (yapan.VeterinerMi)
            return sorgu.Where(r => r.Veteriner!.KullaniciId == kullaniciId ||
                                    r.EvcilHayvan!.SahipId == kullaniciId);

        return sorgu.Where(r => r.EvcilHayvan!.SahipId == kullaniciId);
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

        if (!await HekimHizmetiVeriyorMuAsync(istek.VeterinerId, hizmet.Id))
            return Hata("Seçilen hekim bu hizmeti vermiyor.");

        if (istek.SahipNotu?.Length > 500)
            return Hata("Not en fazla 500 karakter olabilir.");

        var baslangic = DakikayaYuvarla(istek.Baslangic);
        var bitis = baslangic.AddMinutes(hizmet.SureDakika);   // hizmet süresi burada hesaba giriyor

        var engel = await EngelBulAsync(istek.VeterinerId, baslangic, bitis);
        if (engel is not null)
            return Hata(engel);

        if (await HayvanMesgulMuAsync(hayvan.Id, baslangic, bitis))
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
            SahipNotu = Temizle(istek.SahipNotu)
        };

        GecmiseYaz(randevu, null, RandevuDurumu.Bekliyor, yapan, "Randevu oluşturuldu.");

        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();

        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public async Task<string?> UygunlukKontrolAsync(int veterinerId, int hizmetId, DateTime baslangic,
        int? haricRandevuId = null)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.AktifMi);
        if (hizmet is null)
            return "Hizmet bulunamadı veya şu an verilmiyor.";

        if (!await HekimHizmetiVeriyorMuAsync(veterinerId, hizmetId))
            return "Seçilen hekim bu hizmeti vermiyor.";

        baslangic = DakikayaYuvarla(baslangic);
        return await EngelBulAsync(veterinerId, baslangic, baslangic.AddMinutes(hizmet.SureDakika), haricRandevuId);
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
            var hekimAdi = TurkceAdlar.HekimAdi(hekim.Unvan, hekim.Kullanici!.Ad, hekim.Kullanici.Soyad);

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
        // Göremediği randevu için "bulunamadı": başka üyelerin randevu id'leri sızmaz
        var randevu = await ErisilebilirRandevular(yapan)
            .Include(r => r.Veteriner)
            .Include(r => r.EvcilHayvan)
            .FirstOrDefaultAsync(r => r.Id == randevuId);

        if (randevu is null)
            return Hata("Randevu bulunamadı.");

        if (!GecisGecerliMi(randevu.Durum, yeniDurum))
            return Hata($"'{TurkceAdlar.Durum(randevu.Durum)}' durumundaki bir randevu " +
                        $"'{TurkceAdlar.Durum(yeniDurum)}' durumuna alınamaz.");

        if (!YetkiliMi(randevu, yeniDurum, yapan))
            return Hata("Bu işlem için yetkiniz yok.");

        if (yeniDurum == RandevuDurumu.Reddedildi && string.IsNullOrWhiteSpace(aciklama))
            return Hata("Red nedeni yazılmalıdır.");

        if (aciklama?.Length > 500)
            return Hata("Açıklama en fazla 500 karakter olabilir.");

        if (yeniDurum == RandevuDurumu.Tamamlandi && randevu.Baslangic > DateTime.Now)
            return Hata("Saati gelmemiş bir randevu tamamlanamaz.");

        var eskiDurum = randevu.Durum;
        randevu.Durum = yeniDurum;

        if (yeniDurum == RandevuDurumu.Reddedildi)
            randevu.RedNedeni = aciklama!.Trim();

        GecmiseYaz(randevu, eskiDurum, yeniDurum, yapan, Temizle(aciklama));

        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public async Task<IslemSonucu<Randevu>> GuncelleAsync(int randevuId, int veterinerId, DateTime baslangic,
        IslemYapan yapan)
    {
        if (!yapan.AdminMi)
            return Hata("Randevuyu sadece yönetici düzenleyebilir.");

        var randevu = await _db.Randevular
            .Include(r => r.EvcilHayvan)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici)
            .FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null)
            return Hata("Randevu bulunamadı.");

        if (randevu.Durum is not (RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi))
            return Hata("Sadece onay bekleyen veya onaylanmış randevular düzenlenebilir.");

        // Hizmet sonradan pasif yapılmış olabilir; mevcut randevuyu taşımaya engel değil
        if (!await HekimHizmetiVeriyorMuAsync(veterinerId, randevu.HizmetId))
            return Hata("Seçilen hekim bu hizmeti vermiyor.");

        var yeniBaslangic = DakikayaYuvarla(baslangic);
        if (yeniBaslangic == randevu.Baslangic && veterinerId == randevu.VeterinerId)
            return Hata("Tarih, saat veya hekimde bir değişiklik yapılmadı.");

        // Süre, randevu anında kopyalanan süredir (hizmetin bugünkü süresi değil)
        var yeniBitis = yeniBaslangic.AddMinutes(randevu.SureDakika);

        // Randevunun kendisi hariç tutulur: 10:00'daki randevuyu 10:15'e almak kendisiyle çakışmaz
        var engel = await EngelBulAsync(veterinerId, yeniBaslangic, yeniBitis, randevu.Id);
        if (engel is not null)
            return Hata(engel);

        if (await HayvanMesgulMuAsync(randevu.EvcilHayvanId, yeniBaslangic, yeniBitis, randevu.Id))
            return Hata($"{randevu.EvcilHayvan!.Ad} için bu saatlerde başka bir randevu var.");

        var yeniHekim = await _db.Veterinerler.AsNoTracking().Include(v => v.Kullanici)
            .FirstAsync(v => v.Id == veterinerId);

        var eski = $"{randevu.Baslangic:dd.MM.yyyy HH:mm} ({HekimAdi(randevu.Veteriner!)})";
        var yeni = $"{yeniBaslangic:dd.MM.yyyy HH:mm} ({HekimAdi(yeniHekim)})";

        randevu.VeterinerId = veterinerId;
        randevu.Baslangic = yeniBaslangic;
        randevu.Bitis = yeniBitis;

        // Durum değişmiyor ama "kim, ne zaman, ne yaptı" geçmişte görünsün
        GecmiseYaz(randevu, randevu.Durum, randevu.Durum, yapan, $"Randevu taşındı: {eski} → {yeni}.");

        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public async Task<IslemSonucu<Randevu>> MuayeneNotuKaydetAsync(int randevuId, MuayeneNotuIstegi istek,
        IslemYapan yapan)
    {
        var randevu = await ErisilebilirRandevular(yapan)
            .Include(r => r.Veteriner)
            .Include(r => r.EvcilHayvan)
            .Include(r => r.MuayeneNotu)
            .FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null)
            return Hata("Randevu bulunamadı.");

        // Hayvan sahibi randevuyu görür ama not giremez
        if (!HekimVeyaAdminMi(randevu, yapan))
            return Hata("Bu işlem için yetkiniz yok.");

        if (randevu.Durum == RandevuDurumu.Onaylandi && randevu.Baslangic > DateTime.Now)
            return Hata("Saati gelmemiş bir randevuya muayene notu girilemez.");

        if (randevu.Durum is not (RandevuDurumu.Onaylandi or RandevuDurumu.Tamamlandi))
            return Hata("Muayene notu sadece onaylanmış veya tamamlanmış randevulara girilebilir.");

        if (string.IsNullOrWhiteSpace(istek.Bulgular))
            return Hata("Bulgular yazılmalıdır.");

        if (istek.Bulgular.Length > 2000 || istek.Tedavi?.Length > 2000)
            return Hata("Bulgular ve tedavi en fazla 2000 karakter olabilir.");

        if (istek.Kilo is decimal k && (k < 0.1m || k > 500m))
            return Hata("Kilo 0,1 ile 500 kg arasında olmalıdır.");

        // Onaylı randevuya ilk kez not giriliyorsa randevu tamamlanır (not ve durum tek kayıtta)
        if (randevu.Durum == RandevuDurumu.Onaylandi)
        {
            randevu.Durum = RandevuDurumu.Tamamlandi;
            GecmiseYaz(randevu, RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi, yapan,
                "Muayene tamamlandı, muayene notu girildi.");
        }

        randevu.MuayeneNotu ??= new MuayeneNotu();
        randevu.MuayeneNotu.Bulgular = istek.Bulgular.Trim();
        randevu.MuayeneNotu.Tedavi = Temizle(istek.Tedavi);

        if (istek.Kilo is decimal kilo)
            await KiloOlcumuYazAsync(randevu, kilo);

        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public async Task<IslemSonucu<Randevu>> SilAsync(int randevuId, IslemYapan yapan)
    {
        if (!yapan.AdminMi)
            return Hata("Bu işlem için yetkiniz yok.");

        var randevu = await _db.Randevular.FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu is null)
            return Hata("Randevu bulunamadı.");

        // Aktif ve tamamlanmış randevular silinmez: tamamlananlar hayvanın muayene geçmişidir
        if (!SilinebilirMi(randevu, yapan))
            return Hata("Sadece reddedilmiş veya iptal edilmiş randevular silinebilir.");

        // Durum geçmişi Cascade ile silinir; bağlı kilo ölçümü kalır, RandevuId'si boşaltılır (SetNull)
        _db.Randevular.Remove(randevu);
        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Tamam(randevu);
    }

    public bool IslemYapabilirMi(Randevu randevu, RandevuDurumu yeniDurum, IslemYapan yapan) =>
        GecisGecerliMi(randevu.Durum, yeniDurum) &&
        YetkiliMi(randevu, yeniDurum, yapan) &&
        (yeniDurum != RandevuDurumu.Tamamlandi || randevu.Baslangic <= DateTime.Now);

    public bool MuayeneNotuGirebilirMi(Randevu randevu, IslemYapan yapan) =>
        HekimVeyaAdminMi(randevu, yapan) &&
        (randevu.Durum == RandevuDurumu.Tamamlandi ||
         (randevu.Durum == RandevuDurumu.Onaylandi && randevu.Baslangic <= DateTime.Now));

    public bool SilinebilirMi(Randevu randevu, IslemYapan yapan) =>
        yapan.AdminMi && randevu.Durum is (RandevuDurumu.Reddedildi or RandevuDurumu.IptalEdildi);

    // ---------------- Yardımcılar ----------------

    private record DoluAralik(DateTime Baslangic, DateTime Bitis);

    private record GunVerisi(
        KlinikCalismaSaati? Klinik,
        List<VeterinerMusaitlik> Musaitlikler,
        bool IzinliMi,
        List<DoluAralik> DoluAraliklar);

    private async Task<string?> EngelBulAsync(int veterinerId, DateTime baslangic, DateTime bitis,
        int? haricRandevuId = null)
    {
        var gun = await GunVerisiGetirAsync(veterinerId, DateOnly.FromDateTime(baslangic), haricRandevuId);
        return EngelNedeni(gun, baslangic, bitis, DateTime.Now);
    }

    // Bir hekimin bir gününe ait kararı verecek tüm veriyi tek seferde yükler
    private async Task<GunVerisi> GunVerisiGetirAsync(int veterinerId, DateOnly tarih, int? haricRandevuId = null)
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

        // Reddedilen ve iptal edilen randevular saati kapatmaz.
        // Düzenlenen randevu (haricRandevuId) kendi eski saatini dolu saymasın diye listeye alınmaz.
        var doluAraliklar = await _db.Randevular.AsNoTracking()
            .Where(r => r.VeterinerId == veterinerId &&
                        (haricRandevuId == null || r.Id != haricRandevuId) &&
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

    private Task<bool> HekimHizmetiVeriyorMuAsync(int veterinerId, int hizmetId) =>
        _db.Veterinerler.AnyAsync(v => v.Id == veterinerId && v.Hizmetler.Any(h => h.Id == hizmetId));

    // Aynı hayvan aynı saatte iki yerde olamaz (farklı hekimlerde bile)
    private Task<bool> HayvanMesgulMuAsync(int hayvanId, DateTime baslangic, DateTime bitis,
        int? haricRandevuId = null) =>
        _db.Randevular.AnyAsync(r =>
            r.EvcilHayvanId == hayvanId &&
            (haricRandevuId == null || r.Id != haricRandevuId) &&
            (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi) &&
            r.Baslangic < bitis && baslangic < r.Bitis);

    private async Task KiloOlcumuYazAsync(Randevu randevu, decimal kilo)
    {
        var tarih = DateOnly.FromDateTime(randevu.Baslangic);

        // Not sonradan düzenlenirse aynı randevunun ölçümü güncellenir, ikinci ölçüm eklenmez
        var olcum = await _db.KiloOlcumleri.FirstOrDefaultAsync(k => k.RandevuId == randevu.Id);
        if (olcum is null)
            _db.KiloOlcumleri.Add(new KiloOlcumu
            {
                EvcilHayvanId = randevu.EvcilHayvanId,
                RandevuId = randevu.Id,
                OlcumTarihi = tarih,
                Kilo = kilo
            });
        else
            olcum.Kilo = kilo;

        // Eski bir randevunun notu düzenleniyorsa, hayvanın güncel kilosunu geriye çekmeyelim
        var dahaYeniOlcumVar = await _db.KiloOlcumleri.AnyAsync(k =>
            k.EvcilHayvanId == randevu.EvcilHayvanId && k.OlcumTarihi > tarih);
        if (!dahaYeniOlcumVar)
            randevu.EvcilHayvan!.Kilo = kilo;
    }

    private static void GecmiseYaz(Randevu randevu, RandevuDurumu? eski, RandevuDurumu yeni,
        IslemYapan yapan, string? aciklama) =>
        randevu.DurumGecmisi.Add(new RandevuDurumGecmisi
        {
            EskiDurum = eski,
            YeniDurum = yeni,
            DegistirenKullaniciId = yapan.KullaniciId,
            Aciklama = aciklama
        });

    private static bool GecisGecerliMi(RandevuDurumu eski, RandevuDurumu yeni) => (eski, yeni) switch
    {
        (RandevuDurumu.Bekliyor, RandevuDurumu.Onaylandi) => true,
        (RandevuDurumu.Bekliyor, RandevuDurumu.Reddedildi) => true,
        (RandevuDurumu.Bekliyor, RandevuDurumu.IptalEdildi) => true,
        (RandevuDurumu.Onaylandi, RandevuDurumu.Tamamlandi) => true,
        (RandevuDurumu.Onaylandi, RandevuDurumu.IptalEdildi) => true,
        _ => false
    };

    private static bool HekimVeyaAdminMi(Randevu r, IslemYapan yapan) =>
        yapan.AdminMi || r.Veteriner!.KullaniciId == yapan.KullaniciId;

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

    private static string HekimAdi(Veteriner v) =>
        TurkceAdlar.HekimAdi(v.Unvan, v.Kullanici!.Ad, v.Kullanici.Soyad);

    private static string? Temizle(string? metin) =>
        string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    private static DateTime DakikayaYuvarla(DateTime t) =>
        new(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0, t.Kind);

    private static IslemSonucu<Randevu> Hata(string mesaj) => IslemSonucu<Randevu>.Basarisiz(mesaj);
}
