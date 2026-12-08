using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Areas.Admin.Models;

// Liste ve silme sayfasında gösterilen özet
public record HizmetListeSatiri(
    int Id,
    string Ad,
    int SureDakika,
    decimal Ucret,
    bool AktifMi,
    int HekimSayisi,
    int RandevuSayisi);

// Ekleme/düzenleme formu, overposting olmasın diye entity yerine bunu bağlıyoruz
public class HizmetFormModel
{
    public int Id { get; set; }

    // Hizmet adı zorunlu, açıklama isteğe bağlı
    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Hizmet adı")]
    public string Ad { get; set; } = string.Empty;

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    // Süre ve ücret belli aralıklarda olmalı
    [Required(ErrorMessage = "Süre zorunludur.")]
    [Range(5, 480, ErrorMessage = "Süre 5 ile 480 dakika arasında olmalıdır.")]
    [Display(Name = "Süre (dakika)")]
    public int SureDakika { get; set; } = 30;

    [Required(ErrorMessage = "Ücret zorunludur.")]
    [Range(typeof(decimal), "0", "100000", ErrorMessage = "Ücret 0 ile 100.000 TL arasında olmalıdır.")]
    [Display(Name = "Ücret (TL)")]
    public decimal Ucret { get; set; }

    [Display(Name = "Aktif (yeni randevularda seçilebilir)")]
    public bool AktifMi { get; set; } = true;
}