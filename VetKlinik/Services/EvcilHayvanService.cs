using VetKlinik.Data;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

public interface IEvcilHayvanService
{
    // Kullanıcının görebildiği hayvanlar, başkasının hayvanı bu sorguya girmiyor
    IQueryable<EvcilHayvan> ErisilebilirHayvanlar(IslemYapan yapan);

    // Hekim hastasını görebilir ama bilgilerini değiştiremez
    bool DuzenleyebilirMi(EvcilHayvan hayvan, IslemYapan yapan);

    // Aşıyı sahip ve admin girer, hekim de kendi hastasına girebilir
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
        // Admin hepsini, hekim kendi hastalarını, üye kendi hayvanlarını görüyor
        var kullaniciId = yapan.KullaniciId;
        var sorgu = _db.EvcilHayvanlar.AsQueryable();

        if (yapan.AdminMi)
            return sorgu;

        if (yapan.VeterinerMi)
            return sorgu.Where(h => h.SahipId == kullaniciId ||
                                    h.Randevular.Any(r => r.Veteriner!.KullaniciId == kullaniciId));

        return sorgu.Where(h => h.SahipId == kullaniciId);
    }

    // Sadece sahibi ve admin düzenleyebilir
    public bool DuzenleyebilirMi(EvcilHayvan hayvan, IslemYapan yapan) =>
        yapan.AdminMi || hayvan.SahipId == yapan.KullaniciId;

    // Hayvan ErisilebilirHayvanlar'dan gelmeli, yoksa her hekime izin vermiş oluruz
    public bool AsiGirebilirMi(EvcilHayvan hayvan, IslemYapan yapan) =>
        DuzenleyebilirMi(hayvan, yapan) || yapan.VeterinerMi;
}
