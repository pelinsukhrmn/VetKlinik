using System.Globalization;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

// Listede önce gecikmişler, en sonda eski dozlar görünecek şekilde sıralı
public enum AsiDurumu
{
    Gecikmis,
    Yaklasiyor,
    Guncel,
    TekDoz,
    Yenilendi
}

// Aşı listesinde gösterilen bir satır
public record AsiSatiri(
    int Id,
    string AsiAdi,
    DateOnly YapilmaTarihi,
    DateOnly? SonrakiDozTarihi,
    string? Notlar,
    AsiDurumu Durum,
    int? KalanGun);

// Aşı kayıtlarından gecikmiş ve yaklaşan aşıları hesaplayan yardımcı sınıf
public static class AsiTakvimi
{
    // 30 gün içinde olan aşıları yaklaşıyor sayıyoruz
    public const int YaklasmaSiniriGun = 30;

    private static readonly CultureInfo Turkce = new("tr-TR");

    public static List<AsiSatiri> Hesapla(IEnumerable<AsiKaydi> kayitlar, DateOnly bugun)
    {
        var sonuc = new List<AsiSatiri>();

        // Aşı adını Türkçe küçük harfe çevirip aynı aşıları grupluyoruz
        foreach (var grup in kayitlar.GroupBy(a => a.AsiAdi.Trim().ToLower(Turkce)))
        {
            var sirali = grup
                .OrderByDescending(a => a.YapilmaTarihi)
                .ThenByDescending(a => a.Id)
                .ToList();

            // Sadece en son doz değerlendiriliyor, öncekiler yenilendi sayılıyor
            sonuc.Add(SatirOlustur(sirali[0], bugun));
            sonuc.AddRange(sirali.Skip(1).Select(a => Satir(a, AsiDurumu.Yenilendi, null)));
        }

        // Durum, kalan gün ve tarihe göre sıralıyoruz
        return sonuc
            .OrderBy(s => s.Durum)
            .ThenBy(s => s.KalanGun ?? int.MaxValue)
            .ThenByDescending(s => s.YapilmaTarihi)
            .ToList();
    }

    // Sayfa, API ve MCP'de aynı açıklama metni çıksın diye burada
    public static string Aciklama(AsiSatiri s) => s.Durum switch
    {
        AsiDurumu.Gecikmis => $"{-s.KalanGun} gün gecikti",
        AsiDurumu.Yaklasiyor when s.KalanGun == 0 => "Bugün yapılmalı",
        AsiDurumu.Yaklasiyor => $"{s.KalanGun} gün kaldı",
        AsiDurumu.Guncel => "Güncel",
        AsiDurumu.TekDoz => "Tek doz",
        _ => "Yenilendi"
    };

    // Sonraki doz tarihine kalan güne göre durumu belirliyoruz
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

    // Kayıttan satır nesnesi oluşturuyor
    private static AsiSatiri Satir(AsiKaydi a, AsiDurumu durum, int? kalanGun) =>
        new(a.Id, a.AsiAdi, a.YapilmaTarihi, a.SonrakiDozTarihi, a.Notlar, durum, kalanGun);
}
