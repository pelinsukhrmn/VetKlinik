using VetKlinik.Models.Entities;
using VetKlinik.Services;

namespace VetKlinik.Tests;

// Veritabanı gerektirmeyen saf fonksiyonların testleri
public class AsiTakvimiVeTakvimTestleri
{
    // Sonuç güne göre değişmesin diye sabit bir tarih kullanıyoruz
    private static readonly DateOnly Bugun = new(2026, 12, 6);

    // Kısa yoldan aşı kaydı oluşturan yardımcı
    private static AsiKaydi Asi(int id, string ad, DateOnly yapilma, DateOnly? sonraki) =>
        new() { Id = id, AsiAdi = ad, YapilmaTarihi = yapilma, SonrakiDozTarihi = sonraki };

    // Kalan gün sayısına göre aşı durumlarının doğru çıkmasını test ediyor
    [Fact]
    public void Durumlar_KalanGuneGoreBelirlenir()
    {
        var sonuc = AsiTakvimi.Hesapla(new[]
        {
            Asi(1, "Kuduz", Bugun.AddDays(-345), Bugun.AddDays(20)),      // 20 gün kaldı
            Asi(2, "Karma Aşı", Bugun.AddDays(-400), Bugun.AddDays(-35)), // 35 gün gecikti
            Asi(3, "Lösemi", Bugun.AddDays(-10), Bugun.AddDays(355)),     // güncel
            Asi(4, "İç parazit", Bugun.AddDays(-5), null)                 // tek doz
        }, Bugun);

        Assert.Equal(AsiDurumu.Gecikmis, sonuc[0].Durum);   // sıralama: önce gecikmiş
        Assert.Equal(-35, sonuc[0].KalanGun);
        Assert.Equal(AsiDurumu.Yaklasiyor, sonuc.Single(s => s.Id == 1).Durum);
        Assert.Equal(AsiDurumu.Guncel, sonuc.Single(s => s.Id == 3).Durum);
        Assert.Equal(AsiDurumu.TekDoz, sonuc.Single(s => s.Id == 4).Durum);
        Assert.Equal("35 gün gecikti", AsiTakvimi.Aciklama(sonuc[0]));
    }

    // Aynı aşının eski dozu yenilendi sayılmalı, harf farkı önemsiz
    [Fact]
    public void AyniAsininEskiDozu_YenilendiSayilir_BuyukKucukHarfFarkEtmez()
    {
        // KUDUZ ve kuduz aynı aşı sayılmalı, eski doz için uyarı çıkmamalı
        var sonuc = AsiTakvimi.Hesapla(new[]
        {
            Asi(1, "KUDUZ", Bugun.AddDays(-800), Bugun.AddDays(-435)),
            Asi(2, "kuduz", Bugun.AddDays(-30), Bugun.AddDays(335))
        }, Bugun);

        Assert.Equal(AsiDurumu.Guncel, sonuc.Single(s => s.Id == 2).Durum);
        Assert.Equal(AsiDurumu.Yenilendi, sonuc.Single(s => s.Id == 1).Durum);
        Assert.DoesNotContain(sonuc, s => s.Durum == AsiDurumu.Gecikmis);
    }

    // .ics dosyasında saatin UTC'ye doğru çevrilmesini kontrol ediyoruz
    [Fact]
    public void Takvim_IstanbulSaatiUtcyeCevrilir()
    {
        // Türkiye yıl boyu UTC+3, yani 10:00 yerel saat 07:00 UTC olmalı
        var ics = TakvimDosyasi.Olustur(5, new DateTime(2026, 12, 10, 10, 0, 0), new DateTime(2026, 12, 10, 10, 30, 0),
            "Genel Muayene - Pamuk", "Hekim: Ayşe Yılmaz", new DateTime(2026, 12, 6, 12, 0, 0));

        Assert.Contains("DTSTART:20261210T070000Z\r\n", ics);
        Assert.Contains("DTEND:20261210T073000Z\r\n", ics);
        Assert.Contains("UID:randevu-5@vetklinik", ics);
        Assert.StartsWith("BEGIN:VCALENDAR\r\n", ics);
    }
}
