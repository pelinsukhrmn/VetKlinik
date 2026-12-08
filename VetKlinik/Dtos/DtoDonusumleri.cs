using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Services;

namespace VetKlinik.Dtos;

// Entity'den DTO'ya dönüşümler, API ve MCP araçları bunları ortak kullanıyor
public static class DtoDonusumleri
{
    public static HayvanDto HayvanDto(EvcilHayvan h) =>
        new(h.Id, h.Ad, TurkceAdlar.Tur(h.Tur), h.Irk, h.DogumTarihi, h.Kilo);

    public static AsiDto AsiDto(AsiSatiri s) =>
        new(s.Id, s.AsiAdi, s.YapilmaTarihi, s.SonrakiDozTarihi, s.Durum.ToString(), s.KalanGun,
            AsiTakvimi.Aciklama(s));

    // Aşı takvimini yaklaşan ve geçmiş kayıtlar olarak ikiye ayırıyoruz
    public static AsiTakvimiDto AsiTakvimiDto(EvcilHayvan h, List<AsiSatiri> satirlar) => new(
        h.Id,
        h.Ad,
        Yaklasan: satirlar
            .Where(s => s.Durum is AsiDurumu.Gecikmis or AsiDurumu.Yaklasiyor or AsiDurumu.Guncel)
            .OrderBy(s => s.SonrakiDozTarihi)
            .Select(AsiDto).ToList(),
        Gecmis: satirlar.OrderByDescending(s => s.YapilmaTarihi).Select(AsiDto).ToList());

    // Randevunun hizmet, hayvan ve hekim bilgileri önceden yüklenmiş olmalı
    public static RandevuDto RandevuDto(Randevu r) => new(
        r.Id,
        r.EvcilHayvanId,
        r.EvcilHayvan!.Ad,
        r.HizmetId,
        r.Hizmet!.Ad,
        r.VeterinerId,
        TurkceAdlar.HekimAdi(r.Veteriner!.Unvan, r.Veteriner.Kullanici!.Ad, r.Veteriner.Kullanici.Soyad),
        r.Baslangic,
        r.Bitis,
        r.SureDakika,
        r.Ucret,
        TurkceAdlar.Durum(r.Durum),
        r.SahipNotu,
        r.RedNedeni);
}
