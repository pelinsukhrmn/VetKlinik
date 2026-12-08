using Microsoft.AspNetCore.Mvc;

namespace VetKlinik.Controllers;

// 404, 403 gibi durum kodlarında Türkçe hata sayfasını gösteriyoruz
public class HataController : Controller
{
    [Route("Hata/{kod:int}")]
    public IActionResult Durum(int kod)
    {
        Response.StatusCode = kod;
        return View(kod);
    }
}
