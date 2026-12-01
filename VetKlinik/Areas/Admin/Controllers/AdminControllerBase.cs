using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;

namespace VetKlinik.Areas.Admin.Controllers;

// Bütün admin controller'ları bu sınıftan türer.
// Area ve yetki işaretleri burada bir kez yazılır; yeni bir admin sayfasında yetkiyi unutmak mümkün olmaz.
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public abstract class AdminControllerBase : Controller
{
    // Formda birden fazla hata olabilir; bildirimde ilkini gösteriyoruz
    protected string IlkHata() =>
        ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? "Girilen bilgiler geçersiz.";
}