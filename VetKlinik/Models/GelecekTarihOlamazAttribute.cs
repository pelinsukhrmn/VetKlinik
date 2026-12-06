using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace VetKlinik.Models;

// Doğum tarihi, aşının yapıldığı tarih gibi alanlar bugünden sonra olamaz.
// Sunucu tarafı: IsValid. İstemci tarafı: IClientModelValidator, input'a data-val-* öznitelikleri yazar;
// wwwroot/js/dogrulama.js'deki jQuery Validate kuralı bu öznitelikleri okur.
[AttributeUsage(AttributeTargets.Property)]
public class GelecekTarihOlamazAttribute : ValidationAttribute, IClientModelValidator
{
    public GelecekTarihOlamazAttribute()
        : base("{0} gelecekte bir tarih olamaz.")
    {
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);
        var tarih = value switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            _ => (DateOnly?)null   // boş değer: zorunluluğu [Required] kontrol eder
        };

        return tarih is DateOnly t && t > bugun
            ? new ValidationResult(FormatErrorMessage(validationContext.DisplayName),
                new[] { validationContext.MemberName! })
            : ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        var alanAdi = context.ModelMetadata.GetDisplayName();
        AyarlaYoksa(context.Attributes, "data-val", "true");
        AyarlaYoksa(context.Attributes, "data-val-gelecektarih", FormatErrorMessage(alanAdi));
        // "Bugün" tarayıcının saatinden değil sunucudan gelir; iki taraf aynı günü esas alır
        AyarlaYoksa(context.Attributes, "data-val-gelecektarih-bugun", DateTime.Today.ToString("yyyy-MM-dd"));
    }

    private static void AyarlaYoksa(IDictionary<string, string> oznitelikler, string ad, string deger)
    {
        oznitelikler.TryAdd(ad, deger);
    }
}
