using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Services;

namespace VetKlinik.Models.ViewModels;

// Hayvan listesindeki kartlar için özet bilgi
public class EvcilHayvanKart
{
    public int Id { get; set; }
    public string Ad { get; set; } = string.Empty;
    public HayvanTuru Tur { get; set; }
    public string? Irk { get; set; }
    public DateOnly DogumTarihi { get; set; }
    public decimal Kilo { get; set; }
    public string? FotografYolu { get; set; }
    public string SahipAdi { get; set; } = string.Empty;
    public bool KendisininMi { get; set; }
}

// Hayvan ekleme ve düzenleme formu
public class EvcilHayvanFormModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    [Display(Name = "Adı")]
    public string Ad { get; set; } = string.Empty;

    [Display(Name = "Tür")]
    public HayvanTuru Tur { get; set; } = HayvanTuru.Kedi;

    [StringLength(50, ErrorMessage = "Irk en fazla 50 karakter olabilir.")]
    [Display(Name = "Irk")]
    public string? Irk { get; set; }

    // Doğum tarihi zorunlu ve gelecekte olamaz
    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [GelecekTarihOlamaz]
    [Display(Name = "Doğum tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(typeof(decimal), "0.1", "500", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Kilo 0,1 ile 500 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    // Fotoğraf yükleme ve mevcut fotoğrafı kaldırma seçenekleri
    [Display(Name = "Fotoğraf (isteğe bağlı)")]
    public IFormFile? Fotograf { get; set; }

    [Display(Name = "Mevcut fotoğrafı kaldır")]
    public bool FotografiKaldir { get; set; }

    // Düzenlemede eski fotoğrafı göstermek için
    [ValidateNever]
    public string? MevcutFotografYolu { get; set; }
}

// Hayvan profili sayfası: aşılar, kilo grafiği ve randevular
public class EvcilHayvanDetayModel
{
    public EvcilHayvan Hayvan { get; set; } = null!;
    public string SahipAdi { get; set; } = string.Empty;
    // Kullanıcının bu hayvanda neler yapabileceği
    public bool Duzenleyebilir { get; set; }
    public bool AsiGirebilir { get; set; }
    public bool RandevuAlabilir { get; set; }
    public List<AsiSatiri> Asilar { get; set; } = new();
    public List<KiloNoktasi> KiloNoktalari { get; set; } = new();
    public List<RandevuSatiri> Randevular { get; set; } = new();
}

// Kilo grafiğinin bir noktası, Muayene ise ölçümü hekim almış demek
public record KiloNoktasi(string Tarih, decimal Kilo, bool Muayene);