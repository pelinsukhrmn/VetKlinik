# Veteriner Kliniği Randevu ve Hasta Takip Sistemi

- **Öğrenci No:** B241210104
- **Ad Soyad:** Pelinsu Kahraman
- **Ders Grubu:** 1A
- **GitHub:** https://github.com/pelinsukhrmn/VetKlinik

## İçindekiler

1. [Proje Hakkında](#proje-hakkında)
2. [Kullanılan Teknolojiler](#kullanılan-teknolojiler)
3. [Kurulum ve Çalıştırma](#kurulum-ve-çalıştırma)
4. [Test Hesapları](#test-hesapları)
5. [Roller ve Yetkiler](#roller-ve-yetkiler)
6. [Veritabanı Modeli](#veritabanı-modeli)
7. [Randevu Kuralları](#randevu-kuralları)
8. [Projeye Özgü Özellikler](#projeye-özgü-özellikler)
9. [Ekran Görüntüleri](#ekran-görüntüleri)
10. [REST API](#rest-api)
11. [MCP Sunucusu](#mcp-sunucusu)
12. [Birim Testleri](#birim-testleri)
13. [Bilinen Sınırlar](#bilinen-sınırlar)

## Proje Hakkında

ASP.NET Core MVC (.NET 10) ile geliştirilmiş bir veteriner kliniği uygulaması. Klinik, sunduğu hizmetleri (süre ve ücretleriyle), veteriner hekimleri, hekimlerin uzmanlık alanlarını, çalışma saatlerini ve izinlerini bu sistemden yönetir. Hayvan sahipleri üye olup evcil hayvanlarını kaydeder, aşı geçmişlerini takip eder ve uygun hekimden randevu alır. Randevu "Bekliyor" durumunda oluşur; ilgili hekim ya da admin onaylar veya reddeder. Tamamlanan randevuya hekim muayene notu girer.

Uygulamanın iş kuralları tek bir servis katmanındadır. Aynı servisleri üç ayrı giriş noktası kullanır:

- **MVC sayfaları:** tarayıcıdan kullanım
- **REST API (`/api/...`):** LINQ ile filtreleme yapan, DTO döndüren uçlar
- **MCP sunucusu (`/mcp`):** Claude Desktop veya MCP Inspector gibi bir yapay zekâ istemcisinin çağırabileceği araçlar. Örneğin kullanıcı asistana "Pamuk'un bir sonraki aşısı ne zaman?" diye sorduğunda cevap doğrudan bu uygulamadan gelir.

Uygulama tek bir klinik üzerinde çalışır.

## Kullanılan Teknolojiler

| Alan | Teknoloji |
|---|---|
| Uygulama | .NET 10, ASP.NET Core MVC, Razor Pages (Identity sayfaları) |
| Veritabanı | SQLite, Entity Framework Core 10 (Code First, Migration), LINQ |
| Kimlik | ASP.NET Core Identity (çerez) + kişisel erişim anahtarı (Bearer, API ve MCP için) |
| API | `[ApiController]`, DTO, ProblemDetails, .NET 10 yerleşik OpenAPI (`/openapi/v1.json`) |
| Yapay zekâ | ModelContextProtocol.AspNetCore 2.4.1 (resmî MCP C# SDK), Streamable HTTP |
| Arayüz | Bootstrap 5, jQuery, jQuery Validation (istemci tarafı doğrulama), Chart.js (kilo grafiği) |
| Test | xUnit, EF Core SQLite (bellek içi) |

## Kurulum ve Çalıştırma

Gereken tek şey [.NET 10 SDK](https://dotnet.microsoft.com/download).

```powershell
git clone https://github.com/pelinsukhrmn/VetKlinik.git
cd VetKlinik\VetKlinik
dotnet run
```

Uygulama http://localhost:5204 adresinde açılır. İlk açılışta SQLite veritabanı (`app.db`) migration'larla oluşturulur ve örnek veriler (hizmetler, hekimler, çalışma saatleri, aşı şablonları, örnek üye ve hayvanı, örnek randevular) otomatik eklenir. Ayrıca `dotnet ef database update` çalıştırmaya gerek yoktur.

Veritabanını sıfırlamak için uygulamayı durdurup `VetKlinik\app.db` dosyasını silmek yeterlidir; bir sonraki açılışta yeniden oluşur.

Testleri çalıştırmak için depo kök klasöründe:

```powershell
dotnet test
```

## Test Hesapları

| Rol | E-posta | Şifre | Not |
|---|---|---|---|
| Admin | b241210104@sakarya.edu.tr | sau | Ödev metninde istenen admin hesabı |
| Veteriner | ayse.yilmaz@vetklinik.test | Vet12345 | Hafta içi çalışır, öğle arası vardır |
| Veteriner | mehmet.demir@vetklinik.test | Vet12345 | Cerrah; haftanın belirli günleri çalışır, önümüzdeki hafta izinlidir |
| Üye | uye@vetklinik.test | Uye12345 | Kedisi **Pamuk** (aşı kayıtları ve randevu geçmişi var) |

## Roller ve Yetkiler

Sistemde üç rol vardır: **Admin**, **Veteriner** ve **Üye**. Yetki kontrolü yalnızca menüyü gizleyerek yapılmaz. Her istekte servis katmanında tekrar kontrol edilir.

| İşlem | Üye | Veteriner | Admin |
|---|---|---|---|
| Üye olma, giriş | ✔ | ✔ | ✔ |
| Evcil hayvan ekleme | ✔ | — | — |
| Evcil hayvan düzenleme, fotoğraf yükleme | Kendi hayvanları | — | Tümü |
| Hayvan detayını görme (aşılar, kilo grafiği, randevu geçmişi) | Kendi hayvanları | Kendi hayvanları ve randevusu olduğu hastalar | Tümü |
| Aşı kaydı girme | Kendi hayvanları | Kendi hastaları | Tümü |
| Randevu alma | Kendi hayvanları için | — | — |
| Randevu iptali | Saati gelmemiş kendi randevusu | Kendi randevuları | Tümü |
| Randevu onaylama, reddetme (red nedeniyle) | — | Yalnızca kendi randevuları | Tümü |
| Muayene notu girme (randevuyu tamamlar, kilo ölçümü ekler) | — | Kendi randevusu, saati geldikten sonra | Tümü |
| Randevu taşıma (tarih, saat, hekim) | — | — | ✔ |
| Randevu silme | — | — | Yalnızca reddedilmiş veya iptal edilmiş olanlar |
| Hizmet, veteriner, uzmanlık, aşı şablonu, klinik saatleri yönetimi | — | — | ✔ (Admin paneli) |

**Başka kullanıcının kaydı.** Bir üye adres çubuğunda id'yi değiştirerek başka bir üyenin hayvanını veya randevusunu açmaya çalışırsa **404** alır. 403 dönülmez, çünkü 403 o kaydın var olduğunu ele verir. Bu kural tek yerde, `EvcilHayvanService.ErisilebilirHayvanlar` ve `RandevuService.ErisilebilirRandevular` sorgularında yazılıdır. MVC sayfaları, REST API ve MCP araçlarının hepsi bu sorguları kullanır.

## Veritabanı Modeli

```mermaid
erDiagram
    ApplicationUser ||--o{ EvcilHayvan : "sahibidir"
    ApplicationUser ||--o| Veteriner : "hesabidir"
    ApplicationUser ||--o{ KullaniciErisimAnahtari : "erisim anahtari"
    Veteriner }o--o{ UzmanlikAlani : "uzmanlik"
    Veteriner }o--o{ Hizmet : "verebilir"
    Veteriner ||--o{ VeterinerMusaitlik : "musaitlik"
    EvcilHayvan ||--o{ AsiKaydi : "asi kaydi"
    EvcilHayvan ||--o{ Randevu : "randevu"
    Veteriner ||--o{ Randevu : "randevu"
    Hizmet ||--o{ Randevu : "randevu"
    Randevu ||--o| MuayeneNotu : "not"
    Veteriner ||--o{ VeterinerIzin : "izin"
    EvcilHayvan ||--o{ KiloOlcumu : "kilo"
    AsiSablonu |o--o{ AsiKaydi : "sablon"
    Randevu ||--o{ RandevuDurumGecmisi : "gecmis"

    ApplicationUser { string Id PK
        string Ad
        string Soyad
        string Email }
    Hizmet { int Id PK
        string Ad
        int SureDakika
        decimal Ucret
        bool AktifMi }
    Veteriner { int Id PK
        string KullaniciId FK
        string Unvan }
    EvcilHayvan { int Id PK
        string SahipId FK
        string Ad
        string Tur
        date DogumTarihi
        decimal Kilo }
    AsiKaydi { int Id PK
        int EvcilHayvanId FK
        string AsiAdi
        date YapilmaTarihi
        date SonrakiDozTarihi }
    Randevu { int Id PK
        int EvcilHayvanId FK
        int VeterinerId FK
        int HizmetId FK
        datetime Baslangic
        datetime Bitis
        decimal Ucret
        string Durum }
    MuayeneNotu { int Id PK
        int RandevuId FK
        string Bulgular }
    VeterinerMusaitlik { int Id PK
        int VeterinerId FK
        int Gun
        time BaslangicSaati
        time BitisSaati }
    KlinikCalismaSaati { int Id PK
        int Gun
        time AcilisSaati
        time KapanisSaati }
    AsiSablonu { int Id PK
        string AsiAdi
        string Tur
        int TekrarAraligiGun }
    VeterinerIzin { int Id PK
        int VeterinerId FK
        date BaslangicTarihi
        date BitisTarihi }
    KiloOlcumu { int Id PK
        int EvcilHayvanId FK
        date OlcumTarihi
        decimal Kilo }
    RandevuDurumGecmisi { int Id PK
        int RandevuId FK
        string EskiDurum
        string YeniDurum
        string DegistirenKullaniciId FK
        datetime Tarih }
    KullaniciErisimAnahtari { int Id PK
        string KullaniciId FK
        string Ad
        string AnahtarHash
        string OnEk
        datetime OlusturulmaTarihi
        datetime SonKullanimTarihi
        bool IptalMi }
```

Diyagramla ilgili notlar:

- **Saklanan ücret ve süre.** Randevu, oluşturulduğu andaki ücreti ve süreyi kendi içinde saklar. Böylece hizmet fiyatı değişse de geçmiş kayıtlar ve ciro raporu doğru kalır.
- **Klinik saatleri.** `KlinikCalismaSaati` başka bir tabloya bağlı değildir. Kliniğin genel açılış-kapanış saatlerini tutar; hekim müsaitliği bu saatlerin içinde kalmalıdır.
- **Enum'lar.** Enum alanları (`Tur`, `Durum`) veritabanında metin olarak saklanır.
- **Erişim anahtarları.** `KullaniciErisimAnahtari` tablosu MCP ve API için kişisel erişim anahtarlarını tutar. Anahtarın kendisi saklanmaz, yalnızca SHA-256 özeti (`AnahtarHash`) ve tanıma kolaylığı için ilk 8 karakteri (`OnEk`) tutulur.

## Randevu Kuralları

Randevu oluşturma ve taşıma kuralları tek bir metotta (`RandevuService.UygunlukKontrolAsync`) yazılıdır. Bir saatin uygun sayılması için:

1. Geçmiş bir saat olmamalı; randevu aynı gün içinde bitmeli.
2. Klinik o gün açık olmalı ve randevu klinik saatleri içinde kalmalı.
3. Hekim o gün izinli olmamalı.
4. Randevu, **hizmet süresi dahil**, hekimin o günkü müsaitlik aralıklarından birinin içinde kalmalı. Öğle arası iki ayrı müsaitlik aralığıyla tanımlandığı için 11:45'te başlayan 30 dakikalık bir muayene öğle arasına taşar ve reddedilir.
5. Seçilen hekim o hizmeti verebiliyor olmalı.
6. Hekimin o aralıkta "Bekliyor" ya da "Onaylandı" durumunda başka randevusu olmamalı. Aynı hayvanın da aynı saatte başka randevusu olmamalı.

Çakışma kontrolü iki aralığın kesişmesine bakar:

```
A ile B çakışır  ⇔  A.Baslangic < B.Bitis  ve  B.Baslangic < A.Bitis
```

Bu formülde `Bitis = Baslangic + hizmet süresi`. Formül eşitsizlik kullandığı için bitişik randevular çakışmaz (10:00-10:30 ile 10:30-11:00). Reddedilen veya iptal edilen randevular saati boşaltır.

Kural ihlal edilirse kullanıcıya nedeni söylenir. Örneğin: "Hekimin 10:00-10:30 arasında başka bir randevusu var.", "Hekim bu tarihte izinlidir.", "Klinik bu gün 10:00-14:00 arasında açıktır.", "Hekim bu saat aralığında çalışmıyor. Bu günkü çalışma saatleri: ...". Randevu formu seçilen gün için boş saatleri 15 dakikalık adımlarla önerir. Bu öneri de aynı kontrolden geçer.

Durum geçişleri sınırlıdır:

| Mevcut durum | Geçilebilecek durumlar |
|---|---|
| Bekliyor | Onaylandı, Reddedildi, İptal Edildi |
| Onaylandı | Tamamlandı, İptal Edildi |

Diğer geçişler reddedilir. Tamamlanan, reddedilen ve iptal edilen randevular kapanmış sayılır.

## Projeye Özgü Özellikler

- **Aşı şablonları ve otomatik sonraki doz.** Admin, tür bazında aşı şablonları tanımlar (örn. Kedi için Karma Aşı, her 365 günde bir). Aşı kaydında şablon seçilince sonraki doz tarihi formda kendiliğinden önerilir. Boş bırakılırsa sunucu tarafında şablonun tekrar aralığından hesaplanır. Şablonda olmayan bir aşı için ad elle de girilebilir.
- **Aşı durum etiketleri.** Her aşı kaydı bugüne göre etiketlenir:
  - **Gecikmiş:** sonraki doz tarihi geçmiş;
  - **Yaklaşıyor:** 30 gün içinde;
  - **Güncel**;
  - **Tek doz:** sonraki doz yok;
  - **Yenilendi:** aynı aşının daha yeni bir dozu yapılmış, eski kayıt artık uyarı üretmez.

  Bu hesap `AsiTakvimi.Hesapla` adlı saf bir fonksiyondadır. Hayvan detay sayfası, REST API ve MCP aynı fonksiyonu kullanır.
- **Hekim izin günleri.** Admin, hekime tarih aralığı olarak izin girer. İzinli günde o hekime randevu alınamaz ve boş saat önerilerinde o hekim görünmez.
- **Randevu durum geçmişi.** Her durum değişikliği (oluşturma, onay, red, iptal, tamamlama) kim tarafından ve ne zaman yapıldığıyla `RandevuDurumGecmisi` tablosuna yazılır. Randevu detay sayfasında zaman çizelgesi olarak görünür. Red nedeni hayvan sahibine gösterilir.
- **Kilo grafiği.** Hekim muayene notunda kilo girerse hem hayvanın kilosu güncellenir hem de bir kilo ölçümü kaydedilir. Hayvan detay sayfasında kilonun zamana göre değişimi Chart.js ile çizilir.
- **Takvim dosyası (.ics).** Onaylanmış randevu, telefona veya bilgisayar takvimine eklenebilecek bir `.ics` dosyası olarak indirilebilir. Saatler UTC'ye çevrilerek yazılır, böylece her takvim uygulamasında doğru saatte görünür.
- **Randevu anındaki ücret ve süre.** Randevu oluşturulurken hizmetin o anki ücreti ve süresi randevuya kopyalanır. Admin hizmet fiyatını sonradan değiştirse de geçmiş randevular ve ciro raporu değişmez.
- **Admin randevu yönetimi.**
  - Randevular tarih aralığı, durum ve hekime göre LINQ ile süzülebilir.
  - Randevu başka bir saate veya hekime taşınabilir. Taşıma da aynı uygunluk kontrolünden geçer; randevu kendi eski saatiyle çakışmış sayılmaz.
- **Türkçe doğrulama mesajları.**
  - İstemci ve sunucu tarafında bütün doğrulama mesajları Türkçedir. Identity hataları ("Şifre en az bir rakam içermelidir"), model binding mesajları ve MVC'nin int, tarih, saat gibi alanlara kendiliğinden eklediği zorunluluk mesajları da buna dahildir.
  - "Gelecek tarih olamaz" kuralı (`GelecekTarihOlamazAttribute`) hem sunucuda hem tarayıcıda çalışan özel bir doğrulama özniteliğidir.
- **Birim testleri.** Randevu kuralları ve aşı takvimi 22 xUnit testiyle doğrulanır (ayrıntı aşağıda).

## Ekran Görüntüleri

Görüntüler `docs/ekran-goruntuleri/` klasöründedir.

| | |
|---|---|
| Ana sayfa | ![Ana sayfa](docs/ekran-goruntuleri/01-ana-sayfa.png) |
| Üye olma | ![Üye ol](docs/ekran-goruntuleri/02-uye-ol.png) |
| Giriş | ![Giriş](docs/ekran-goruntuleri/03-giris.png) |
| Hayvanlarım | ![Hayvanlarım](docs/ekran-goruntuleri/04-hayvanlarim.png) |
| Hayvan detayı: aşı tablosu, kilo grafiği, randevu geçmişi | ![Hayvan detayı](docs/ekran-goruntuleri/05-hayvan-detay.png) |
| Aşı kaydı formu (şablon ve önerilen sonraki doz) | ![Aşı formu](docs/ekran-goruntuleri/06-asi-formu.png) |
| Randevu alma formu (boş saat önerileri) | ![Randevu al](docs/ekran-goruntuleri/07-randevu-al.png) |
| Çakışma uyarısı | ![Çakışma](docs/ekran-goruntuleri/08-randevu-cakisma.png) |
| Randevu detayı ve durum geçmişi | ![Randevu detayı](docs/ekran-goruntuleri/09-randevu-detay.png) |
| Hekim paneli (onay / red) | ![Hekim paneli](docs/ekran-goruntuleri/10-hekim-paneli.png) |
| Muayene notu | ![Muayene notu](docs/ekran-goruntuleri/11-muayene-notu.png) |
| Admin paneli | ![Admin paneli](docs/ekran-goruntuleri/12-admin-panel.png) |
| Admin: randevu listesi ve filtreler | ![Admin randevular](docs/ekran-goruntuleri/13-admin-randevular.png) |
| Admin: veteriner detayı (müsaitlik ve izin) | ![Veteriner detayı](docs/ekran-goruntuleri/14-admin-veteriner.png) |
| Başka üyenin kaydına erişim denemesi (404) | ![404](docs/ekran-goruntuleri/15-yetkisiz-404.png) |
| Erişim anahtarları sayfası | ![Erişim anahtarları](docs/ekran-goruntuleri/16-erisim-anahtarlari.png) |
| REST API isteği ve cevabı | ![API örneği](docs/ekran-goruntuleri/api-ornek.png) |
| MCP Inspector: araç listesi | ![MCP araçları](docs/ekran-goruntuleri/mcp-inspector-araclar.png) |
| MCP Inspector: `asi_durumu` çağrısı | ![asi_durumu](docs/ekran-goruntuleri/mcp-inspector-asi-durumu.png) |
| MCP Inspector: `randevu_talep_et` çağrısı | ![randevu_talep_et](docs/ekran-goruntuleri/mcp-inspector-randevu-talep.png) |

## REST API

API controller'ları `Controllers/Api` klasöründedir:

- Entity değil, `Dtos/ApiDtolari.cs` içindeki DTO'ları döndürürler.
- İş kurallarını MVC ve MCP ile aynı servislerden çağırırlar.
- Hata durumunda standart **ProblemDetails** (RFC 9110) gövdesi döner; başlıklar ve mesajlar Türkçedir.

**Kimlik doğrulama.** Giriş gerektiren uçlar iki yolu kabul eder:

- **Tarayıcı çerezi:** sitede giriş yapılmışsa;
- **Erişim anahtarı:** `Authorization: Bearer vk_...` başlığıyla. Anahtar nasıl alınır, [MCP bölümünde](#erişim-anahtarı-alma) anlatılıyor.

Giriş yoksa API, giriş sayfasına yönlendirmez; doğrudan **401** döner. Yetki yoksa **403** döner.

Development ortamında OpenAPI belgesi http://localhost:5204/openapi/v1.json adresinde yayımlanır. Örnek isteklerin hepsi [`VetKlinik/VetKlinik.http`](VetKlinik/VetKlinik.http) dosyasındadır; Visual Studio veya VS Code REST Client ile çalıştırılabilir.

### Uçlar

| Yöntem | Yol | Yetki | Açıklama | Dönen kodlar |
|---|---|---|---|---|
| GET | `/api/hizmetler` | Herkes | Aktif hizmetler (süre, ücret) | 200 |
| GET | `/api/hizmetler/{id}` | Herkes | Tek hizmet | 200, 404 |
| GET | `/api/veterinerler` | Herkes | Tüm hekimler, uzmanlık ve verdiği hizmetlerle. Filtreler: `?hizmetId=3`, `?uzmanlik=cerrahi` | 200 |
| GET | `/api/veterinerler/uygun?hizmetId=1&tarih=2026-12-14` | Herkes | Seçilen gün ve hizmet için boş saati olan hekimler ve saatleri | 200, 400 (tarih yok), 404 (hizmet yok) |
| GET | `/api/hayvanlar` | Giriş | Kullanıcının görebildiği hayvanlar | 200, 401 |
| GET | `/api/hayvanlar/{id}/asilar` | Giriş | Aşı geçmişi ve yaklaşan aşılar (durum, kalan gün) | 200, 401, 404 |
| GET | `/api/randevular?durum=Bekliyor` | Giriş | Kullanıcının görebildiği randevular, isteğe bağlı durum filtresi | 200, 401 |
| GET | `/api/randevular/{id}` | Giriş | Tek randevu | 200, 401, 404 |
| POST | `/api/randevular` | Giriş | "Bekliyor" durumunda randevu oluşturur | 201, 400, 401 |
| GET | `/api/raporlar/hizmet-ciro?baslangic=&bitis=` | Admin | Hizmet türüne göre randevu sayısı, tamamlanan sayısı ve ciro | 200, 400, 401, 403 |

Başka kullanıcının hayvanı veya randevusu için de **404** döner; kaydın var olup olmadığı belli edilmez.

### Örnek istekler ve cevaplar

Aşağıdaki cevaplar uygulama temiz veritabanıyla çalıştırılarak alınmıştır. Aşı tarihleri ve kalan gün sayıları, örnek veriler uygulamanın ilk açıldığı güne göre oluşturulduğu için sizde farklı çıkar.

**Bir hizmeti veren hekimler** (`hizmetId=3` Kısırlaştırma; yalnızca cerrah hekim verir):

```http
GET /api/veterinerler?hizmetId=3
```

```json
[
  {
    "id": 2,
    "adSoyad": "Dr. Vet. Hek. Mehmet Demir",
    "unvan": "Dr. Vet. Hek.",
    "biyografi": "Yumuşak doku cerrahisi ve egzotik hayvanlar.",
    "uzmanliklar": ["Cerrahi", "Egzotik Hayvan"],
    "hizmetler": ["Diş Temizliği", "Genel Muayene", "Kısırlaştırma"]
  }
]
```

**Belirli bir tarihte, seçilen hizmet için uygun hekimler** (saat listesi kısaltıldı):

```http
GET /api/veterinerler/uygun?hizmetId=1&tarih=2026-12-14
```

```json
{
  "hizmetId": 1,
  "hizmetAdi": "Genel Muayene",
  "sureDakika": 30,
  "tarih": "2026-12-14",
  "hekimler": [
    {
      "veterinerId": 1,
      "veterinerAdi": "Vet. Hek. Ayşe Yılmaz",
      "bosSaatler": ["09:00", "09:15", "09:30", "09:45", "..."]
    }
  ]
}
```

**Bir evcil hayvanın aşı geçmişi ve yaklaşan aşıları** (üye girişiyle; `gecmis` listesi kısaltıldı):

```http
GET /api/hayvanlar/1/asilar
Authorization: Bearer vk_...
```

```json
{
  "hayvanId": 1,
  "hayvanAdi": "Pamuk",
  "yaklasan": [
    {
      "id": 2,
      "asiAdi": "Karma Aşı",
      "yapilmaTarihi": "2025-10-07",
      "sonrakiDozTarihi": "2026-10-07",
      "durum": "Gecikmis",
      "kalanGun": -61,
      "aciklama": "61 gün gecikti"
    },
    {
      "id": 1,
      "asiAdi": "Kuduz",
      "yapilmaTarihi": "2025-12-27",
      "sonrakiDozTarihi": "2026-12-27",
      "durum": "Yaklasiyor",
      "kalanGun": 20,
      "aciklama": "20 gün kaldı"
    }
  ],
  "gecmis": [ ... ]
}
```

Olmayan ya da başkasına ait bir hayvan için:

```json
HTTP/1.1 404 Not Found

{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.5",
  "title": "Kayıt bulunamadı",
  "status": 404
}
```

**Randevu oluşturma:**

```http
POST /api/randevular
Content-Type: application/json
Authorization: Bearer vk_...

{
  "evcilHayvanId": 1,
  "hizmetId": 1,
  "veterinerId": 1,
  "baslangic": "2026-12-14T10:00:00",
  "sahipNotu": "api"
}
```

```json
HTTP/1.1 201 Created
Location: http://localhost:5204/api/randevular/3

{
  "id": 3,
  "evcilHayvanId": 1,
  "hayvanAdi": "Pamuk",
  "hizmetId": 1,
  "hizmetAdi": "Genel Muayene",
  "veterinerId": 1,
  "veterinerAdi": "Vet. Hek. Ayşe Yılmaz",
  "baslangic": "2026-12-14T10:00:00",
  "bitis": "2026-12-14T10:30:00",
  "sureDakika": 30,
  "ucret": 750,
  "durum": "Onay bekliyor",
  "sahipNotu": "api",
  "redNedeni": null
}
```

Aynı hekime 10:15 için ikinci bir istek gönderilirse (30 dakikalık muayene 10:00-10:30 randevusuyla çakışır):

```json
HTTP/1.1 400 Bad Request

{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Randevu oluşturulamadı",
  "status": 400,
  "detail": "Hekimin 10:00-10:30 arasında başka bir randevusu var."
}
```

Zorunlu alanlar eksikse alan bazında hata döner:

```json
HTTP/1.1 400 Bad Request

{
  "type": "https://tools.ietf.org/html/rfc9110#section-15.5.1",
  "title": "Gönderilen bilgilerde hata var.",
  "status": 400,
  "errors": {
    "HizmetId": ["HizmetId zorunludur."],
    "Baslangic": ["Baslangic zorunludur (örn. 2026-12-10T10:00)."],
    "VeterinerId": ["VeterinerId zorunludur."]
  }
}
```

**Hizmet türüne göre randevu sayısı ve ciro** (admin; ciro yalnızca tamamlanan randevulardan, randevu anındaki ücretle hesaplanır):

```http
GET /api/raporlar/hizmet-ciro
```

```json
{
  "baslangic": null,
  "bitis": null,
  "toplamCiro": 750,
  "hizmetler": [
    { "hizmetId": 1, "hizmetAdi": "Genel Muayene", "randevuSayisi": 2, "tamamlananSayisi": 1, "ciro": 750 },
    { "hizmetId": 2, "hizmetAdi": "Aşı Uygulaması", "randevuSayisi": 1, "tamamlananSayisi": 0, "ciro": 0 }
  ]
}
```

Rapor uçları için:

- Üye ile çağrılırsa **403** döner.
- Girişsiz çağrılırsa **401** döner.
- `bitis` tarihi `baslangic`'tan önceyse **400** döner.

## MCP Sunucusu

[Model Context Protocol](https://modelcontextprotocol.io), bir yapay zekâ asistanının dış uygulamalardaki işlevleri "araç" olarak çağırmasını sağlayan açık bir protokoldür. Bu projede resmî C# SDK'sı (`ModelContextProtocol.AspNetCore` 2.4.1) kullanılmıştır. Sunucu, uygulamanın içinde **`/mcp`** adresinde Streamable HTTP olarak çalışır; ayrı bir program kurmak gerekmez.

- **Kod.** Araçlar `Mcp/VetKlinikAraclari.cs` dosyasındadır. Her araç, MVC sayfalarının ve REST API'nin kullandığı servisleri çağırır; iş kuralı yeniden yazılmamıştır.
- **Yetkilendirme.** `/mcp` ucu yetkilendirmeyle korunur. Anahtarsız veya geçersiz anahtarlı istek **401** alır.
- **Veri sınırı.** Araçlar yalnızca anahtarın sahibi olan kullanıcının görebildiği veriyi döndürür; MVC'deki 404 kuralı burada da geçerlidir.
- **Hatalar.** Bir iş kuralı ihlalinde araç, web formundaki mesajın aynısını hata olarak döndürür. Asistan bu mesajı kullanıcıya açıklayabilir veya başka bir saat önerebilir.

### Erişim anahtarı alma

MCP istemcileri tarayıcı çereziyle giriş yapamaz. Bu yüzden her kullanıcı kendi adına çalışan bir anahtar üretir:

1. Siteye giriş yapın (örn. `uye@vetklinik.test` / `Uye12345`).
2. Sağ üstteki kullanıcı menüsünden **Erişim Anahtarlarım** sayfasını açın.
3. Anahtara bir ad verip (örn. "Inspector") **Oluştur**'a basın.
4. `vk_` ile başlayan anahtarı kopyalayın. **Anahtar yalnızca bir kez gösterilir.** Veritabanında düz metni değil SHA-256 özeti saklandığı için sonradan tekrar gösterilemez.

Bir kullanıcının aynı anda en fazla 5 etkin anahtarı olabilir. Gerektiğinde aynı sayfadan iptal edilebilir; iptal edilen anahtarla yapılan istek 401 alır. Anahtar, sahibinin rolüyle ve yetkileriyle çalışır. Aynı anahtar REST API'de de kullanılabilir.

### Araçlar

| Araç | Ne yapar | Parametreler | Türü |
|---|---|---|---|
| `hayvanlarimi_listele` | Kullanıcının evcil hayvanlarını listeler | — | Okuma |
| `asi_durumu` | Hayvanın aşı geçmişi ve yaklaşan aşıları (Gecikmiş / Yaklaşıyor / Güncel, kalan gün) | `hayvanAdi` | Okuma |
| `klinik_hizmetleri` | Aktif hizmetler, süre ve ücretleriyle (`hizmetId` buradan alınır) | — | Okuma |
| `bos_randevu_saatleri` | Seçilen gün ve hizmet için boş saati olan hekimler ve saatleri | `hizmetId`, `tarih` (yyyy-MM-dd) | Okuma |
| `randevu_talep_et` | "Bekliyor" durumunda randevu oluşturur; uygun değilse nedenini söyler | `hayvanAdi`, `hizmetId`, `veterinerId`, `baslangic` (yyyy-MM-dd HH:mm), `not` (isteğe bağlı) | **Veri yazar** |
| `randevularimi_getir` | Kullanıcının randevuları ve durumları | `sadeceYaklasan` (varsayılan true) | Okuma |

Hayvan adı büyük/küçük harfe duyarsız aranır ("pamuk" da olur). Kullanıcının aynı adda iki hayvanı varsa araç tahmin yürütmez; hangisi olduğunu sorması için asistana bilgi verir.

### Örnek çağrılar

`asi_durumu` → `{ "hayvanAdi": "Pamuk" }`. Cevap, REST API'deki aşı ucuyla aynı yapıdadır. Örnek veride Pamuk'un Karma Aşı'sı gecikmiş, Kuduz aşısı yaklaşıyor görünür:

```json
{
  "hayvanId": 1,
  "hayvanAdi": "Pamuk",
  "yaklasan": [
    { "id": 2, "asiAdi": "Karma Aşı", "sonrakiDozTarihi": "2026-10-07", "durum": "Gecikmis", "kalanGun": -61, "aciklama": "61 gün gecikti", ... },
    { "id": 1, "asiAdi": "Kuduz", "sonrakiDozTarihi": "2026-12-27", "durum": "Yaklasiyor", "kalanGun": 20, "aciklama": "20 gün kaldı", ... }
  ],
  "gecmis": [ ... ]
}
```

`randevu_talep_et` → `{ "hayvanAdi": "Pamuk", "hizmetId": 1, "veterinerId": 1, "baslangic": "2026-12-14 11:00" }`. Saat boşsa randevu oluşur ve `"durum": "Onay bekliyor"` ile döner. Saat doluysa araç hata döndürür:

```
Randevu oluşturulamadı: Hekimin 10:00-10:30 arasında başka bir randevusu var.
```

Bu, web formunun ve REST API'nin verdiği mesajın aynısıdır, çünkü üçü de aynı `RandevuService.OlusturAsync` metodunu çağırır.

### MCP Inspector ile bağlanma

[MCP Inspector](https://github.com/modelcontextprotocol/inspector), MCP sunucularını denemek için resmî bir test aracıdır ve ücretli bir yapay zekâ aboneliği gerektirmez. Node.js 18 veya üstü gerekir.

1. Uygulamayı çalıştırın (`dotnet run`, http://localhost:5204).
2. Yukarıdaki adımlarla bir erişim anahtarı alın.
3. Ayrı bir terminalde Inspector'ı başlatın:
   ```powershell
   npx @modelcontextprotocol/inspector
   ```
   Tarayıcıda Inspector arayüzü açılır.
4. Sol panelde:
   - **Transport Type:** `Streamable HTTP`
   - **URL:** `http://localhost:5204/mcp`
   - **Authentication** bölümünde başlık adı `Authorization`, değeri `Bearer vk_...` (Inspector sürümüne göre bu alan "Bearer Token" ya da "Custom Headers" olarak görünebilir).
5. **Connect**'e basın, ardından **Tools → List Tools**. Altı araç listelenir.
6. `asi_durumu` aracını seçip `hayvanAdi` alanına `Pamuk` yazın ve **Run Tool**'a basın.

### Claude Desktop yapılandırması (isteğe bağlı)

Claude Desktop yerel yapılandırma dosyasında uzak HTTP sunucularına doğrudan başlık eklenemediği için [`mcp-remote`](https://www.npmjs.com/package/mcp-remote) köprüsü kullanılabilir. `claude_desktop_config.json` örneği:

```json
{
  "mcpServers": {
    "vetklinik": {
      "command": "npx",
      "args": ["mcp-remote", "http://localhost:5204/mcp", "--header", "Authorization:${VETKLINIK_ANAHTAR}"],
      "env": { "VETKLINIK_ANAHTAR": "Bearer vk_..." }
    }
  }
}
```

Bu yapılandırma projenin testlerinde kullanılmadı; MCP araçları MCP Inspector ile doğrulandı.

## Birim Testleri

`VetKlinik.Tests` projesinde 22 xUnit testi vardır. Testler, her test için yeni açılan bellek içi bir SQLite veritabanında servis katmanını doğrudan çalıştırır.

```powershell
dotnet test
```

| Dosya | Test sayısı | Doğrulananlar |
|---|---|---|
| `RandevuServiceTestleri.cs` | 19 | Aşağıdaki gruplara bakın. |
| `AsiTakvimiVeTakvimTestleri.cs` | 3 | Aşı durumunun kalan güne göre belirlenmesi (Gecikmiş / Yaklaşıyor / Güncel / Tek doz); aynı aşının yeni dozu yapılınca eskisinin "Yenilendi" sayılması (büyük/küçük harf duyarsız); `.ics` dosyasında İstanbul saatinin UTC'ye doğru çevrilmesi |

`RandevuServiceTestleri.cs` içindeki 19 test şu konuları doğrular:

- **Randevu oluşturma:**
  - uygun saatte randevunun "Bekliyor" durumunda oluşması;
  - öğle arasına taşan, çakışan veya izinli güne düşen randevunun reddedilmesi;
  - bitişik randevuların çakışmaması;
  - reddedilen randevunun saati boşaltması;
  - boş saat listesinin dolu saatleri ve öğle arasına taşanları içermemesi.
- **Yetki:**
  - başkasının hayvanına randevu alınamaması (ve bilgi sızdırılmaması);
  - üyenin yalnızca kendi randevularını görmesi;
  - başkasının randevusunu iptal denemesinde "bulunamadı" dönmesi;
  - hayvan sahibinin randevu onaylayamaması.
- **Düzenleme (taşıma):**
  - yalnızca adminin yapabilmesi;
  - randevunun kendi eski saatini dolu saymaması;
  - başka randevuyla çakışırsa reddedilmesi.
- **Muayene notu:**
  - notun onaylı randevuyu tamamlaması ve kilo ölçümü eklemesi;
  - başka hekimin ve hayvan sahibinin not girememesi;
  - saati gelmemiş randevuya not girilememesi.
- **Silme:** yalnızca reddedilmiş veya iptal edilmiş randevuların silinebilmesi.

## Bilinen Sınırlar

- **Eş zamanlı randevu isteği.** Çakışma kontrolü uygulama katmanında yapılır. Aynı saate aynı anda (aynı saniyede) iki istek gelirse ikisi de kontrolden geçip kaydedilebilir. Gerçek bir sistemde bunun için veritabanı düzeyinde bir kısıt, satır kilidi ya da serileştirilmiş işlem gerekir.
- **Yarım gün izin yok.** Hekim izinleri tam gün olarak girilir; "öğleden sonra izinli" gibi saat aralıklı izin tanımlanamaz. Bunun yerine o günün müsaitliği düzenlenebilir.
- **E-posta yok.** Uygulama e-posta göndermez. Bu yüzden şifre sıfırlama, e-posta doğrulama ve randevu bildirimi yoktur.
- **Tek klinik.** Ödevin izin verdiği şekilde tek bir klinik üzerinde çalışılmıştır.
- **Saat dilimi.** Uygulama sunucunun yerel saatini (Türkiye) kullanır. Yalnızca `.ics` dosyasındaki saatler UTC'ye çevrilir.
