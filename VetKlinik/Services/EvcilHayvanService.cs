using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

public interface IEvcilHayvanService
{
    // Kullanıcının görebileceği hayvanlar. Başkasının hayvanı bu sorguda hiç yer almaz.
    IQueryable<EvcilHayvan> ErisilebilirHayvanlar(IslemYapan yapan);

    // Görmek ile değiştirmek farklı: veteriner hastasını görür ama bilgilerini değiştiremez
    bool DuzenleyebilirMi(EvcilHayvan hayvan, IslemYapan yapan);

    // Aşı kaydını sahip ve admin girer; veteriner de kendi hastasına aşı girebilir
    bool AsiGirebilirMi(EvcilHayvan hayvan, IslemYapan yapan);
}

public class EvcilHayvanService : IEvcilHayvanService
{
    private readonly ApplicationDbContext _db;

    public EvcilHayvanService(ApplicationDbContext db)
    {
        _db = db;
    }

    public IQueryable<EvcilHayvan> ErisilebilirHayvanlar(IslemYapan yapan)
    {
        var kullaniciId = yapan.KullaniciId;
        var sorgu = _db.EvcilHayvanlar.AsQueryable();

        if (yapan.AdminMi)
            return sorgu;

        if (yapan.VeterinerMi)
            return sorgu.Where(h => h.SahipId == kullaniciId ||
                                    h.Randevular.Any(r => r.Veteriner!.KullaniciId == kullaniciId));

        return sorgu.Where(h => h.SahipId == kullaniciId);
    }

    public bool DuzenleyebilirMi(EvcilHayvan hayvan, IslemYapan yapan) =>
        yapan.AdminMi || hayvan.SahipId == yapan.KullaniciId;

    // DİKKAT: Bu metot sadece ErisilebilirHayvanlar sorgusundan gelmiş bir hayvan için çağrılmalı.
    // "Veteriner ise girebilir" kısmı, veterinerin o sorguda sadece kendi hastalarını
    // görebilmesine dayanıyor; başka bir yoldan gelen hayvanla çağrılırsa her hekime izin verir.
    public bool AsiGirebilirMi(EvcilHayvan hayvan, IslemYapan yapan) =>
        DuzenleyebilirMi(hayvan, yapan) || yapan.VeterinerMi;
}
