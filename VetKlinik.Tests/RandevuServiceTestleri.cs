using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Services;

namespace VetKlinik.Tests;

// Her test, bellekte sıfırdan kurulan ayrı bir SQLite veritabanıyla çalışır
public class RandevuServiceTestleri : IDisposable
{
    // Testlerde kullanılan sabit kullanıcı kimlikleri
    private const string SahipId = "sahip-1";
    private const string DigerSahipId = "sahip-2";
    private const string HekimKullaniciId = "hekim-1";
    private const string DigerHekimKullaniciId = "hekim-2";
    private const string AdminId = "admin-1";

    private readonly SqliteConnection _baglanti;
    private readonly ApplicationDbContext _db;
    private readonly RandevuService _servis;
    private readonly DateTime _pazartesi;   // en az bir hafta sonraki pazartesi, 00:00

    // Hazırlanan kayıtların id'leri
    private int _muayeneId, _kisirlastirmaId, _hekimId, _pamukId, _karabasId;

    // İşlemi yapan kişi: kullanıcı id, admin mi, hekim mi
    private static IslemYapan Sahip => new(SahipId, false, false);
    private static IslemYapan DigerSahip => new(DigerSahipId, false, false);
    private static IslemYapan Hekim => new(HekimKullaniciId, false, true);
    private static IslemYapan DigerHekim => new(DigerHekimKullaniciId, false, true);
    private static IslemYapan Admin => new(AdminId, true, false);

    public RandevuServiceTestleri()
    {
        // Bellekte SQLite bağlantısı açıp şemayı oluşturuyoruz
        _baglanti = new SqliteConnection("DataSource=:memory:");
        _baglanti.Open();

        var secenekler = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_baglanti)
            .Options;
        _db = new ApplicationDbContext(secenekler);
        _db.Database.EnsureCreated();

        // Testler geçmişe düşmesin diye en az bir hafta sonraki pazartesiyi buluyoruz
        var gun = DateTime.Today.AddDays(7);
        while (gun.DayOfWeek != DayOfWeek.Monday)
            gun = gun.AddDays(1);
        _pazartesi = gun;

