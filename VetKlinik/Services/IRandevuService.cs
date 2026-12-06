using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Services;

public interface IRandevuService
{
    // Kullanıcının görebileceği randevular (IDOR kuralı tek yerde):
    // admin hepsini, veteriner kendi randevularını, üye kendi hayvanlarının randevularını görür.
    IQueryable<Randevu> ErisilebilirRandevular(IslemYapan yapan);

    // Kurallara uyuyorsa "Bekliyor" durumunda randevu oluşturur; uymuyorsa nedenini döndürür
    Task<IslemSonucu<Randevu>> OlusturAsync(RandevuIstegi istek, IslemYapan yapan);

    // Randevu oluşturmadan kontrol eder. Uygunsa null, değilse nedenini döndürür.
    // haricRandevuId: düzenlenen randevu kendi eski saatini "dolu" saymasın diye hesaba katılmaz.
    Task<string?> UygunlukKontrolAsync(int veterinerId, int hizmetId, DateTime baslangic, int? haricRandevuId = null);

    // Bir günde, bir hizmet için boş saatleri listeler (hekim verilmezse tüm uygun hekimler)
    Task<List<BosSaat>> BosSaatleriGetirAsync(int hizmetId, DateOnly tarih, int? veterinerId = null);

    // Onay, red, tamamlama ve iptal işlemleri
    Task<IslemSonucu<Randevu>> DurumDegistirAsync(int randevuId, RandevuDurumu yeniDurum,
        IslemYapan yapan, string? aciklama = null);

    // Admin: randevunun tarih/saatini veya hekimini değiştirir (aynı çakışma kurallarıyla)
    Task<IslemSonucu<Randevu>> GuncelleAsync(int randevuId, int veterinerId, DateTime baslangic, IslemYapan yapan);

    // Hekim veya admin: muayene notunu kaydeder. Randevu onaylıysa aynı anda "Tamamlandı" yapılır.
    Task<IslemSonucu<Randevu>> MuayeneNotuKaydetAsync(int randevuId, MuayeneNotuIstegi istek, IslemYapan yapan);

    // Admin: sadece reddedilmiş veya iptal edilmiş randevu silinebilir
    Task<IslemSonucu<Randevu>> SilAsync(int randevuId, IslemYapan yapan);

    // Arayüzde düğmeyi göstermek için. Randevunun Veteriner ve EvcilHayvan'ı yüklenmiş olmalı.
    bool IslemYapabilirMi(Randevu randevu, RandevuDurumu yeniDurum, IslemYapan yapan);
    bool MuayeneNotuGirebilirMi(Randevu randevu, IslemYapan yapan);
    bool SilinebilirMi(Randevu randevu, IslemYapan yapan);
}
