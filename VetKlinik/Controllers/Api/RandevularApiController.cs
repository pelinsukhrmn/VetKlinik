using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Dtos;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

[Route("api/randevular")]
public class RandevularApiController : ApiControllerBase
{
    private readonly IRandevuService _randevular;

    public RandevularApiController(IRandevuService randevular)
    {
        _randevular = randevular;
    }

    // GET api/randevular?durum=Bekliyor
    [HttpGet]
    [ProducesResponseType<List<RandevuDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<List<RandevuDto>>> Listele(RandevuDurumu? durum)
    {
        var sorgu = Detayli(_randevular.ErisilebilirRandevular(User.IslemYapanOlarak()));
        if (durum is RandevuDurumu d)
            sorgu = sorgu.Where(r => r.Durum == d);

        var liste = await sorgu.OrderByDescending(r => r.Baslangic).Take(200).ToListAsync();
        return liste.Select(DtoDonusumleri.RandevuDto).ToList();
    }

    // GET api/randevular/5
    [HttpGet("{id:int}")]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<RandevuDto>> Getir(int id)
    {
        var r = await Detayli(_randevular.ErisilebilirRandevular(User.IslemYapanOlarak()))
            .FirstOrDefaultAsync(x => x.Id == id);
        return r is null ? NotFound() : DtoDonusumleri.RandevuDto(r);
    }

    // POST api/randevular
    // Başarılıysa 201 Created + Location başlığı (GET api/randevular/{id}).
    // Kurallara uymuyorsa (çakışma, müsaitlik, izin...) 400 + ProblemDetails, detail alanında neden.
    [HttpPost]
    [ProducesResponseType<RandevuDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<RandevuDto>> Olustur(RandevuOlusturDto dto)
    {
        var yapan = User.IslemYapanOlarak();
        var istek = new RandevuIstegi(dto.EvcilHayvanId!.Value, dto.HizmetId!.Value, dto.VeterinerId!.Value,
            dto.Baslangic!.Value, dto.SahipNotu);

        // MVC formu ve MCP aracı da aynı metodu çağırır: iş kuralları tek yerde
        var sonuc = await _randevular.OlusturAsync(istek, yapan);
        if (!sonuc.Basarili)
            return IsKuraliHatasi("Randevu oluşturulamadı", sonuc.Hata!);

        var r = await Detayli(_randevular.ErisilebilirRandevular(yapan)).FirstAsync(x => x.Id == sonuc.Veri!.Id);
        return CreatedAtAction(nameof(Getir), new { id = r.Id }, DtoDonusumleri.RandevuDto(r));
    }

    private static IQueryable<Randevu> Detayli(IQueryable<Randevu> sorgu) => sorgu.AsNoTracking()
        .Include(r => r.Hizmet)
        .Include(r => r.EvcilHayvan)
        .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici);
}
