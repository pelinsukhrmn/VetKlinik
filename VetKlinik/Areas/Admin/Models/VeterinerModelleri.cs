using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetKlinik.Models.Entities;

namespace VetKlinik.Areas.Admin.Models;

// Formda onay kutusu olarak gösterilen seçenek (uzmanlık veya hizmet)
public record SecimOgesi(int Id, string Ad, bool AktifMi = true);

// Hekim listesi tablosundaki bir satır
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

// Düzenleme formu, ekleme formu bundan türeyip e-posta ve şifre ekliyor
public class VeterinerFormModel
{
    public int Id { get; set; }

    // Ad, soyad, unvan ve biyografi alanları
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

    // Formda işaretlenen uzmanlık ve hizmetlerin id'leri
    public List<int> SeciliUzmanlikIdleri { get; set; } = new();
    public List<int> SeciliHizmetIdleri { get; set; } = new();

    // Bunlar sadece sayfayı çizmek için, formdan gelmez
    [ValidateNever] public List<SecimOgesi> UzmanlikSecenekleri { get; set; } = new();
    [ValidateNever] public List<SecimOgesi> HizmetSecenekleri { get; set; } = new();
    [ValidateNever] public string? KayitliEmail { get; set; }
}

public class VeterinerOlusturModel : VeterinerFormModel
{
    // Hekimin giriş yapacağı hesap bilgileri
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

// Hekime haftalık çalışma saati ekleme formu
public class MusaitlikFormModel
{
    [Display(Name = "Gün")]
    public DayOfWeek Gun { get; set; } = DayOfWeek.Monday;

    [Display(Name = "Başlangıç")]
    public TimeOnly BaslangicSaati { get; set; } = new(9, 0);

    [Display(Name = "Bitiş")]
    public TimeOnly BitisSaati { get; set; } = new(17, 0);
}

// Hekim izni ekleme formu, tarihler bugünle başlıyor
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

// Hekim detay sayfası: bilgiler, çalışma saatleri ve izinler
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
    // Sayfadaki ekleme formlarının boş halleri
    public MusaitlikFormModel YeniMusaitlik { get; set; } = new();
    public IzinFormModel YeniIzin { get; set; } = new();
}