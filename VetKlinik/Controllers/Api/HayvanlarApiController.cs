using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

// Hayvan API'si, giriş yapmış kullanıcıya sadece görebildiği hayvanları veriyor
[Route("api/hayvanlar")]
public class HayvanlarApiController : ApiControllerBase
{
    private readonly IEvcilHayvanService _hayvanlar;

    public HayvanlarApiController(IEvcilHayvanService hayvanlar)
    {
        _hayvanlar = hayvanlar;
    }

    // GET api/hayvanlar: kullanıcının erişebildiği hayvan listesi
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

    // GET api/hayvanlar/1/asilar: aşı geçmişi ve yaklaşan aşılar
    [HttpGet("{id:int}/asilar")]
    [ProducesResponseType<AsiTakvimiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AsiTakvimiDto>> Asilar(int id)
    {
        // Başka üyenin hayvanıysa 404 dönüyoruz
        var hayvan = await _hayvanlar.ErisilebilirHayvanlar(User.IslemYapanOlarak()).AsNoTracking()
            .Include(h => h.AsiKayitlari)
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
            return NotFound();

        // Aşı takvimini bugünün tarihine göre hesaplıyoruz
        var satirlar = AsiTakvimi.Hesapla(hayvan.AsiKayitlari, DateOnly.FromDateTime(DateTime.Today));
        return DtoDonusumleri.AsiTakvimiDto(hayvan, satirlar);
    }
}
