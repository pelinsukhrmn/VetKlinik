namespace VetKlinik.Models.ViewModels;

// Ana sayfadaki hizmet, hekim ve çalışma saati bölümlerinin verileri
public record AnaSayfaHizmet(string Ad, string? Aciklama, int SureDakika, decimal Ucret);

public record AnaSayfaHekim(string AdSoyad, List<string> Uzmanliklar);

public record AnaSayfaSaat(DayOfWeek Gun, TimeOnly Acilis, TimeOnly Kapanis, bool KapaliMi);

public class AnaSayfaModel
{
    public List<AnaSayfaHizmet> Hizmetler { get; set; } = new();
    public List<AnaSayfaHekim> Hekimler { get; set; } = new();
    public List<AnaSayfaSaat> Saatler { get; set; } = new();
}
