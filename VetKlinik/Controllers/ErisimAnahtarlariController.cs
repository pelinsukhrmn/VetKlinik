using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;
using VetKlinik.Services;

namespace VetKlinik.Controllers;

// Erişim anahtarları sayfasının modeli
public class ErisimAnahtariSayfaModel
{
    public List<KullaniciErisimAnahtari> Anahtarlar { get; set; } = new();

    // Yeni anahtar sadece oluşturulduğu anda bir kez gösteriliyor
    public string? YeniAnahtar { get; set; }

    [Required(ErrorMessage = "Anahtara bir ad verin.")]
    [StringLength(50, ErrorMessage = "Ad en fazla 50 karakter olabilir.")]
    [Display(Name = "Anahtar adı")]
    public string Ad { get; set; } = string.Empty;
}

// Kullanıcı sadece kendi anahtarlarını görüp yönetebiliyor
[Authorize]
public class ErisimAnahtarlariController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IErisimAnahtariService _anahtarlar;

    public ErisimAnahtarlariController(ApplicationDbContext db, IErisimAnahtariService anahtarlar)
    {
        _db = db;
        _anahtarlar = anahtarlar;
    }

    public async Task<IActionResult> Index()
    {
        return View(await ModelOlusturAsync());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Olustur(ErisimAnahtariSayfaModel model)
    {
        var kullaniciId = User.IslemYapanOlarak().KullaniciId;

        // Aktif anahtar sınırı dolduysa yenisine izin vermiyoruz
        var aktifSayisi = await _db.ErisimAnahtarlari.CountAsync(a => a.KullaniciId == kullaniciId && !a.IptalMi);
        if (aktifSayisi >= ErisimAnahtariService.KullaniciBasinaEnFazla)
            ModelState.AddModelError(nameof(model.Ad),
                $"En fazla {ErisimAnahtariService.KullaniciBasinaEnFazla} aktif anahtarınız olabilir. Önce birini iptal edin.");

        if (!ModelState.IsValid)
        {
            var hataliModel = await ModelOlusturAsync();
            hataliModel.Ad = model.Ad;
            return View(nameof(Index), hataliModel);
        }

        var (_, duzAnahtar) = await _anahtarlar.OlusturAsync(kullaniciId, model.Ad);

        // Anahtar bir kez görünsün diye yönlendirme yapmadan sayfayı döndürüyoruz
        var yeniModel = await ModelOlusturAsync();
        yeniModel.YeniAnahtar = duzAnahtar;
        return View(nameof(Index), yeniModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> IptalEt(int id)
    {
        // Başkasına ait ya da olmayan anahtarda 404 dönüyoruz
        var basarili = await _anahtarlar.IptalEtAsync(id, User.IslemYapanOlarak().KullaniciId);
        if (!basarili)
            return NotFound();

        TempData["Basari"] = "Anahtar iptal edildi. Bu anahtarı kullanan istemciler artık bağlanamaz.";
        return RedirectToAction(nameof(Index));
    }

    // Aktif anahtarlar önce, en yeniler üstte olacak şekilde listeleniyor
    private async Task<ErisimAnahtariSayfaModel> ModelOlusturAsync()
    {
        var kullaniciId = User.IslemYapanOlarak().KullaniciId;
        return new ErisimAnahtariSayfaModel
        {
            Anahtarlar = await _db.ErisimAnahtarlari.AsNoTracking()
                .Where(a => a.KullaniciId == kullaniciId)
                .OrderBy(a => a.IptalMi).ThenByDescending(a => a.OlusturulmaTarihi)
                .ToListAsync()
        };
    }
}
