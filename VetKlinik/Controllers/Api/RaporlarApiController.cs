using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Models.Enums;

namespace VetKlinik.Controllers.Api;

[Route("api/raporlar")]
[Authorize(AuthenticationSchemes = Semalar, Roles = Roller.Admin)]
public class RaporlarApiController : ApiControllerBase
{
    private readonly ApplicationDbContext _db;

    public RaporlarApiController(ApplicationDbContext db)
    {
        _db = db;
    }

    // GET api/raporlar/hizmet-ciro?baslangic=2026-12-01&bitis=2026-12-31
    // Hizmet türüne göre randevu sayısı ve ciro. Ciro = tamamlanan randevuların randevu anındaki ücretleri.
    [HttpGet("hizmet-ciro")]
    [ProducesResponseType<HizmetCiroRaporu>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<HizmetCiroRaporu>> HizmetCiro(DateOnly? baslangic, DateOnly? bitis)
    {
        if (baslangic is DateOnly b1 && bitis is DateOnly b2 && b2 < b1)
            return IsKuraliHatasi("Geçersiz tarih aralığı", "bitis, baslangic tarihinden önce olamaz.");

        var sorgu = _db.Randevular.AsNoTracking();
        if (baslangic is DateOnly bas)
        {
            var basZaman = bas.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= basZaman);
        }
        if (bitis is DateOnly bit)
        {
            var bitZaman = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);   // bitiş günü dahil
            sorgu = sorgu.Where(r => r.Baslangic < bitZaman);
        }

        // GroupBy veritabanında çalışır (SQL GROUP BY). Ucret double olarak saklandığı için
        // SQLite Sum yapabiliyor (ApplicationDbContext.ConfigureConventions).
        var satirlar = await sorgu
            .GroupBy(r => new { r.HizmetId, r.Hizmet!.Ad })
            .Select(g => new HizmetCiroDto(
                g.Key.HizmetId,
                g.Key.Ad,
                g.Count(),
                g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                g.Where(r => r.Durum == RandevuDurumu.Tamamlandi).Sum(r => r.Ucret)))
            .ToListAsync();

        var sirali = satirlar.OrderByDescending(s => s.Ciro).ThenBy(s => s.HizmetAdi).ToList();
        return new HizmetCiroRaporu(baslangic, bitis, sirali.Sum(s => s.Ciro), sirali);
    }
}
