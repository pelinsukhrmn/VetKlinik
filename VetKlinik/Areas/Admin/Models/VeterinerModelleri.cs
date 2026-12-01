using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetKlinik.Models.Entities;

namespace VetKlinik.Areas.Admin.Models;

// Formda onay kutusu olarak gösterilen seçenek (uzmanlık veya hizmet)
public record SecimOgesi(int Id, string Ad, bool AktifMi = true);

public class VeterinerListeSatiri
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = string.Empty;
    public string? Unvan { get; set; }
    public string Email { get; set; } = string.Empty;
    public List<string> Uzmanliklar { get; set; } = new();
    public int HizmetSayisi { get; set; }
    public int YaklasanRandevuSayisi { get; set; }
    public int ToplamRandevuSayisi { get; set; }
}

// Düzenleme formu. Ekleme formu bundan türer ve e-posta ile şifre ekler.
public class VeterinerFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    [Display(Name = "Ad")]
    public string Ad { get; set; } = string.Empty;

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla 50 karakter olabilir.")]
    [Display(Name = "Soyad")]
    public string Soyad { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "Unvan en fazla 30 karakter olabilir.")]
    [Display(Name = "Unvan")]
    public string? Unvan { get; set; }

    [StringLength(1000, ErrorMessage = "Biyografi en fazla 1000 karakter olabilir.")]
    [Display(Name = "Biyografi")]
    public string? Biyografi { get; set; }

    public List<int> SeciliUzmanlikIdleri { get; set; } = new();
    public List<int> SeciliHizmetIdleri { get; set; } = new();

    // Aşağıdakiler sadece sayfayı çizmek için; formdan gelmez, doğrulanmaz
    [ValidateNever] public List<SecimOgesi> UzmanlikSecenekleri { get; set; } = new();
    [ValidateNever] public List<SecimOgesi> HizmetSecenekleri { get; set; } = new();
    [ValidateNever] public string? KayitliEmail { get; set; }
}

public class VeterinerOlusturModel : VeterinerFormModel
{
    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [Display(Name = "E-posta (giriş adı)")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az 6 karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Geçici şifre")]
    public string Sifre { get; set; } = string.Empty;
}

public class MusaitlikFormModel
{
    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday;

    [Display(Name = "Başlangıç")]
    public TimeOnly BaslangicSaati { get; set; } = new(9, 0);

    [Display(Name = "Bitiş")]
    public TimeOnly BitisSaati { get; set; } = new(17, 0);
}

public class IzinFormModel
{
    [Display(Name = "Başlangıç")]
    public DateOnly BaslangicTarihi { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [Display(Name = "Bitiş")]
    public DateOnly BitisTarihi { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    [StringLength(200, ErrorMessage = "Açıklama en fazla 200 karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }
}

public class VeterinerDetayModel
{
    public int Id { get; set; }
    public string AdSoyad { get; set; } = string.Empty;
    public string? Unvan { get; set; }
    public string Email { get; set; } = string.Empty;
    public string? Biyografi { get; set; }
    public List<string> Uzmanliklar { get; set; } = new();
    public List<string> Hizmetler { get; set; } = new();
    public List<VeterinerMusaitlik> Musaitlikler { get; set; } = new();
    public List<VeterinerIzin> Izinler { get; set; } = new();
    public MusaitlikFormModel YeniMusaitlik { get; set; } = new();
    public IzinFormModel YeniIzin { get; set; } = new();
}