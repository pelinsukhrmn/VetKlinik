using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

// Tüm API controller'larının ortak ayarları.
// [ApiController]: model doğrulaması başarısızsa action çalışmadan otomatik 400 + ValidationProblemDetails döner.
// İki şema kabul edilir: tarayıcıdan giriş yapmış kullanıcının çerezi veya "Authorization: Bearer" erişim anahtarı.
[ApiController]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = Semalar)]
public abstract class ApiControllerBase : ControllerBase
{
    // "Identity.Application" = IdentityConstants.ApplicationScheme (Identity'nin çerez şeması).
    // Attribute içinde sabit (const) ifade gerektiği için metin olarak yazıldı.
    public const string Semalar = "Identity.Application," + ErisimAnahtariHandler.Sema;

    // İş kuralı hatası: 400 + ProblemDetails (RFC 7807). Mesaj servisten gelen Türkçe açıklamadır.
    protected ObjectResult IsKuraliHatasi(string baslik, string mesaj) =>
        Problem(title: baslik, detail: mesaj, statusCode: StatusCodes.Status400BadRequest);
}
