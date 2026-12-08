using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

public interface IErisimAnahtariService
{
    // Yeni anahtar üretir, düz anahtar sadece bu anda görülebilir
    Task<(KullaniciErisimAnahtari Kayit, string DuzAnahtar)> OlusturAsync(string kullaniciId, string ad);

    // Kullanıcının kendi anahtarını iptal eder
    Task<bool> IptalEtAsync(int id, string kullaniciId);

    // Anahtar geçerliyse sahibinin id'sini döndürür
    Task<string?> DogrulaAsync(string duzAnahtar);
}

public class ErisimAnahtariService : IErisimAnahtariService
{
    // Anahtar öneki ve kullanıcı başına sınır
    public const string Onek = "vk_";
    public const int KullaniciBasinaEnFazla = 5;

    private readonly ApplicationDbContext _db;

    public ErisimAnahtariService(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<(KullaniciErisimAnahtari Kayit, string DuzAnahtar)> OlusturAsync(string kullaniciId, string ad)
    {
        // 32 baytlık kriptografik rastgele değerden anahtar üretiyoruz
        var duzAnahtar = Onek + Base64Url(RandomNumberGenerator.GetBytes(32));

        // Veritabanına sadece hash ve ilk 8 karakter kaydediliyor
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
        // Sadece kendi anahtarını iptal edebilsin diye kullanıcı id'sine de bakıyoruz
        var kayit = await _db.ErisimAnahtarlari.FirstOrDefaultAsync(a => a.Id == id && a.KullaniciId == kullaniciId);
        if (kayit is null || kayit.IptalMi)
            return false;

        kayit.IptalMi = true;
        await _db.SaveChangesAsync();
        return true;
    }

    public async Task<string?> DogrulaAsync(string duzAnahtar)
    {
        // Önek tutmayan veya çok uzun anahtarları hemen reddediyoruz
        if (!duzAnahtar.StartsWith(Onek) || duzAnahtar.Length > 100)
            return null;

        var ozet = Ozet(duzAnahtar);
        var kayit = await _db.ErisimAnahtarlari.FirstOrDefaultAsync(a => a.AnahtarHash == ozet && !a.IptalMi);
        if (kayit is null)
            return null;

        // Son kullanım tarihini en fazla dakikada bir güncelliyoruz
        var simdi = DateTime.Now;
        if (kayit.SonKullanimTarihi is null || simdi - kayit.SonKullanimTarihi > TimeSpan.FromMinutes(1))
        {
            kayit.SonKullanimTarihi = simdi;
            await _db.SaveChangesAsync();
        }

        return kayit.KullaniciId;
    }

    // Anahtar uzun ve rastgele olduğu için SHA-256 hash yetiyor
    public static string Ozet(string duzAnahtar) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(duzAnahtar)));

    // URL'de sorun çıkarmayan Base64 biçimi
    private static string Base64Url(byte[] baytlar) =>
        Convert.ToBase64String(baytlar).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
