using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace VetKlinik.Models;

// Zorunlu alan mesajlarını Türkçe ve alan adıyla verir. İki durumu kapsar:
//
// A) Doğrulama (IValidationMetadataProvider)
//    MVC, nullable olmayan değer tipli her özelliği (int, decimal, bool, enum, DateOnly, TimeOnly...)
//    zorunlu sayar. Üzerinde [Required] yoksa doğrulama sırasında kendisi mesajsız bir RequiredAttribute
//    üretir ve mesaj İngilizce çıkar: "The AcilisSaati field is required."
//    - Böyle bir özellikte [Required] yoksa Türkçe mesajlı bir tane ekleriz. MVC listede [Required]
//      görünce kendi örtük özniteliğini üretmez, bizimkini kullanır. Alan zaten zorunluydu,
//      davranış aynı kalır, yalnızca mesaj değişir.
//    - Mesajı boş bırakılmış [Required] özniteliklerine de aynı şablonu koyarız.
//    Sunucu ve istemci (data-val-required) mesajı aynı öznitelikten okur, ikisi de Türkçe olur.
//
// B) Model binding (IBindingMetadataProvider)
//    Değer tipli alan boş gönderilirse hata binding aşamasında oluşur ve [Required] hiç çalışmaz.
//    Genel ValueMustNotBeNullAccessor parametre olarak alan adını değil, girilen değeri alır
//    (boş gönderimde ""). Alan adını bilmediği için MVC'nin her özelliğe verdiği ayrı mesaj
//    sağlayıcı kopyasında bu mesajı [Display(Name)] ile kurarız.
//
// ErrorMessage'ı yazılmış öznitelikler olduğu gibi kalır. Ad: [Display(Name)], yoksa özellik adı.
// Metadata her özellik için bir kez oluşturulup önbelleğe alındığından maliyeti yoktur.
public class TurkceZorunluMesajSaglayici : IValidationMetadataProvider, IBindingMetadataProvider
{
    public const string Sablon = "{0} alanı zorunludur.";

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        var liste = context.ValidationMetadata.ValidatorMetadata;

        if (OrtukZorunlu(context.Key) && !liste.OfType<RequiredAttribute>().Any())
        {
            liste.Add(new RequiredAttribute { ErrorMessage = Sablon });
            return;
        }

        foreach (var oznitelik in liste.OfType<RequiredAttribute>())
        {
            if (string.IsNullOrEmpty(oznitelik.ErrorMessage)
                && string.IsNullOrEmpty(oznitelik.ErrorMessageResourceName))
            {
                oznitelik.ErrorMessage = Sablon;
            }
        }
    }

    public void CreateBindingMetadata(BindingMetadataProviderContext context)
    {
        if (!OrtukZorunlu(context.Key)
            || context.BindingMetadata.ModelBindingMessageProvider is not DefaultModelBindingMessageProvider mesajlar)
            return;

        var ad = context.Attributes.OfType<DisplayAttribute>().FirstOrDefault()?.GetName() ?? context.Key.Name;
        if (!string.IsNullOrEmpty(ad))
            mesajlar.SetValueMustNotBeNullAccessor(_ => $"{ad} alanı boş bırakılamaz.");
    }

    // Tip düzeyi değil, özellik veya parametre; nullable olmayan değer tipi
    private static bool OrtukZorunlu(ModelMetadataIdentity key) =>
        key.MetadataKind != ModelMetadataKind.Type
        && key.ModelType.IsValueType
        && Nullable.GetUnderlyingType(key.ModelType) is null;
}
