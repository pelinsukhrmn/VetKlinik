using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Services;

namespace VetKlinik.Models.ViewModels;

// Listelerde (Randevularım, hekim paneli, admin listesi, hayvan detayı) bir randevu satırı
public class RandevuSatiri
{
    public int Id { get; set; }
    public DateTime Baslangic { get; set; }
    public DateTime Bitis { get; set; }
    public int HayvanId { get; set; }
    public string HayvanAdi { get; set; } = string.Empty;
    public string SahipAdi { get; set; } = string.Empty;
    public string HizmetAdi { get; set; } = string.Empty;
    public string HekimAdi { get; set; } = string.Empty;
    public decimal Ucret { get; set; }
    public RandevuDurumu Durum { get; set; }

    // Düğmeleri göstermek için, asıl yetki kontrolü POST'ta serviste yapılıyor
    public bool Onaylanabilir { get; set; }
    public bool NotGirilebilir { get; set; }
    public bool Silinebilir { get; set; }

    // Entity'nin Veteriner.Kullanici, EvcilHayvan.Sahip ve Hizmet'i yüklenmiş olmalı
    public static RandevuSatiri Olustur(Randevu r, IRandevuService servis, IslemYapan yapan) => new()
    {
        Id = r.Id,
        Baslangic = r.Baslangic,
        Bitis = r.Bitis,
        HayvanId = r.EvcilHayvanId,
        HayvanAdi = r.EvcilHayvan!.Ad,
        SahipAdi = $"{r.EvcilHayvan.Sahip!.Ad} {r.EvcilHayvan.Sahip.Soyad}",
        HizmetAdi = r.Hizmet!.Ad,
        HekimAdi = TurkceAdlar.HekimAdi(r.Veteriner!.Unvan, r.Veteriner.Kullanici!.Ad, r.Veteriner.Kullanici.Soyad),
        Ucret = r.Ucret,
        Durum = r.Durum,
        // Hangi işlemlere izin verildiğini servise soruyoruz
        Onaylanabilir = servis.IslemYapabilirMi(r, RandevuDurumu.Onaylandi, yapan),
        NotGirilebilir = servis.MuayeneNotuGirebilirMi(r, yapan),
        Silinebilir = servis.SilinebilirMi(r, yapan)
    };
}

// Ortak _RandevuTablosu partial'ının modeli, hangi sütunlar görünsün
public class RandevuTabloModel
{
    public List<RandevuSatiri> Satirlar { get; set; } = new();
    public bool HayvanSutunu { get; set; } = true;
    public bool SahipSutunu { get; set; }
    public bool HekimSutunu { get; set; } = true;
    public bool IslemSutunu { get; set; }
    public string BosMesaj { get; set; } = "Randevu yok.";
}

// Üyenin randevu alma formu
public class RandevuFormModel
{
    [Required(ErrorMessage = "Evcil hayvan seçin.")]
    [Display(Name = "Evcil hayvan")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Hekim seçin.")]
    [Display(Name = "Hekim")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Tarih seçin.")]
    [Display(Name = "Tarih")]
    public DateOnly? Tarih { get; set; }

    [Required(ErrorMessage = "Saat girin.")]
    [Display(Name = "Saat")]
    public TimeOnly? Saat { get; set; }

    // Sahibin hekime bırakabileceği not
    [StringLength(500, ErrorMessage = "Not en fazla 500 karakter olabilir.")]
    [Display(Name = "Hekime not (isteğe bağlı)")]
    public string? SahipNotu { get; set; }

    // Açılır listelerin seçenekleri, formdan gelmez
    [ValidateNever] public List<SelectListItem> Hayvanlar { get; set; } = new();
    [ValidateNever] public List<HizmetSecenegi> Hizmetler { get; set; } = new();
    [ValidateNever] public List<SelectListItem> Hekimler { get; set; } = new();
}

// Hizmet seçeneği, süre ve ücret ekranda gösteriliyor
public record HizmetSecenegi(int Id, string Ad, int SureDakika, decimal Ucret);

// Randevu detay sayfasının modeli
public class RandevuDetayModel
{
    public Randevu Randevu { get; set; } = null!;
    public string HekimAdi { get; set; } = string.Empty;
    public string SahipAdi { get; set; } = string.Empty;
    public List<DurumGecmisiSatiri> Gecmis { get; set; } = new();

    // Detay sayfasında hangi düğmelerin görüneceği
    public bool IptalEdebilir { get; set; }
    public bool Onaylayabilir { get; set; }
    public bool NotGirebilir { get; set; }
    public bool AdminMi { get; set; }
}

// Durum geçmişi tablosunun bir satırı
public record DurumGecmisiSatiri(
    DateTime Tarih,
    RandevuDurumu? EskiDurum,
    RandevuDurumu YeniDurum,
    string Kim,
    string? Aciklama);

// Hekimin muayene notu girdiği form
public class MuayeneNotuFormModel
{
    [Required(ErrorMessage = "Bulgular zorunludur.")]
    [StringLength(2000, ErrorMessage = "Bulgular en fazla 2000 karakter olabilir.")]
    [Display(Name = "Bulgular")]
    public string Bulgular { get; set; } = string.Empty;

    [StringLength(2000, ErrorMessage = "Tedavi en fazla 2000 karakter olabilir.")]
    [Display(Name = "Tedavi / öneriler")]
    public string? Tedavi { get; set; }

    // Muayenede ölçülen kilo isteğe bağlı
    [Range(typeof(decimal), "0.1", "500", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Kilo 0,1 ile 500 kg arasında olmalıdır.")]
    [Display(Name = "Ölçülen kilo (kg, isteğe bağlı)")]
    public decimal? Kilo { get; set; }

    // Sayfa bilgileri, doğrulanmaz
    [ValidateNever] public int RandevuId { get; set; }
    [ValidateNever] public string Ozet { get; set; } = string.Empty;
    [ValidateNever] public bool Tamamlanmis { get; set; }
}

// Hekim paneli: filtre, bekleyen sayıları ve randevu tablosu
public class HekimPaneliModel
{
    public string Filtre { get; set; } = "bugun";
    public int BekleyenSayisi { get; set; }
    public int NotBekleyenSayisi { get; set; }
    public RandevuTabloModel Tablo { get; set; } = new();
}
