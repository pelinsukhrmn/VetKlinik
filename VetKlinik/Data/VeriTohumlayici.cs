using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Models;
using VetKlinik.Models.Entities;
using VetKlinik.Models.Enums;

namespace VetKlinik.Data;

public static class VeriTohumlayici
{
    // Ödevde istenen admin giriş bilgileri
    private const string AdminEmail = "b241210104@sakarya.edu.tr";
    private const string AdminSifre = "sau";

    // Uygulama açılırken veritabanını hazırlayıp örnek verileri ekliyoruz
    public static async Task TohumlaAsync(IServiceProvider services)
    {
        var db = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        // Bekleyen migration'lar uygulanıyor, veritabanı yoksa oluşturuluyor
        await db.Database.MigrateAsync();

        // Eksik rolleri oluşturuyoruz
        foreach (var rol in new[] { Roller.Admin, Roller.Veteriner, Roller.Uye })
        {
            if (!await roleManager.RoleExistsAsync(rol))
                await roleManager.CreateAsync(new IdentityRole(rol));
        }

        await AdminOlusturAsync(userManager);
        await KlinikVerileriAsync(db);
        await OrnekKullanicilarAsync(db, userManager);
    }

    private static async Task AdminOlusturAsync(UserManager<ApplicationUser> userManager)
    {
        // Admin yoksa oluşturuyoruz
        var admin = await userManager.FindByEmailAsync(AdminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = AdminEmail,
                Email = AdminEmail,
                EmailConfirmed = true,
                Ad = "Sistem",
                Soyad = "Yöneticisi"
            };

            // "sau" şifre kuralına uymadığı için hash'i elle hesaplayıp şifresiz oluşturuyoruz
            admin.PasswordHash = userManager.PasswordHasher.HashPassword(admin, AdminSifre);

            var sonuc = await userManager.CreateAsync(admin);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException("Admin oluşturulamadı: " +
                    string.Join(", ", sonuc.Errors.Select(e => e.Description)));
        }

