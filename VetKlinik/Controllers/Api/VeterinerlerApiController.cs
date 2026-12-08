using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Services;

namespace VetKlinik.Controllers.Api;

// Hekim listesi ve uygun saatler herkese açık bilgidir (klinik web sitesinde de görünür)
[Route("api/veterinerler")]
[AllowAnonymous]
public class VeterinerlerApiController : ApiControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IRandevuService _randevular;

    public VeterinerlerApiController(ApplicationDbContext db, IRandevuService randevular)
    {
        _db = db;
        _randevular = randevular;
    }

    // GET api/veterinerler
    // GET api/veterinerler?hizmetId=3
    // GET api/veterinerler?uzmanlik=cerrahi
    [HttpGet]
    [ProducesResponseType<List<VeterinerDto>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<List<VeterinerDto>>> Listele(int? hizmetId, string? uzmanlik)
    {
        // LINQ filtreleme: parametre verilmişse sorguya Where eklenir, hepsi tek SQL sorgusuna çevrilir
        var sorgu = _db.Veterinerler.AsNoTracking();

        if (hizmetId is int hId)
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hId && h.AktifMi));

        if (!string.IsNullOrWhiteSpace(uzmanlik))
        {
            // SQLite'ın LIKE'ı Türkçe harflerde büyük/küçük harf duyarlı olabilir; kullanıcı yazdığı gibi aranır
            var aranan = $"%{uzmanlik.Trim()}%";
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => EF.Functions.Like(u.Ad, aranan)));
        }

        var liste = await sorgu
            .OrderBy(v => v.Kullanici!.Ad).ThenBy(v => v.Kullanici!.Soyad)
            .Select(v => new
            {
                v.Id, v.Unvan, v.Biyografi, v.Kullanici!.Ad, v.Kullanici.Soyad,
                Uzmanliklar = v.Uzmanliklar.OrderBy(u => u.Ad).Select(u => u.Ad).ToList(),
                Hizmetler = v.Hizmetler.Where(h => h.AktifMi).OrderBy(h => h.Ad).Select(h => h.Ad).ToList()
            })
            .ToListAsync();

        return liste
            .Select(v => new VeterinerDto(v.Id, TurkceAdlar.HekimAdi(v.Unvan, v.Ad, v.Soyad), v.Unvan,
                v.Biyografi, v.Uzmanliklar, v.Hizmetler))
            .ToList();
    }

    // GET api/veterinerler/uygun?hizmetId=1&tarih=2026-12-10
    // Belirli bir tarihte, seçilen hizmet için boş saati olan hekimler. Hesap randevu formuyla aynı servisten.
    [HttpGet("uygun")]
    [ProducesResponseType<UygunHekimlerCevabi>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UygunHekimlerCevabi>> Uygun(int hizmetId, DateOnly? tarih)
    {
        if (tarih is not DateOnly gun)
            return IsKuraliHatasi("Eksik parametre", "tarih parametresi zorunludur (örn. 2026-12-10).");

        var hizmet = await _db.Hizmetler.AsNoTracking().FirstOrDefaultAsync(h => h.Id == hizmetId && h.AktifMi);
        if (hizmet is null)
            return NotFound();

        var saatler = await _randevular.BosSaatleriGetirAsync(hizmetId, gun);

        // Hekime göre gruplama (LINQ GroupBy)
        var hekimler = saatler
            .GroupBy(s => new { s.VeterinerId, s.VeterinerAdi })
            .Select(g => new UygunHekimDto(g.Key.VeterinerId, g.Key.VeterinerAdi,
                g.Select(s => s.Baslangic.ToString("HH:mm")).ToList()))
            .OrderBy(h => h.VeterinerAdi)
            .ToList();

        return new UygunHekimlerCevabi(hizmet.Id, hizmet.Ad, hizmet.SureDakika, gun, hekimler);
    }
}