        VeriHazirla();
        _servis = new RandevuService(_db);
    }

    private void VeriHazirla()
    {
        // Üye, hekim ve admin kullanıcılarını ekliyoruz
        _db.Users.AddRange(
            new ApplicationUser { Id = SahipId, UserName = "sahip@test", Ad = "Deniz", Soyad = "Kaya" },
            new ApplicationUser { Id = DigerSahipId, UserName = "diger@test", Ad = "Ali", Soyad = "Can" },
            new ApplicationUser { Id = HekimKullaniciId, UserName = "hekim@test", Ad = "Ayşe", Soyad = "Yılmaz" },
            new ApplicationUser { Id = DigerHekimKullaniciId, UserName = "hekim2@test", Ad = "Mehmet", Soyad = "Demir" },
            new ApplicationUser { Id = AdminId, UserName = "admin@test", Ad = "Sistem", Soyad = "Yöneticisi" });

        // Klinik sadece pazartesi ve salı 09:00-18:00 arası açık
        _db.KlinikCalismaSaatleri.AddRange(
            new KlinikCalismaSaati { Gun = DayOfWeek.Monday, AcilisSaati = new(9, 0), KapanisSaati = new(18, 0) },
            new KlinikCalismaSaati { Gun = DayOfWeek.Tuesday, AcilisSaati = new(9, 0), KapanisSaati = new(18, 0) });

        // Biri kısa biri uzun iki hizmet
        var muayene = new Hizmet { Ad = "Muayene", SureDakika = 30, Ucret = 750 };
        var kisirlastirma = new Hizmet { Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 4500 };

        // Hekim pazartesi öğle arası hariç çalışıyor, salı ise izinli
        var sali = DateOnly.FromDateTime(_pazartesi.AddDays(1));
        var hekim = new Veteriner
        {
            KullaniciId = HekimKullaniciId,
            Hizmetler = { muayene, kisirlastirma },
            Musaitlikler =
            {
                new VeterinerMusaitlik { Gun = DayOfWeek.Monday, BaslangicSaati = new(9, 0), BitisSaati = new(12, 0) },
                new VeterinerMusaitlik { Gun = DayOfWeek.Monday, BaslangicSaati = new(13, 0), BitisSaati = new(17, 0) },
                new VeterinerMusaitlik { Gun = DayOfWeek.Tuesday, BaslangicSaati = new(9, 0), BitisSaati = new(17, 0) }
            },
            Izinler = { new VeterinerIzin { BaslangicTarihi = sali, BitisTarihi = sali } }
        };

        // Biri bizim üyenin, diğeri başka üyenin hayvanı
        var pamuk = new EvcilHayvan
            { Ad = "Pamuk", Tur = HayvanTuru.Kedi, Kilo = 4.2m, SahipId = SahipId };
        var karabas = new EvcilHayvan
            { Ad = "Karabaş", Tur = HayvanTuru.Kopek, Kilo = 20m, SahipId = DigerSahipId };

        // Randevusu olmayan ikinci hekim: "başka hekim not giremez" testi için
        var digerHekim = new Veteriner { KullaniciId = DigerHekimKullaniciId };

        _db.AddRange(muayene, kisirlastirma, hekim, digerHekim, pamuk, karabas);
        _db.SaveChanges();

        // Kayıttan sonra oluşan id'leri alanlara aktarıyoruz
        _muayeneId = muayene.Id;
        _kisirlastirmaId = kisirlastirma.Id;
        _hekimId = hekim.Id;
        _pamukId = pamuk.Id;
        _karabasId = karabas.Id;
    }

    // Pazartesi günü verilen saatte randevu almayı dener
    private Task<IslemSonucu<Randevu>> RandevuAl(IslemYapan kim, int hayvanId, int hizmetId, int saat, int dakika = 0)
        => _servis.OlusturAsync(
            new RandevuIstegi(hayvanId, hizmetId, _hekimId, _pazartesi.AddHours(saat).AddMinutes(dakika), null),
            kim);

    // Uygun saatte alınan randevu bekliyor durumunda oluşmalı
    [Fact]
    public async Task UygunSaatte_RandevuBekliyorDurumundaOlusur()
    {
        var sonuc = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(RandevuDurumu.Bekliyor, sonuc.Veri!.Durum);
        Assert.Equal(750m, sonuc.Veri.Ucret);
        Assert.Single(sonuc.Veri.DurumGecmisi);
    }

    // Hizmet süresi öğle arasına taşarsa randevu reddedilmeli
    [Fact]
    public async Task HizmetSuresiOgleArasinaTasarsa_Reddedilir()
    {
        // 11:00 + 120 dk = 13:00, 12:00-13:00 öğle arasına taşıyor
        var sonuc = await RandevuAl(Sahip, _pamukId, _kisirlastirmaId, 11);

        Assert.False(sonuc.Basarili);
        Assert.Contains("çalışmıyor", sonuc.Hata);
    }

    // Aynı hekimde çakışan saate ikinci randevu verilmemeli
    [Fact]
    public async Task CakisanSaat_Reddedilir()
    {
        await RandevuAl(Sahip, _pamukId, _muayeneId, 10);                           // 10:00-10:30
        var sonuc = await RandevuAl(DigerSahip, _karabasId, _muayeneId, 10, 15);    // 10:15-10:45

        Assert.False(sonuc.Basarili);
        Assert.Contains("başka bir randevusu", sonuc.Hata);
    }

    // Biri bitince başlayan randevular çakışma sayılmamalı
    [Fact]
    public async Task BitisikRandevular_Cakismaz()
    {
        await RandevuAl(Sahip, _pamukId, _muayeneId, 10);                           // 10:00-10:30
        var sonuc = await RandevuAl(DigerSahip, _karabasId, _muayeneId, 10, 30);    // 10:30-11:00

        Assert.True(sonuc.Basarili, sonuc.Hata);
    }

    // Hekimin izinli olduğu güne randevu alınamamalı
    [Fact]
    public async Task IzinliGun_Reddedilir()
    {
        var sali = _pazartesi.AddDays(1).AddHours(10);
        var sonuc = await _servis.OlusturAsync(
            new RandevuIstegi(_pamukId, _muayeneId, _hekimId, sali, null), Sahip);

        Assert.False(sonuc.Basarili);
        Assert.Contains("izinli", sonuc.Hata);
    }

    // Başkasının hayvanına randevu alınamamalı, hata da bilgi vermemeli
    [Fact]
    public async Task BaskasininHayvaninaRandevu_AlinamazVeBilgiSizdirilmaz()
    {
        var sonuc = await RandevuAl(DigerSahip, _pamukId, _muayeneId, 10);

        Assert.False(sonuc.Basarili);
        Assert.Equal("Evcil hayvan bulunamadı.", sonuc.Hata);
    }

    // Reddedilen randevunun saati tekrar boşa çıkmalı
    [Fact]
    public async Task ReddedilenRandevu_SaatiBosaltir()
    {
        var ilk = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        var red = await _servis.DurumDegistirAsync(ilk.Veri!.Id, RandevuDurumu.Reddedildi, Hekim, "Acil ameliyat");
        var ikinci = await RandevuAl(DigerSahip, _karabasId, _muayeneId, 10);

        Assert.True(red.Basarili, red.Hata);
        Assert.True(ikinci.Basarili, ikinci.Hata);
    }

    // Hayvan sahibi kendi randevusunu onaylayamaz
    [Fact]
    public async Task HayvanSahibi_RandevuyuOnaylayamaz()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        var sonuc = await _servis.DurumDegistirAsync(randevu.Veri!.Id, RandevuDurumu.Onaylandi, Sahip);

        Assert.False(sonuc.Basarili);
        Assert.Contains("yetkiniz", sonuc.Hata);
    }

    // Boş saatlerde dolu ve öğle arasına taşan saatler olmamalı
    [Fact]
    public async Task BosSaatler_DoluSaatleriVeOgleArasinaTasanlariIcermez()
    {
        await RandevuAl(Sahip, _pamukId, _muayeneId, 10);   // 10:00-10:30 dolu

        var saatler = await _servis.BosSaatleriGetirAsync(_muayeneId, DateOnly.FromDateTime(_pazartesi));
        var baslangiclar = saatler.Select(s => s.Baslangic.TimeOfDay).ToList();

        Assert.Contains(new TimeSpan(9, 30, 0), baslangiclar);         // 10:00'da biter, sığar
        Assert.DoesNotContain(new TimeSpan(9, 45, 0), baslangiclar);   // 10:15'e uzanır, çakışır
        Assert.DoesNotContain(new TimeSpan(10, 0, 0), baslangiclar);   // dolu
        Assert.Contains(new TimeSpan(10, 30, 0), baslangiclar);        // bitişik, boş
        Assert.Contains(new TimeSpan(11, 30, 0), baslangiclar);        // 12:00'de biter, sığar
        Assert.DoesNotContain(new TimeSpan(11, 45, 0), baslangiclar);  // öğle arasına taşar
        Assert.DoesNotContain(new TimeSpan(12, 0, 0), baslangiclar);   // öğle arası
    }

    // ---------------- Erişim (IDOR) ----------------

    // Üye listede yalnızca kendi hayvanının randevusunu görmeli
    [Fact]
    public async Task ErisilebilirRandevular_UyeSadeceKendiHayvanininRandevusunuGorur()
    {
        var pamukRandevusu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        var karabasRandevusu = await RandevuAl(DigerSahip, _karabasId, _muayeneId, 11);

        var gorduklerim = await _servis.ErisilebilirRandevular(Sahip).Select(r => r.Id).ToListAsync();

        Assert.Contains(pamukRandevusu.Veri!.Id, gorduklerim);
        Assert.DoesNotContain(karabasRandevusu.Veri!.Id, gorduklerim);
    }

    // Başkasının randevusunu iptal etmeye çalışınca bulunamadı dönmeli
    [Fact]
    public async Task BaskasininRandevusunuIptal_BulunamadiDoner()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        var sonuc = await _servis.DurumDegistirAsync(randevu.Veri!.Id, RandevuDurumu.IptalEdildi, DigerSahip);

        Assert.False(sonuc.Basarili);
        Assert.Equal("Randevu bulunamadı.", sonuc.Hata);
    }

    // ---------------- Admin düzenlemesi (haricRandevuId) ----------------

    // Düzenlemede randevunun kendi eski saati dolu sayılmamalı
    [Fact]
    public async Task Duzenleme_RandevununKendiEskiSaatiniDoluSaymaz()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);   // 10:00-10:30

        // 10:15-10:45 eski haliyle çakışırdı ama kendisi hariç tutuluyor
        var sonuc = await _servis.GuncelleAsync(randevu.Veri!.Id, _hekimId, _pazartesi.AddHours(10).AddMinutes(15), Admin);

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(_pazartesi.AddHours(10).AddMinutes(45), sonuc.Veri!.Bitis);
        Assert.Equal(2, await _db.RandevuDurumGecmisleri.CountAsync(g => g.RandevuId == randevu.Veri.Id));
    }

    // Düzenlenen saat başka randevuyla çakışırsa reddedilmeli
    [Fact]
    public async Task Duzenleme_BaskaRandevuylaCakisirsa_Reddedilir()
    {
        var ilk = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);           // 10:00-10:30
        await RandevuAl(DigerSahip, _karabasId, _muayeneId, 11);             // 11:00-11:30

        var sonuc = await _servis.GuncelleAsync(ilk.Veri!.Id, _hekimId, _pazartesi.AddHours(11).AddMinutes(15), Admin);

        Assert.False(sonuc.Basarili);
        Assert.Contains("başka bir randevusu", sonuc.Hata);
    }

    // haricRandevuId verilince uygunluk kontrolü randevunun kendisini saymamalı
    [Fact]
    public async Task UygunlukKontrolu_HaricRandevuIdIleKendisiniDoluSaymaz()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        var saat = _pazartesi.AddHours(10);

        Assert.NotNull(await _servis.UygunlukKontrolAsync(_hekimId, _muayeneId, saat));
        Assert.Null(await _servis.UygunlukKontrolAsync(_hekimId, _muayeneId, saat, randevu.Veri!.Id));
    }

    // Randevuyu hekim değil sadece admin düzenleyebilir
    [Fact]
    public async Task Duzenleme_SadeceAdminYapabilir()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        var sonuc = await _servis.GuncelleAsync(randevu.Veri!.Id, _hekimId, _pazartesi.AddHours(14), Hekim);

        Assert.False(sonuc.Basarili);
    }

    // ---------------- Muayene notu ----------------

    // Servis geçmişe randevu açmadığı için onaylı randevuyu doğrudan ekliyoruz
    private async Task<int> GecmisOnayliRandevuEkleAsync()
    {
        var dun = DateTime.Today.AddDays(-1).AddHours(10);
        var randevu = new Randevu
        {
            EvcilHayvanId = _pamukId, VeterinerId = _hekimId, HizmetId = _muayeneId,
            Baslangic = dun, Bitis = dun.AddMinutes(30), SureDakika = 30, Ucret = 750,
            Durum = RandevuDurumu.Onaylandi
        };
        _db.Randevular.Add(randevu);
        await _db.SaveChangesAsync();
        // Takip edilen kayıtları temizliyoruz, servis veriyi baştan okusun
        _db.ChangeTracker.Clear();
        return randevu.Id;
    }

    // Muayene notu randevuyu tamamlamalı ve kilo ölçümünü kaydetmeli
    [Fact]
    public async Task MuayeneNotu_OnayliRandevuyuTamamlarVeKiloOlcumuEkler()
    {
        var id = await GecmisOnayliRandevuEkleAsync();

        var sonuc = await _servis.MuayeneNotuKaydetAsync(id, new MuayeneNotuIstegi("Genel durum iyi", null, 4.5m), Hekim);

        Assert.True(sonuc.Basarili, sonuc.Hata);
        Assert.Equal(RandevuDurumu.Tamamlandi, sonuc.Veri!.Durum);
        var olcum = await _db.KiloOlcumleri.SingleAsync(k => k.RandevuId == id);
        Assert.Equal(4.5m, olcum.Kilo);
        Assert.Equal(4.5m, (await _db.EvcilHayvanlar.FindAsync(_pamukId))!.Kilo);
    }

    // Başka hekim ve hayvan sahibi muayene notu girememeli
    [Fact]
    public async Task MuayeneNotu_BaskaHekimVeSahipGiremez()
    {
        var id = await GecmisOnayliRandevuEkleAsync();
        var istek = new MuayeneNotuIstegi("Bulgu", null, null);

        var digerHekim = await _servis.MuayeneNotuKaydetAsync(id, istek, DigerHekim);
        var sahip = await _servis.MuayeneNotuKaydetAsync(id, istek, Sahip);

        // Diğer hekim randevuyu hiç görmüyor, sahip görüyor ama yetkisi yok
        Assert.Equal("Randevu bulunamadı.", digerHekim.Hata);
        Assert.Contains("yetkiniz", sahip.Hata);
    }

    // Saati gelmemiş randevuya muayene notu girilememeli
    [Fact]
    public async Task MuayeneNotu_SaatiGelmemisRandevuyaGirilemez()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);
        await _servis.DurumDegistirAsync(randevu.Veri!.Id, RandevuDurumu.Onaylandi, Hekim);

        var sonuc = await _servis.MuayeneNotuKaydetAsync(randevu.Veri.Id, new MuayeneNotuIstegi("Bulgu", null, null), Hekim);

        Assert.False(sonuc.Basarili);
        Assert.Contains("Saati gelmemiş", sonuc.Hata);
    }

    // ---------------- Silme ----------------

    // Sadece reddedilmiş veya iptal edilmiş randevu silinebilmeli
    [Fact]
    public async Task Silme_SadeceReddedilmisVeyaIptalRandevudaOlur()
    {
        var randevu = await RandevuAl(Sahip, _pamukId, _muayeneId, 10);

        var bekleyenSilme = await _servis.SilAsync(randevu.Veri!.Id, Admin);
        await _servis.DurumDegistirAsync(randevu.Veri.Id, RandevuDurumu.IptalEdildi, Sahip);
        var iptalSilme = await _servis.SilAsync(randevu.Veri.Id, Admin);

        Assert.False(bekleyenSilme.Basarili);
        Assert.True(iptalSilme.Basarili, iptalSilme.Hata);
        Assert.False(await _db.Randevular.AnyAsync(r => r.Id == randevu.Veri.Id));
    }

    // Her testten sonra veritabanını ve bağlantıyı kapatıyoruz
    public void Dispose()
    {
        _db.Dispose();
        _baglanti.Dispose();
    }
}