        // Admin rolü yoksa ekleniyor
        if (!await userManager.IsInRoleAsync(admin, Roller.Admin))
            await userManager.AddToRoleAsync(admin, Roller.Admin);
    }

    // Uzmanlık, hizmet, çalışma saati ve aşı şablonları boşsa dolduruluyor
    private static async Task KlinikVerileriAsync(ApplicationDbContext db)
    {
        if (!await db.UzmanlikAlanlari.AnyAsync())
        {
            db.UzmanlikAlanlari.AddRange(
                new[] { "Küçük Hayvan", "Egzotik Hayvan", "Cerrahi", "Dermatoloji" }
                    .Select(ad => new UzmanlikAlani { Ad = ad }));
        }

        // Süre ve ücretler örnek, admin panelinden değiştirilebilir
        if (!await db.Hizmetler.AnyAsync())
        {
            db.Hizmetler.AddRange(
                new Hizmet { Ad = "Genel Muayene", SureDakika = 30, Ucret = 750 },
                new Hizmet { Ad = "Aşı Uygulaması", SureDakika = 15, Ucret = 500 },
                new Hizmet { Ad = "Kısırlaştırma", SureDakika = 120, Ucret = 4500 },
                new Hizmet { Ad = "Diş Temizliği", SureDakika = 60, Ucret = 2500 },
                new Hizmet { Ad = "Tıraş ve Bakım", SureDakika = 60, Ucret = 1000 });
        }

        // Pazar kapalı, cumartesi yarım gün, hafta içi 9-18
        if (!await db.KlinikCalismaSaatleri.AnyAsync())
        {
            foreach (var gun in Enum.GetValues<DayOfWeek>())
            {
                db.KlinikCalismaSaatleri.Add(gun switch
                {
                    DayOfWeek.Sunday => new KlinikCalismaSaati { Gun = gun, KapaliMi = true },
                    DayOfWeek.Saturday => new KlinikCalismaSaati
                        { Gun = gun, AcilisSaati = new TimeOnly(10, 0), KapanisSaati = new TimeOnly(14, 0) },
                    _ => new KlinikCalismaSaati
                        { Gun = gun, AcilisSaati = new TimeOnly(9, 0), KapanisSaati = new TimeOnly(18, 0) }
                });
            }
        }

        // Örnek aşı şablonları, gerçek değerleri admin panelinden girilebilir
        if (!await db.AsiSablonlari.AnyAsync())
        {
            db.AsiSablonlari.AddRange(
                new AsiSablonu { Tur = HayvanTuru.Kedi, AsiAdi = "Karma Aşı", TekrarAraligiGun = 365 },
                new AsiSablonu { Tur = HayvanTuru.Kedi, AsiAdi = "Kuduz", TekrarAraligiGun = 365 },
                new AsiSablonu { Tur = HayvanTuru.Kedi, AsiAdi = "Lösemi (FeLV)", TekrarAraligiGun = 365 },
                new AsiSablonu { Tur = HayvanTuru.Kopek, AsiAdi = "Karma Aşı", TekrarAraligiGun = 365 },
                new AsiSablonu { Tur = HayvanTuru.Kopek, AsiAdi = "Kuduz", TekrarAraligiGun = 365 },
                new AsiSablonu { Tur = HayvanTuru.Kopek, AsiAdi = "Bronşin", TekrarAraligiGun = 365 });
        }

        await db.SaveChangesAsync();
    }

    // Demo için iki hekim, bir üye, bir kedi ve randevular ekleniyor
    private static async Task OrnekKullanicilarAsync(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        if (await db.Veterinerler.AnyAsync()) return;

        var uzmanliklar = await db.UzmanlikAlanlari.ToListAsync();
        var hizmetler = await db.Hizmetler.ToListAsync();
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        // 1. hekim: hafta içi, öğle arası olan çalışma düzeni
        var ayse = await KullaniciOlusturAsync(userManager,
            "ayse.yilmaz@vetklinik.test", "Vet12345", "Ayşe", "Yılmaz", Roller.Veteriner);

        var ayseHekim = new Veteriner
        {
            KullaniciId = ayse.Id,
            Unvan = "Vet. Hek.",
            Biyografi = "Kedi ve köpeklerde iç hastalıkları ve deri hastalıkları.",
            Uzmanliklar = uzmanliklar.Where(u => u.Ad is "Küçük Hayvan" or "Dermatoloji").ToList(),
            Hizmetler = hizmetler.Where(h => h.Ad != "Kısırlaştırma").ToList(),
            Musaitlikler = MusaitlikOlustur(
                new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday },
                (9, 12), (13, 17))
        };
        db.Veterinerler.Add(ayseHekim);

        // 2. hekim: cerrah, belli günler çalışıyor ve haftaya izinli
        var mehmet = await KullaniciOlusturAsync(userManager,
            "mehmet.demir@vetklinik.test", "Vet12345", "Mehmet", "Demir", Roller.Veteriner);

        db.Veterinerler.Add(new Veteriner
        {
            KullaniciId = mehmet.Id,
            Unvan = "Dr. Vet. Hek.",
            Biyografi = "Yumuşak doku cerrahisi ve egzotik hayvanlar.",
            Uzmanliklar = uzmanliklar.Where(u => u.Ad is "Cerrahi" or "Egzotik Hayvan").ToList(),
            Hizmetler = hizmetler.Where(h => h.Ad is "Kısırlaştırma" or "Genel Muayene" or "Diş Temizliği").ToList(),
            Musaitlikler = MusaitlikOlustur(
                new[] { DayOfWeek.Tuesday, DayOfWeek.Thursday }, (10, 16))
                .Concat(MusaitlikOlustur(new[] { DayOfWeek.Saturday }, (10, 14)))
                .ToList(),
            Izinler =
            {
                new VeterinerIzin
                {
                    BaslangicTarihi = bugun.AddDays(7),
                    BitisTarihi = bugun.AddDays(9),
                    Aciklama = "Kongre"
                }
            }
        });

        // Örnek üye ve ödev metnindeki "Pamuk"
        var uye = await KullaniciOlusturAsync(userManager,
            "uye@vetklinik.test", "Uye12345", "Deniz", "Kaya", Roller.Uye);

        var kuduz = await db.AsiSablonlari.FirstAsync(s => s.Tur == HayvanTuru.Kedi && s.AsiAdi == "Kuduz");
        var karma = await db.AsiSablonlari.FirstAsync(s => s.Tur == HayvanTuru.Kedi && s.AsiAdi == "Karma Aşı");

        // Kuduz aşısına 20 gün kalsın ki listede "yaklaşıyor" görünsün
        var kuduzTarihi = bugun.AddDays(-345);
        var karmaTarihi = bugun.AddMonths(-14);   // bir sonraki dozun tarihi geçmiş

        // Servis geçmiş saate izin vermediği için demo randevularını elle ekliyoruz
        var muayeneGunu = HaftaIciGunu(bugun.AddDays(-30), geriye: true);
        var asiGunu = HaftaIciGunu(bugun.AddDays(2), geriye: false);
        var genelMuayene = hizmetler.First(h => h.Ad == "Genel Muayene");
        var asiHizmeti = hizmetler.First(h => h.Ad == "Aşı Uygulaması");

        // Geçmişte tamamlanmış muayene, notu ve durum geçmişiyle
        var tamamlanan = new Randevu
        {
            Veteriner = ayseHekim,
            Hizmet = genelMuayene,
            Baslangic = muayeneGunu.ToDateTime(new TimeOnly(10, 0)),
            Bitis = muayeneGunu.ToDateTime(new TimeOnly(10, 0)).AddMinutes(genelMuayene.SureDakika),
            SureDakika = genelMuayene.SureDakika,
            Ucret = genelMuayene.Ucret,
            Durum = RandevuDurumu.Tamamlandi,
            SahipNotu = "Yıllık kontrol",
            OlusturulmaTarihi = muayeneGunu.AddDays(-3).ToDateTime(new TimeOnly(20, 15)),
            MuayeneNotu = new MuayeneNotu
            {
                Bulgular = "Genel durumu iyi. Diş taşı başlangıcı var. Karma aşının tarihi geçmiş.",
                Tedavi = "Karma aşı için randevu alınmalı. 6 ay sonra diş kontrolü önerilir."
            },
            // Bekliyor, onaylandı ve tamamlandı adımları
            DurumGecmisi =
            {
                new RandevuDurumGecmisi { YeniDurum = RandevuDurumu.Bekliyor, DegistirenKullaniciId = uye.Id,
                    Tarih = muayeneGunu.AddDays(-3).ToDateTime(new TimeOnly(20, 15)), Aciklama = "Randevu oluşturuldu." },
                new RandevuDurumGecmisi { EskiDurum = RandevuDurumu.Bekliyor, YeniDurum = RandevuDurumu.Onaylandi,
                    DegistirenKullaniciId = ayse.Id, Tarih = muayeneGunu.AddDays(-2).ToDateTime(new TimeOnly(9, 5)) },
                new RandevuDurumGecmisi { EskiDurum = RandevuDurumu.Onaylandi, YeniDurum = RandevuDurumu.Tamamlandi,
                    DegistirenKullaniciId = ayse.Id, Tarih = muayeneGunu.ToDateTime(new TimeOnly(10, 35)),
                    Aciklama = "Muayene tamamlandı, muayene notu girildi." }
            }
        };

        // Onay bekleyen aşı randevusu
        var bekleyen = new Randevu
        {
            Veteriner = ayseHekim,
            Hizmet = asiHizmeti,
            Baslangic = asiGunu.ToDateTime(new TimeOnly(10, 0)),
            Bitis = asiGunu.ToDateTime(new TimeOnly(10, 0)).AddMinutes(asiHizmeti.SureDakika),
            SureDakika = asiHizmeti.SureDakika,
            Ucret = asiHizmeti.Ucret,
            Durum = RandevuDurumu.Bekliyor,
            SahipNotu = "Karma aşısı",
            DurumGecmisi =
            {
                new RandevuDurumGecmisi { YeniDurum = RandevuDurumu.Bekliyor, DegistirenKullaniciId = uye.Id,
                    Aciklama = "Randevu oluşturuldu." }
            }
        };

        // Pamuk'u aşı, kilo ve randevu kayıtlarıyla birlikte ekliyoruz
        db.EvcilHayvanlar.Add(new EvcilHayvan
        {
            Ad = "Pamuk",
            Tur = HayvanTuru.Kedi,
            Irk = "Van Kedisi",
            DogumTarihi = bugun.AddYears(-3),
            Kilo = 4.2m,
            SahipId = uye.Id,
            AsiKayitlari =
            {
                new AsiKaydi
                {
                    AsiAdi = kuduz.AsiAdi, AsiSablonuId = kuduz.Id,
                    YapilmaTarihi = kuduzTarihi,
                    SonrakiDozTarihi = kuduzTarihi.AddDays(kuduz.TekrarAraligiGun!.Value)
                },
                new AsiKaydi
                {
                    AsiAdi = karma.AsiAdi, AsiSablonuId = karma.Id,
                    YapilmaTarihi = karmaTarihi,
                    SonrakiDozTarihi = karmaTarihi.AddDays(karma.TekrarAraligiGun!.Value)
                }
            },
            // Kilo grafiği için birkaç ölçüm
            KiloOlcumleri =
            {
                new KiloOlcumu { OlcumTarihi = bugun.AddMonths(-12), Kilo = 3.6m },
                new KiloOlcumu { OlcumTarihi = bugun.AddMonths(-6), Kilo = 4.0m },
                // Muayenede ölçülen kilo grafikte farklı işaretleniyor
                new KiloOlcumu { OlcumTarihi = muayeneGunu, Kilo = 4.2m, Randevu = tamamlanan }
            },
            Randevular = { tamamlanan, bekleyen }
        });

        await db.SaveChangesAsync();
    }

    // Kullanıcı yoksa oluşturup role ekliyoruz
    private static async Task<ApplicationUser> KullaniciOlusturAsync(UserManager<ApplicationUser> userManager,
        string email, string sifre, string ad, string soyad, string rol)
    {
        var kullanici = await userManager.FindByEmailAsync(email);
        if (kullanici is null)
        {
            kullanici = new ApplicationUser
            {
                UserName = email, Email = email, EmailConfirmed = true, Ad = ad, Soyad = soyad
            };
            var sonuc = await userManager.CreateAsync(kullanici, sifre);
            if (!sonuc.Succeeded)
                throw new InvalidOperationException($"{email} oluşturulamadı: " +
                    string.Join(", ", sonuc.Errors.Select(e => e.Description)));
        }

        if (!await userManager.IsInRoleAsync(kullanici, rol))
            await userManager.AddToRoleAsync(kullanici, rol);

        return kullanici;
    }

    // Ayşe Hanım hafta içi çalıştığı için demo günü hafta sonuna denk gelmesin
    private static DateOnly HaftaIciGunu(DateOnly gun, bool geriye)
    {
        while (gun.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
            gun = gun.AddDays(geriye ? -1 : 1);
        return gun;
    }

    // Verilen günler ve saat aralıklarından müsaitlik listesi üretiyoruz
    private static List<VeterinerMusaitlik> MusaitlikOlustur(DayOfWeek[] gunler, params (int Bas, int Bit)[] araliklar)
        => gunler.SelectMany(gun => araliklar.Select(a => new VeterinerMusaitlik
            {
                Gun = gun,
                BaslangicSaati = new TimeOnly(a.Bas, 0),
                BitisSaati = new TimeOnly(a.Bit, 0)
            }))
            .ToList();
}