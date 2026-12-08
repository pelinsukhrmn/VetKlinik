using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

// Giriş gerekir (taban sınıftaki [Authorize]). Erişim kuralı MVC sayfalarıyla aynı serviste.
[Route("api/hayvanlar")]
public class HayvanlarApiController : ApiControllerBase
{
    private readonly IEvcilHayvanService _hayvanlar;

    public HayvanlarApiController(IEvcilHayvanService hayvanlar)
    {
        _hayvanlar = hayvanlar;
    }

    // GET api/hayvanlar  (kullanıcının görebildiği hayvanlar)
    [HttpGet]
    [ProducesResponseType<List<HayvanDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<HayvanDto>>> Listele()
    {
        var hayvanlar = await _hayvanlar.ErisilebilirHayvanlar(User.IslemYapanOlarak()).AsNoTracking()
            .OrderBy(h => h.Ad)
            .ToListAsync();
        return hayvanlar.Select(DtoDonusumleri.HayvanDto).ToList();
    }

    // GET api/hayvanlar/1/asilar  (aşı geçmişi ve yaklaşan aşılar)
    [HttpGet("{id:int}/asilar")]
    [ProducesResponseType<AsiTakvimiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AsiTakvimiDto>> Asilar(int id)
    {
        // Başkasının hayvanı sorguda yok: 404 (403 değil; var olduğu da sızmasın)
        var hayvan = await _hayvanlar.ErisilebilirHayvanlar(User.IslemYapanOlarak()).AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();

        var satirlar = AsiTakvimi.Hesapla(hayvan.AsiKayitlari, DateOnly.FromDateTime(DateTime.Today));
        return DtoDonusumleri.AsiTakvimiDto(hayvan, satirlar);
    }
}
