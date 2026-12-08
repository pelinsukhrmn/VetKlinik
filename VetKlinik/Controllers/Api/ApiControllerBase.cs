using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

// API controller'larının ortak tabanı, giriş çerezi ya da erişim anahtarıyla çalışıyor
[ApiController]
[Produces("application/json")]
[Authorize(AuthenticationSchemes = Semalar)]
public abstract class ApiControllerBase : ControllerBase
{
    // Identity çerez şeması ile erişim anahtarı şeması birlikte kabul ediliyor
    public const string Semalar = "Identity.Application," + ErisimAnahtariHandler.Sema;

    // Kural hatalarını 400 ve ProblemDetails olarak döndürüyoruz
    protected ObjectResult IsKuraliHatasi(string baslik, string mesaj) =>
        Problem(title: baslik, detail: mesaj, statusCode: StatusCodes.Status400BadRequest);
}
