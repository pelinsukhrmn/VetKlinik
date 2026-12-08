using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace VetKlinik.Models.ViewModels;

// Formdaki şablon listesi, tekrar aralığıyla JS sonraki dozu öneriyor
public record AsiSablonSecenegi(int Id, string AsiAdi, int? TekrarAraligiGun);

// Aşı ekleme ve düzenleme formu
public class AsiKaydiFormModel
{
    public int Id { get; set; }

    // Boşsa "Listede yok" seçilmiştir, aşı adı controller'da zorunlu tutuluyor
    [Display(Name = "Aşı")]
    public int? AsiSablonuId { get; set; }

    [StringLength(100, ErrorMessage = "Aşı adı en fazla 100 karakter olabilir.")]
    [Display(Name = "Aşı adı")]
    public string? AsiAdi { get; set; }

    // Yapıldığı tarih bugünden ileri olamaz
    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    [GelecekTarihOlamaz]
    [Display(Name = "Yapıldığı tarih")]
    public DateOnly? YapilmaTarihi { get; set; }

    [Display(Name = "Sonraki doz tarihi")]
    public DateOnly? SonrakiDozTarihi { get; set; }

    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    [Display(Name = "Not")]
    public string? Notlar { get; set; }

    // Sadece sayfayı çizmek için; formdan gelmez
    [ValidateNever] public int EvcilHayvanId { get; set; }
    [ValidateNever] public string HayvanAdi { get; set; } = string.Empty;
    [ValidateNever] public List<AsiSablonSecenegi> Sablonlar { get; set; } = new();
}
