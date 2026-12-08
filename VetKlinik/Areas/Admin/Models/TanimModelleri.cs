using System.ComponentModel.DataAnnotations;
using VetKlinik.Models.Enums;

namespace VetKlinik.Areas.Admin.Models;

// ---------------- Uzmanlık alanları ----------------

// Uzmanlık tablosunun bir satırı
public record UzmanlikSatiri(int Id, string Ad, int HekimSayisi);

public class UzmanlikFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Uzmanlık adı")]
    public string Ad { get; set; } = string.Empty;
}

// Liste ve yeni ekleme formu aynı sayfada
public class UzmanlikSayfaModel
{
    public List<UzmanlikSatiri> Liste { get; set; } = new();
    public UzmanlikFormModel Yeni { get; set; } = new();
}

// ---------------- Aşı şablonları ----------------

// Aşı şablonu listesinde gösterilen satır
public record AsiSablonuSatiri(
    int Id, string AsiAdi, HayvanTuru Tur, int? TekrarAraligiGun,
    string? Aciklama, bool AktifMi, int KayitSayisi);

// Aşı şablonu ekleme/düzenleme formu
public class AsiSablonuFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Aşı adı")]
    public string AsiAdi { get; set; } = string.Empty;

    [Display(Name = "Hayvan türü")]
    public HayvanTuru Tur { get; set; } = HayvanTuru.Kedi;

    [Range(1, 3650, ErrorMessage = "Tekrar aralığı 1 ile 3650 gün arasında olmalıdır.")]
    [Display(Name = "Tekrar aralığı (gün)")]
    public int? TekrarAraligiGun { get; set; }

    [StringLength(500, ErrorMessage = "Açıklama en fazla 500 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    [Display(Name = "Aktif")]
    public bool AktifMi { get; set; } = true;
}

// Şablon listesi ile yeni şablon formunu birlikte taşıyor
public class AsiSablonuSayfaModel
{
    public List<AsiSablonuSatiri> Liste { get; set; } = new();
    public AsiSablonuFormModel Yeni { get; set; } = new();
}

// ---------------- Klinik çalışma saatleri ----------------

// Haftanın bir günü için açılış ve kapanış saati
public class KlinikSaatSatiri
{
    public DayOfWeek Gun { get; set; }

    [Required(ErrorMessage = "Açılış saati zorunludur.")]
    [Display(Name = "Açılış")]
    public TimeOnly AcilisSaati { get; set; }

    [Required(ErrorMessage = "Kapanış saati zorunludur.")]
    [Display(Name = "Kapanış")]
    public TimeOnly KapanisSaati { get; set; }
    // İşaretliyse klinik o gün kapalı
    public bool KapaliMi { get; set; }
}

// Tüm günlerin saatleri tek formda düzenleniyor
public class KlinikSaatleriModel
{
    public List<KlinikSaatSatiri> Satirlar { get; set; } = new();
}