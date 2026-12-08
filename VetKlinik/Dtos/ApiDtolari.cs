using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Dtos;

// API entity döndürmez, bu record'ları döndürür:
// - ilişkiler yüzünden sonsuz döngü (Randevu -> Hayvan -> Randevular...) oluşmaz,
// - SahipId, PasswordHash gibi alanlar yanlışlıkla dışarı çıkmaz,
// - veritabanı değişse bile API'nin sözleşmesi sabit kalır.

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret);

public record VeterinerDto(
    int Id,
    string AdSoyad,
    string? Unvan,
    string? Biyografi,
    List<string> Uzmanliklar,
    List<string> Hizmetler);

public record UygunHekimDto(int VeterinerId, string VeterinerAdi, List<string> BosSaatler);

public record UygunHekimlerCevabi(int HizmetId, string HizmetAdi, int SureDakika, DateOnly Tarih,
    List<UygunHekimDto> Hekimler);

public record HayvanDto(int Id, string Ad, string Tur, string? Irk, DateOnly DogumTarihi, decimal Kilo);

public record AsiDto(int Id, string AsiAdi, DateOnly YapilmaTarihi, DateOnly? SonrakiDozTarihi,
    string Durum, int? KalanGun, string Aciklama);

public record AsiTakvimiDto(int HayvanId, string HayvanAdi, List<AsiDto> Yaklasan, List<AsiDto> Gecmis);

public record HizmetCiroDto(int HizmetId, string HizmetAdi, int RandevuSayisi, int TamamlananSayisi, decimal Ciro);

public record HizmetCiroRaporu(DateOnly? Baslangic, DateOnly? Bitis, decimal ToplamCiro, List<HizmetCiroDto> Hizmetler);

public record RandevuDto(
    int Id,
    int EvcilHayvanId,
    string HayvanAdi,
    int HizmetId,
    string HizmetAdi,
    int VeterinerId,
    string VeterinerAdi,
    DateTime Baslangic,
    DateTime Bitis,
    int SureDakika,
    decimal Ucret,
    string Durum,
    string? SahipNotu,
    string? RedNedeni);

public class RandevuOlusturDto
{
    [Required(ErrorMessage = "EvcilHayvanId zorunludur.")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "HizmetId zorunludur.")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "VeterinerId zorunludur.")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Baslangic zorunludur (örn. 2026-12-10T10:00).")]
    public DateTime? Baslangic { get; set; }

    [StringLength(500, ErrorMessage = "SahipNotu en fazla 500 karakter olabilir.")]
    public string? SahipNotu { get; set; }
}
