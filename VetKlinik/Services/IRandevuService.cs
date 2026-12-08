using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Services;

public interface IRandevuService
{
    // Admin hepsini, hekim kendi randevularını, üye kendi hayvanlarınınkini görür
    IQueryable<Randevu> ErisilebilirRandevular(IslemYapan yapan);

    // Kurallara uyuyorsa bekleyen randevu oluşturur, uymuyorsa nedenini döner
    Task<IslemSonucu<Randevu>> OlusturAsync(RandevuIstegi istek, IslemYapan yapan);

    // Saatin uygunluğunu kontrol eder, düzenlenen randevunun eski saati hariç tutulur
    Task<string?> UygunlukKontrolAsync(int veterinerId, int hizmetId, DateTime baslangic, int? haricRandevuId = null);

    // Bir gün ve hizmet için boş saatleri listeler, hekim seçilmezse hepsine bakar
    Task<List<BosSaat>> BosSaatleriGetirAsync(int hizmetId, DateOnly tarih, int? veterinerId = null);

    // Onay, red, tamamlama ve iptal işlemleri
    Task<IslemSonucu<Randevu>> DurumDegistirAsync(int randevuId, RandevuDurumu yeniDurum,
        IslemYapan yapan, string? aciklama = null);

    // Admin randevunun saatini veya hekimini değiştirir
    Task<IslemSonucu<Randevu>> GuncelleAsync(int randevuId, int veterinerId, DateTime baslangic, IslemYapan yapan);

    // Muayene notunu kaydeder, onaylı randevuyu tamamlandı yapar
    Task<IslemSonucu<Randevu>> MuayeneNotuKaydetAsync(int randevuId, MuayeneNotuIstegi istek, IslemYapan yapan);

    // Sadece reddedilmiş veya iptal edilmiş randevu silinebilir
    Task<IslemSonucu<Randevu>> SilAsync(int randevuId, IslemYapan yapan);

    // Arayüzde hangi düğmelerin görüneceğini belirleyen kontroller
    bool IslemYapabilirMi(Randevu randevu, RandevuDurumu yeniDurum, IslemYapan yapan);
    bool MuayeneNotuGirebilirMi(Randevu randevu, IslemYapan yapan);
    bool SilinebilirMi(Randevu randevu, IslemYapan yapan);
}
