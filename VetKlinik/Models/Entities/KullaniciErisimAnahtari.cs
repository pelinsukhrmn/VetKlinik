using System.ComponentModel.DataAnnotations;

namespace VetKlinik.Models.Entities;

// MCP istemcileri (ör. MCP Inspector) ve REST API araçları tarayıcı çerezi taşımaz.
// Kullanıcı kendi sayfasından bir erişim anahtarı üretir; istemci bunu "Authorization: Bearer ..." başlığıyla gönderir.
// Anahtarın kendisi değil, SHA-256 özeti saklanır: veritabanı sızsa bile anahtarlar kullanılamaz.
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

    // Listede hangi anahtar olduğunu tanımak için ilk birkaç karakter (örn. "vk_3fA9")
    [Required, StringLength(12)]
    public string OnEk { get; set; } = string.Empty;

    public DateTime OlusturulmaTarihi { get; set; } = DateTime.Now;
    public DateTime? SonKullanimTarihi { get; set; }
    public bool IptalMi { get; set; }
}
