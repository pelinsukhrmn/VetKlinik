using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;

namespace VetKlinik.Models;

// Doğum tarihi gibi alanlarda bugünden sonraki tarihi engelleyen doğrulama
[AttributeUsage(AttributeTargets.Property)]
public class GelecekTarihOlamazAttribute : ValidationAttribute, IClientModelValidator
{
    public GelecekTarihOlamazAttribute()
        : base("{0} gelecekte bir tarih olamaz.")
    {
    }

    // Sunucu tarafında tarihin bugünden ileri olup olmadığına bakıyoruz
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

    // İstemci tarafı için input'a data-val özniteliklerini ekliyoruz
    public void AddValidation(ClientModelValidationContext context)
    {
        var alanAdi = context.ModelMetadata.GetDisplayName();
        AyarlaYoksa(context.Attributes, "data-val", "true");
        AyarlaYoksa(context.Attributes, "data-val-gelecektarih", FormatErrorMessage(alanAdi));
        // Bugünün tarihini sunucudan veriyoruz ki iki taraf aynı günü kullansın
        AyarlaYoksa(context.Attributes, "data-val-gelecektarih-bugun", DateTime.Today.ToString("yyyy-MM-dd"));
    }

    // Öznitelik zaten varsa üzerine yazmıyoruz
    private static void AyarlaYoksa(IDictionary<string, string> oznitelikler, string ad, string deger)
    {
        oznitelikler.TryAdd(ad, deger);
    }
}
