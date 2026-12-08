using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Models;

namespace VetKlinik.Areas.Admin.Controllers;

// Admin controller'ları area ve yetki ayarını bu ortak sınıftan alıyor
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public abstract class AdminControllerBase : Controller
{
    // Formdaki hatalardan ilkini bildirimde göstermek için alıyoruz
    protected string IlkHata() =>
        ModelState.Values
            .SelectMany(v => v.Errors)
            .Select(e => e.ErrorMessage)
            .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m))
        ?? "Girilen bilgiler geçersiz.";
}