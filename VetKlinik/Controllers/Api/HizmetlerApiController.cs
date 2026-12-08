using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;

namespace VetKlinik.Controllers.Api;

// Hizmet listesi girişsiz de okunabiliyor
[Route("api/hizmetler")]
[AllowAnonymous]
public class HizmetlerApiController : ApiControllerBase
{
    private readonly ApplicationDbContext _db;

    public HizmetlerApiController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET api/hizmetler: sadece aktif hizmetler
    [HttpGet]
    [ProducesResponseType<List<HizmetDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<HizmetDto>>> Listele()
    {
        return await _db.Hizmetler.AsNoTracking()
            .Where(h => h.AktifMi)
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();
    }

    // GET api/hizmetler/5: pasif ya da olmayan hizmette 404
    [HttpGet("{id:int}")]
    [ProducesResponseType<HizmetDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HizmetDto>> Getir(int id)
    {
        var hizmet = await _db.Hizmetler.AsNoTracking()
            .Where(h => h.Id == id && h.AktifMi)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .FirstOrDefaultAsync();

        return hizmet is null ? NotFound() : hizmet;
    }
}
