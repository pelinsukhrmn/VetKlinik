using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

// API/MCP istemcileri için erişim anahtarı, veritabanında sadece özeti tutuluyor
public class KullaniciErisimAnahtari
{
    public int Id { get; set; }

    [Required]
    public string KullaniciId { get; set; } = string.Empty;
    public ApplicationUser? Kullanici { get; set; }

    // Kullanıcının verdiği ad, örn. "MCP Inspector"
    [Required, StringLength(50)]
    public string Ad { get; set; } = string.Empty;

    // SHA-256 özeti (64 karakter hex)
    [Required, StringLength(64)]
    public string AnahtarHash { get; set; } = string.Empty;

    // Listede anahtarı tanımak için ilk birkaç karakteri
    [Required, StringLength(12)]
    public string OnEk { get; set; } = string.Empty;

    // Oluşturma, son kullanım ve iptal bilgisi
    public DateTime OlusturulmaTarihi { get; set; } = DateTime.Now;
    public DateTime? SonKullanimTarihi { get; set; }
    public bool IptalMi { get; set; }
}
