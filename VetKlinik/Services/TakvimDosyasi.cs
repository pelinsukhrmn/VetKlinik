using System.Text;

namespace VetKlinik.Services;

// Onaylı randevu için takvime eklenebilen .ics dosyası, saatler UTC olarak yazılıyor
public static class TakvimDosyasi
{
    private static readonly TimeZoneInfo Istanbul = IstanbulSaatDilimi();

    public static string Olustur(int randevuId, DateTime baslangic, DateTime bitis,
        string baslik, string aciklama, DateTime olusturma)
    {
        // Takvim başlığı ve etkinlik satırları
        var sb = new StringBuilder();
        Satir(sb, "BEGIN:VCALENDAR");
        Satir(sb, "VERSION:2.0");
        Satir(sb, "PRODID:-//VetKlinik//Randevu//TR");
        Satir(sb, "CALSCALE:GREGORIAN");
        Satir(sb, "METHOD:PUBLISH");
        Satir(sb, "BEGIN:VEVENT");
        // UID sabit, dosya tekrar indirilince kopya yerine aynı etkinlik güncellensin
        Satir(sb, $"UID:randevu-{randevuId}@vetklinik");
        // Tarihler ve etkinlik bilgileri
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

    // Veritabanındaki İstanbul saatini UTC'ye çeviriyoruz
    public static string Utc(DateTime yerel) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(yerel, DateTimeKind.Unspecified), Istanbul)
            .ToString("yyyyMMdd'T'HHmmss'Z'");

    // Metindeki özel karakterleri ve satır sonlarını kaçırıyoruz
    private static string Kacir(string metin) => metin
        .Replace("\\", "\\\\")
        .Replace(";", "\\;")
        .Replace(",", "\\,")
        .Replace("\r\n", "\\n")
        .Replace("\n", "\\n");

    // Satırı CRLF ile bitiriyor, 75 baytı geçen satırı bölüyoruz
    private static void Satir(StringBuilder sb, string satir)
    {
        var bayt = 0;
        foreach (var c in satir)
        {
            // Türkçe harfler 2 bayt tuttuğu için karakter değil bayt sayıyoruz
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
        // Önce IANA adını, bulunamazsa Windows adını deniyoruz
        try { return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul"); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.FindSystemTimeZoneById("Turkey Standard Time"); }
    }
}
