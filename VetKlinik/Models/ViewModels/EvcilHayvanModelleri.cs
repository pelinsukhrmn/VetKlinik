using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Models.ViewModels;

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

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [Display(Name = "Doğum tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(typeof(decimal), "0.1", "500", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Kilo 0,1 ile 500 kg arasında olmalıdır.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    [Display(Name = "Fotoğraf (isteğe bağlı)")]
    public IFormFile? Fotograf { get; set; }

    [Display(Name = "Mevcut fotoğrafı kaldır")]
    public bool FotografiKaldir { get; set; }

    [ValidateNever]
    public string? MevcutFotografYolu { get; set; }
}

public class EvcilHayvanDetayModel
{
    public EvcilHayvan Hayvan { get; set; } = null!;
    public string SahipAdi { get; set; } = string.Empty;
    public bool Duzenleyebilir { get; set; }
}