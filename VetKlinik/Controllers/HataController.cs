using Microsoft.AspNetCore.Mvc;

namespace VetKlinik.Controllers;

// 404, 403 gibi gövdesiz cevaplarda Türkçe sayfa gösterir.
// Program.cs: UseStatusCodePagesWithReExecute("/Hata/{0}"). Durum kodu korunur, yönlendirme olmaz.
public class HataController : Controller
{
    [Route("Hata/{kod:int}")]
    public IActionResult Durum(int kod)
    {
        Response.StatusCode = kod;
        return View(kod);
    }
}
