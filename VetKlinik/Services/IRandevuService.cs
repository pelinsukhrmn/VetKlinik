using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Services;

public interface IRandevuService
{
    // Kurallara uyuyorsa "Bekliyor" durumunda randevu oluşturur; uymuyorsa nedenini döndürür
    Task<IslemSonucu<Randevu>> OlusturAsync(RandevuIstegi istek, IslemYapan yapan);

    // Randevu oluşturmadan kontrol eder. Uygunsa null, değilse nedenini döndürür
    Task<string?> UygunlukKontrolAsync(int veterinerId, int hizmetId, DateTime baslangic);

    // Bir günde, bir hizmet için boş saatleri listeler (hekim verilmezse tüm uygun hekimler)
    Task<List<BosSaat>> BosSaatleriGetirAsync(int hizmetId, DateOnly tarih, int? veterinerId = null);

    // Onay, red, tamamlama ve iptal işlemleri
    Task<IslemSonucu<Randevu>> DurumDegistirAsync(int randevuId, RandevuDurumu yeniDurum,
        IslemYapan yapan, string? aciklama = null);
}