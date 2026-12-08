using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Models.Enums;
using VetKlinik.Models.ViewModels;

namespace VetKlinik.Areas.Admin.Models;

// Liste filtreleri adres çubuğundaki sorgu parametrelerinden geliyor
public class RandevuFiltreModel
{
    [Display(Name = "Durum")]
    public RandevuDurumu? Durum { get; set; }

    [Display(Name = "Hekim")]
    public int? VeterinerId { get; set; }

    [Display(Name = "Başlangıç")]
    public DateOnly? Baslangic { get; set; }

    [Display(Name = "Bitiş")]
    public DateOnly? Bitis { get; set; }
}

// Admin randevu listesi sayfasının modeli
public class RandevuYonetimModel
{
    public RandevuFiltreModel Filtre { get; set; } = new();
    public List<SelectListItem> Hekimler { get; set; } = new();
    public RandevuTabloModel Tablo { get; set; } = new();
}

// Admin'in randevunun hekimini ve saatini değiştirdiği form
public class RandevuDuzenleModel
{
    public int Id { get; set; }

    // Hekim, tarih ve saat zorunlu
    [Required(ErrorMessage = "Hekim seçin.")]
    [Display(Name = "Hekim")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih seçin.")]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat girin.")]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    // Bunlar sadece ekranda gösteriliyor, doğrulanmıyor
    [ValidateNever] public string Ozet { get; set; } = string.Empty;
    [ValidateNever] public string MevcutZaman { get; set; } = string.Empty;
    [ValidateNever] public List<SelectListItem> Hekimler { get; set; } = new();
}
