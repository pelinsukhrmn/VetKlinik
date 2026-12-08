using System.ComponentModel;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using VetKlinik.Data;
using VetKlinik.Dtos;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;
using VetKlinik.Services;

namespace VetKlinik.Mcp;

// Yapay zekâ asistanının MCP üzerinden çağırdığı araçlar, mevcut servisleri kullanıyor
[McpServerToolType]
public class VetKlinikAraclari
{
    private static readonly CultureInfo Turkce = new("tr-TR");

    // Kullanılan servisler constructor ile geliyor
    private readonly IHttpContextAccessor _http;
    private readonly ApplicationDbContext _db;
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly IRandevuService _randevular;

    public VetKlinikAraclari(IHttpContextAccessor http, ApplicationDbContext db,
        IEvcilHayvanService hayvanlar, IRandevuService randevular)
    {
        _http = http;
        _db = db;
        _hayvanlar = hayvanlar;
        _randevular = randevular;
    }

    // İsteği yapan kullanıcı, /mcp ucu korumalı olduğu için hep dolu gelmeli
    private IslemYapan Yapan => _http.HttpContext?.User.IslemYapanOlarak()
        ?? throw new McpException("Oturum bilgisi bulunamadı.");

    // Kullanıcının hayvanlarını ada göre sıralı döndürüyor
    [McpServerTool(Name = "hayvanlarimi_listele", Title = "Hayvanlarımı listele", ReadOnly = true)]
    [Description("Kullanıcının kayıtlı evcil hayvanlarını (ad, tür, ırk, doğum tarihi, kilo) listeler. " +
                 "Diğer araçlarda hayvan adı gerektiğinde önce bunu çağır.")]
    public async Task<List<HayvanDto>> HayvanlarimiListele()
    {
        var hayvanlar = await _hayvanlar.ErisilebilirHayvanlar(Yapan).AsNoTracking()
            .OrderBy(h => h.Ad).ToListAsync();
        return hayvanlar.Select(DtoDonusumleri.HayvanDto).ToList();
    }

    // Hayvanın aşı geçmişi ve sıradaki aşı tarihleri
    [McpServerTool(Name = "asi_durumu", Title = "Aşı durumu", ReadOnly = true)]
    [Description("Bir evcil hayvanın aşı geçmişini ve bir sonraki aşı tarihlerini döndürür. " +
                 "'Pamuk'un bir sonraki aşısı ne zaman?' gibi soruları cevaplar. " +
                 "Yaklasan listesi tarih sırasındadır; Durum: Gecikmis, Yaklasiyor (30 gün içinde), Guncel.")]
    public async Task<AsiTakvimiDto> AsiTakvimiGetir(
        [Description("Evcil hayvanın adı, örn. Pamuk")] string hayvanAdi)
    {
        var hayvan = await HayvanBulAsync(hayvanAdi, asilarla: true);
        var satirlar = AsiTakvimi.Hesapla(hayvan.AsiKayitlari, DateOnly.FromDateTime(DateTime.Today));
        return DtoDonusumleri.AsiTakvimiDto(hayvan, satirlar);
    }

    // Aktif hizmetleri süre ve ücretiyle listeliyor
    [McpServerTool(Name = "klinik_hizmetleri", Title = "Klinik hizmetleri", ReadOnly = true)]
    [Description("Klinikte verilen aktif hizmetleri süre (dakika) ve ücretiyle (TL) listeler.")]
    public async Task<List<HizmetDto>> KlinikHizmetleri()
    {
        return await _db.Hizmetler.AsNoTracking()
            .Where(h => h.AktifMi).OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();
    }

    // Seçilen gün ve hizmet için boş saatleri hekimlere göre grupluyoruz
    [McpServerTool(Name = "bos_randevu_saatleri", Title = "Boş randevu saatleri", ReadOnly = true)]
    [Description("Seçilen gün ve hizmet için o gün boş olan hekimleri ve saatleri listeler. " +
                 "Hekimin çalışma saatleri, izinleri, diğer randevuları ve hizmet süresi hesaba katılır. " +
                 "hizmetId'yi klinik_hizmetleri aracından alabilirsin.")]
    public async Task<UygunHekimlerCevabi> UygunSaatler(
        [Description("Hizmetin id'si (klinik_hizmetleri sonucundaki Id)")] int hizmetId,
        [Description("Tarih, yyyy-MM-dd biçiminde (örn. 2026-12-10)")] string tarih)
    {
        var h = await HizmetGetirAsync(hizmetId);
        var gun = TarihCoz(tarih);

        var saatler = await _randevular.BosSaatleriGetirAsync(h.Id, gun);
        var hekimler = saatler
            .GroupBy(s => new { s.VeterinerId, s.VeterinerAdi })
            .Select(g => new UygunHekimDto(g.Key.VeterinerId, g.Key.VeterinerAdi,
                g.Select(s => s.Baslangic.ToString("HH:mm")).ToList()))
            .ToList();

        return new UygunHekimlerCevabi(h.Id, h.Ad, h.SureDakika, gun, hekimler);
    }

