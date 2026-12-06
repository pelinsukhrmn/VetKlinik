using System.Text;

namespace VetKlinik.Services;

// Onaylı randevu için .ics (iCalendar, RFC 5545) dosyası üretir.
// Saatler UTC'ye çevrilip sonuna "Z" yazılır. TZID=Europe/Istanbul kullansaydık standart,
// dosyanın içine saat dilimini tarif eden ayrı bir VTIMEZONE bloğu da istiyor;
// UTC her takvim programında (Google, Outlook, Apple) tek satırla doğru çalışıyor.
public static class TakvimDosyasi
{
    private static readonly TimeZoneInfo Istanbul = IstanbulSaatDilimi();

    public static string Olustur(int randevuId, DateTime baslangic, DateTime bitis,
        string baslik, string aciklama, DateTime olusturma)
    {
        var sb = new StringBuilder();
        Satir(sb, "BEGIN:VCALENDAR");
        Satir(sb, "VERSION:2.0");
        Satir(sb, "PRODID:-//VetKlinik//Randevu//TR");
        Satir(sb, "CALSCALE:GREGORIAN");
        Satir(sb, "METHOD:PUBLISH");
        Satir(sb, "BEGIN:VEVENT");
        // UID sabit: dosya tekrar indirilirse takvim programı aynı etkinliği günceller, kopya açmaz
        Satir(sb, $"UID:randevu-{randevuId}@vetklinik");
        Satir(sb, $"DTSTAMP:{Utc(olusturma)}");
        Satir(sb, $"DTSTART:{Utc(baslangic)}");
        Satir(sb, $"DTEND:{Utc(bitis)}");
        Satir(sb, $"SUMMARY:{Kacir(baslik)}");
        Satir(sb, $"DESCRIPTION:{Kacir(aciklama)}");
        Satir(sb, "LOCATION:VetKlinik");
        Satir(sb, "END:VEVENT");
        Satir(sb, "END:VCALENDAR");
        return sb.ToString();
    }

    // Veritabanındaki saatler İstanbul yerel saatidir
    public static string Utc(DateTime yerel) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(yerel, DateTimeKind.Unspecified), Istanbul)
            .ToString("yyyyMMdd'T'HHmmss'Z'");

    // Metin alanlarında \ ; , ve satır sonu özel anlam taşır, kaçırılmalı
    private static string Kacir(string metin) => metin
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    // Standart: satırlar CRLF ile biter ve 75 bayttan uzun satır bölünür
    // (devam satırı bir boşlukla başlar). Türkçe harfler UTF-8'de 2 bayt olduğu için bayt sayıyoruz.
    private static void Satir(StringBuilder sb, string satir)
    {
        var bayt = 0;
        foreach (var c in satir)
        {
            var uzunluk = Encoding.UTF8.GetByteCount(c.ToString());
            if (bayt + uzunluk > 74)
            {
                sb.Append("\r\n ");
                bayt = 1;
            }
            sb.Append(c);
            bayt += uzunluk;
        }
        sb.Append("\r\n");
    }

    private static TimeZoneInfo IstanbulSaatDilimi()
    {
        // .NET 6+ Windows'ta da IANA adını tanır; tanımazsa Windows adını deneriz
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); }
    }
}
