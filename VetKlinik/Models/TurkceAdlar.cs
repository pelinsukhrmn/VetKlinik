using VetKlinik.Models.Enums;

namespace VetKlinik.Models;

public static class TurkceAdlar
{
    // .NET'te hafta Pazar ile başlar; Türkiye'de Pazartesi ile başlatıyoruz
    public static readonly DayOfWeek[] HaftaSirasi =
    {
        DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday,
        DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday
    };

    public static string Gun(DayOfWeek gun) => gun switch
    {
        DayOfWeek.Monday => "Pazartesi",
        DayOfWeek.Tuesday => "Salı",
        DayOfWeek.Wednesday => "Çarşamba",
        DayOfWeek.Thursday => "Perşembe",
        DayOfWeek.Friday => "Cuma",
        DayOfWeek.Saturday => "Cumartesi",
        _ => "Pazar"
    };

    // Sıralama için: Pazartesi = 0 ... Pazar = 6
    public static int Sira(DayOfWeek gun) => ((int)gun + 6) % 7;

    public static string Tur(HayvanTuru tur) => tur switch
    {
        HayvanTuru.Kedi => "Kedi",
        HayvanTuru.Kopek => "Köpek",
        HayvanTuru.Kus => "Kuş",
        HayvanTuru.Tavsan => "Tavşan",
        HayvanTuru.Kemirgen => "Kemirgen",
        HayvanTuru.Surungen => "Sürüngen",
        _ => "Diğer"
    };
    public static string Durum(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "Onay bekliyor",
        RandevuDurumu.Onaylandi => "Onaylandı",
        RandevuDurumu.Reddedildi => "Reddedildi",
        RandevuDurumu.Tamamlandi => "Tamamlandı",
        _ => "İptal edildi"
    };

    // Bootstrap rozet rengi (text-bg-...)
    public static string DurumRengi(RandevuDurumu durum) => durum switch
    {
        RandevuDurumu.Bekliyor => "warning",
        RandevuDurumu.Onaylandi => "primary",
        RandevuDurumu.Reddedildi => "danger",
        RandevuDurumu.Tamamlandi => "success",
        _ => "secondary"
    };

    // "Dr. Vet. Hek. Mehmet Demir". LINQ sorgusunun en son Select'inde de kullanılabilir
    // (EF Core son projeksiyondaki C# metotlarını veritabanından veri geldikten sonra çalıştırır).
    public static string HekimAdi(string? unvan, string ad, string soyad) =>
        $"{unvan} {ad} {soyad}".Trim();

    // "3 yaş 2 aylık", "5 aylık" gibi
    public static string Yas(DateOnly dogumTarihi)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var ay = (bugun.Year - dogumTarihi.Year) * 12 + bugun.Month - dogumTarihi.Month
                 - (bugun.Day < dogumTarihi.Day ? 1 : 0);

        if (ay < 1) return "1 aylıktan küçük";
        if (ay < 12) return $"{ay} aylık";
        return ay % 12 == 0 ? $"{ay / 12} yaşında" : $"{ay / 12} yaş {ay % 12} aylık";
    }
}