    // Veri yazan tek araç, yalnızca bekleyen randevu ekliyor
    [McpServerTool(Name = "randevu_talep_et", Title = "Randevu talep et", ReadOnly = false, Destructive = false)]
    [Description("Kullanıcının evcil hayvanı için 'Bekliyor' durumunda randevu oluşturur. " +
                 "Hekim veya admin onaylayınca kesinleşir. Saat uygun değilse (çakışma, mesai dışı, izin) " +
                 "nedenini hata olarak döndürür; o durumda bos_randevu_saatleri ile uygun saat önerebilirsin. " +
                 "Oluşturmadan önce kullanıcıdan hayvan, hizmet, hekim ve saat için onay al.")]
    public async Task<RandevuDto> RandevuOlustur(
        [Description("Evcil hayvanın adı")] string hayvanAdi,
        [Description("Hizmetin id'si (klinik_hizmetleri sonucundaki Id)")] int hizmetId,
        [Description("Hekimin id'si (bos_randevu_saatleri sonucundaki VeterinerId)")] int veterinerId,
        [Description("Başlangıç zamanı, yyyy-MM-dd HH:mm biçiminde (örn. 2026-12-10 10:30)")] string baslangic,
        [Description("Hekime iletilecek not (isteğe bağlı)")] string? not = null)
    {
        var yapan = Yapan;
        var hayvan = await HayvanBulAsync(hayvanAdi, asilarla: false);
        var h = await HizmetGetirAsync(hizmetId);

        // Tarihi birkaç biçimde okumayı deniyoruz
        if (!DateTime.TryParseExact(baslangic.Trim(), new[] { "yyyy-MM-dd HH:mm", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss" },
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var zaman))
            throw new McpException("Başlangıç zamanı 'yyyy-MM-dd HH:mm' biçiminde olmalı (örn. 2026-12-10 10:30).");

        // Sahiplik, müsaitlik ve çakışma kontrolleri formdaki aynı metotta yapılıyor
        var sonuc = await _randevular.OlusturAsync(new RandevuIstegi(hayvan.Id, h.Id, veterinerId, zaman, not), yapan);
        if (!sonuc.Basarili)
            throw new McpException($"Randevu oluşturulamadı: {sonuc.Hata}");

        // Oluşan randevuyu ilişkileriyle tekrar okuyup dönüyoruz
        var r = await RandevuSorgusu(yapan).FirstAsync(x => x.Id == sonuc.Veri!.Id);
        return DtoDonusumleri.RandevuDto(r);
    }

    // Kullanıcının randevuları, istenirse sadece yaklaşan aktif olanlar
    [McpServerTool(Name = "randevularimi_getir", Title = "Randevularımı getir", ReadOnly = true)]
    [Description("Kullanıcının randevularını durumlarıyla (Onay bekliyor, Onaylandı, Tamamlandı...) listeler.")]
    public async Task<List<RandevuDto>> RandevularimiGetir(
        [Description("true: sadece bugünden sonraki aktif randevular; false: geçmiş dahil hepsi")] bool sadeceYaklasan = true)
    {
        var sorgu = RandevuSorgusu(Yapan);
        if (sadeceYaklasan)
        {
            var simdi = DateTime.Now;
            sorgu = sorgu.Where(r => r.Baslangic >= simdi &&
                (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi));
        }

        // En fazla 50 randevu getiriyoruz
        var liste = await sorgu.OrderBy(r => r.Baslangic).Take(50).ToListAsync();
        return liste.Select(DtoDonusumleri.RandevuDto).ToList();
    }

    // Yardımcı metotlar

    // Randevuları hizmet, hayvan ve hekim bilgisiyle getiren sorgu
    private IQueryable<Randevu> RandevuSorgusu(IslemYapan yapan) =>
        _randevular.ErisilebilirRandevular(yapan).AsNoTracking()
            .Include(r => r.Hizmet)
            .Include(r => r.EvcilHayvan)
            .Include(r => r.Veteriner).ThenInclude(v => v!.Kullanici);

    // Hayvanı kullanıcının kendi hayvanları içinde, büyük/küçük harfe bakmadan arıyoruz
    private async Task<EvcilHayvan> HayvanBulAsync(string ad, bool asilarla)
    {
        var sorgu = _hayvanlar.ErisilebilirHayvanlar(Yapan).AsNoTracking();
        if (asilarla)
            sorgu = sorgu.Include(h => h.AsiKayitlari);

        var aranan = ad.Trim().ToLower(Turkce);
        var eslesenler = (await sorgu.ToListAsync())
            .Where(h => h.Ad.Trim().ToLower(Turkce) == aranan)
            .ToList();

        // Hiç yoksa ya da birden fazla eşleşme varsa açıklayıcı hata veriyoruz
        return eslesenler.Count switch
        {
            1 => eslesenler[0],
            0 => throw new McpException($"'{ad}' adında bir hayvanınız bulunamadı. hayvanlarimi_listele ile adları görebilirsiniz."),
            _ => throw new McpException($"'{ad}' adında {eslesenler.Count} hayvan var " +
                                        $"({string.Join(", ", eslesenler.Select(h => $"{TurkceAdlar.Tur(h.Tur)}, {h.Irk ?? "ırk belirtilmemiş"}"))}). " +
                                        "Kullanıcıya hangisi olduğunu sorun.")
        };
    }

    // Hizmet aktif değilse mevcut hizmetleri hata mesajında gösteriyoruz
    private async Task<Hizmet> HizmetGetirAsync(int hizmetId)
    {
        var aktifler = await _db.Hizmetler.AsNoTracking().Where(h => h.AktifMi).ToListAsync();
        return aktifler.FirstOrDefault(h => h.Id == hizmetId) ?? throw new McpException(
            $"{hizmetId} numaralı aktif hizmet yok. Mevcut hizmetler: " +
            $"{string.Join(", ", aktifler.Select(h => $"{h.Id} = {h.Ad}"))}.");
    }

    // yyyy-MM-dd biçimindeki tarihi çözüyor
    private static DateOnly TarihCoz(string tarih) =>
        DateOnly.TryParseExact(tarih.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var gun)
            ? gun
            : throw new McpException("Tarih 'yyyy-MM-dd' biçiminde olmalı (örn. 2026-12-10).");
}
