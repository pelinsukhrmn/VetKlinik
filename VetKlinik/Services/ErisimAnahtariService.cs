using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

public interface IErisimAnahtariService
{
    // Yeni anahtar üretir. Düz anahtar sadece burada döner, bir daha hiçbir yerden okunamaz.
    Task<(KullaniciErisimAnahtari Kayit, string DuzAnahtar)> OlusturAsync(string kullaniciId, string ad);

    Task<bool> IptalEtAsync(int id, string kullaniciId);

    // Geçerli ve iptal edilmemiş bir anahtarsa sahibinin id'sini döndürür
    Task<string?> DogrulaAsync(string duzAnahtar);
}

public class ErisimAnahtariService : IErisimAnahtariService
{
    public const string Onek = "vk_";
    public const int KullaniciBasinaEnFazla = 5;

    private readonly ApplicationDbContext _db;

    public ErisimAnahtariService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<(KullaniciErisimAnahtari Kayit, string DuzAnahtar)> OlusturAsync(string kullaniciId, string ad)
    {
        // 32 bayt kriptografik rastgele değer: tahmin edilemez
        var duzAnahtar = Onek + Base64Url(RandomNumberGenerator.GetBytes(32));

        var kayit = new KullaniciErisimAnahtari
        {
            KullaniciId = kullaniciId,
            Ad = ad.Trim(),
            AnahtarHash = Ozet(duzAnahtar),
            OnEk = duzAnahtar[..8]
        };
        _db.ErisimAnahtarlari.Add(kayit);
        await _db.SaveChangesAsync();

        return (kayit, duzAnahtar);
    }

    public async Task<bool> IptalEtAsync(int id, string kullaniciId)
    {
        // Sadece kendi anahtarını iptal edebilir: başkasının id'si "bulunamadı" ile aynı sonucu verir
        var kayit = await _db.ErisimAnahtarlari.FirstOrDefaultAsync(a => a.Id == id && a.KullaniciId == kullaniciId);
        if (kayit is null || kayit.IptalMi)
            return false;

        kayit.IptalMi = true;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<string?> DogrulaAsync(string duzAnahtar)
    {
        if (!duzAnahtar.StartsWith(Onek) || duzAnahtar.Length > 100)
            return null;

        var ozet = Ozet(duzAnahtar);
        var kayit = await _db.ErisimAnahtarlari.FirstOrDefaultAsync(a => a.AnahtarHash == ozet && !a.IptalMi);
        if (kayit is null)
            return null;

        // Her istekte yazmamak için son kullanım tarihini en fazla dakikada bir güncelliyoruz
        var simdi = DateTime.Now;
        if (kayit.SonKullanimTarihi is null || simdi - kayit.SonKullanimTarihi > TimeSpan.FromMinutes(1))
        {
            kayit.SonKullanimTarihi = simdi;
            await _db.SaveChangesAsync();
        }

        return kayit.KullaniciId;
    }

    // Şifreden farklı olarak anahtar uzun ve rastgele olduğu için yavaş bir özet (PBKDF2 vb.) gerekmez;
    // SHA-256 ile özetleyip veritabanında doğrudan arayabiliyoruz.
    public static string Ozet(string duzAnahtar) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(duzAnahtar)));

    private static string Base64Url(byte[] baytlar) =>
        Convert.ToBase64String(baytlar).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
