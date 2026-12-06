using System.Globalization;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

// Sıralama bu sıraya göre yapılır: önce gecikmişler, en sonda eski dozlar
public enum AsiDurumu
{
    Gecikmis,
    Yaklasiyor,
    Guncel,
    TekDoz,
    Yenilendi
}

public record AsiSatiri(
    int Id,
    string AsiAdi,
    DateOnly YapilmaTarihi,
    DateOnly? SonrakiDozTarihi,
    string? Notlar,
    AsiDurumu Durum,
    int? KalanGun);

// Aşı kayıtlarından "hangi aşı gecikti, hangisi yaklaşıyor" sonucunu çıkarır.
// Veritabanına ve HTTP'ye dokunmayan saf bir fonksiyondur: MVC sayfası, REST API ve MCP aracı
// aynı sonucu buradan alır, birim testiyle de kolayca denenir.
public static class AsiTakvimi
{
    public const int YaklasmaSiniriGun = 30;

    private static readonly CultureInfo Turkce = new("tr-TR");

    public static List<AsiSatiri> Hesapla(IEnumerable<AsiKaydi> kayitlar, DateOnly bugun)
    {
        var sonuc = new List<AsiSatiri>();

        // "Kuduz" ve "KUDUZ" aynı aşıdır. Türkçe küçük harf: "I" -> "ı", "İ" -> "i"
        foreach (var grup in kayitlar.GroupBy(a => a.AsiAdi.Trim().ToLower(Turkce)))
        {
            var sirali = grup
                .OrderByDescending(a => a.YapilmaTarihi)
                .ThenByDescending(a => a.Id)
                .ToList();

            // Bir aşının sadece en son dozu değerlendirilir; öncekiler yenilenmiş sayılır
            sonuc.Add(SatirOlustur(sirali[0], bugun));
            sonuc.AddRange(sirali.Skip(1).Select(a => Satir(a, AsiDurumu.Yenilendi, null)));
        }

        return sonuc
            .OrderBy(s => s.Durum)
            .ThenBy(s => s.KalanGun ?? int.MaxValue)
            .ThenByDescending(s => s.YapilmaTarihi)
            .ToList();
    }

    // Sayfada, API'de ve MCP cevabında aynı cümle kullanılsın diye
    public static string Aciklama(AsiSatiri s) => s.Durum switch
    {
        AsiDurumu.Gecikmis => $"{-s.KalanGun} gün gecikti",
        AsiDurumu.Yaklasiyor when s.KalanGun == 0 => "Bugün yapılmalı",
        AsiDurumu.Yaklasiyor => $"{s.KalanGun} gün kaldı",
        AsiDurumu.Guncel => "Güncel",
        AsiDurumu.TekDoz => "Tek doz",
        _ => "Yenilendi"
    };

    private static AsiSatiri SatirOlustur(AsiKaydi a, DateOnly bugun)
    {
        if (a.SonrakiDozTarihi is not DateOnly sonraki)
            return Satir(a, AsiDurumu.TekDoz, null);

        var kalan = sonraki.DayNumber - bugun.DayNumber;
        var durum = kalan < 0 ? AsiDurumu.Gecikmis
            : kalan <= YaklasmaSiniriGun ? AsiDurumu.Yaklasiyor
            : AsiDurumu.Guncel;

        return Satir(a, durum, kalan);
    }

    private static AsiSatiri Satir(AsiKaydi a, AsiDurumu durum, int? kalanGun) =>
        new(a.Id, a.AsiAdi, a.YapilmaTarihi, a.SonrakiDozTarihi, a.Notlar, durum, kalanGun);
}
