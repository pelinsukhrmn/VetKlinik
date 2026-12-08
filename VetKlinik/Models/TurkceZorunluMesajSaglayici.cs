using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace VetKlinik.Models;

// Zorunlu alan mesajlarını alan adıyla birlikte Türkçe veren sağlayıcı
public class TurkceZorunluMesajSaglayici : IValidationMetadataProvider, IBindingMetadataProvider
{
    // Tüm zorunlu alan mesajlarında kullanılan şablon
    public const string Sablon = "{0} alanı zorunludur.";

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        var liste = context.ValidationMetadata.ValidatorMetadata;

        // [Required] yoksa MVC İngilizce mesaj üretir, biz Türkçesini ekliyoruz
        if (OrtukZorunlu(context.Key) && !liste.OfType<RequiredAttribute>().Any())
        {
            liste.Add(new RequiredAttribute { ErrorMessage = Sablon });
            return;
        }

        // Mesajı boş bırakılmış [Required] özniteliklerine de şablonu koyuyoruz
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
        // Değer tipli alan boş gelirse binding hatası da Türkçe ve alan adıyla çıksın
        if (!OrtukZorunlu(context.Key)
            || context.BindingMetadata.ModelBindingMessageProvider is not DefaultModelBindingMessageProvider mesajlar)
            return;

        // Alan adı Display'den, yoksa özellik adından alınıyor
        var ad = context.Attributes.OfType<DisplayAttribute>().FirstOrDefault()?.GetName() ?? context.Key.Name;
        if (!string.IsNullOrEmpty(ad))
            mesajlar.SetValueMustNotBeNullAccessor(_ => $"{ad} alanı boş bırakılamaz.");
    }

    // Nullable olmayan değer tipli özellik veya parametre mi diye bakıyoruz
    private static bool OrtukZorunlu(ModelMetadataIdentity key) =>
        key.MetadataKind != ModelMetadataKind.Type
        && key.ModelType.IsValueType
        && Nullable.GetUnderlyingType(key.ModelType) is null;
}
