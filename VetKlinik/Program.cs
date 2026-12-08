using System.Globalization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
using VetKlinik.Mcp;
using VetKlinik.Models.Entities;
using VetKlinik.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        // E-posta gönderici olmadığı için hesap onayı istenmiyor
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;

        // Kayıt olan kullanıcılar için şifre kuralı.
        // Admin hesabı bu kurala takılmaz, çünkü şifresi tohumlama sırasında doğrudan atanır.
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    // "Passwords must have at least one digit" gibi mesajlar yerine Türkçeleri
    .AddErrorDescriber<TurkceIdentityHatalari>();

// /api altındaki isteklerde giriş sayfasına yönlendirme (302) yerine doğru HTTP kodu dönsün:
// oturum yoksa 401, yetki yoksa 403. Tarayıcı sayfalarında eski davranış (yönlendirme) sürer.
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Events.OnRedirectToLogin = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
    options.Events.OnRedirectToAccessDenied = context =>
    {
        if (context.Request.Path.StartsWithSegments("/api"))
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
        else
            context.Response.Redirect(context.RedirectUri);
        return Task.CompletedTask;
    };
});

// MCP istemcileri ve API araçları için ikinci kimlik doğrulama şeması: "Authorization: Bearer vk_..."
// Varsayılan şema Identity'nin çerezi olarak kalır; bu şema sadece açıkça istendiği yerde kullanılır.
builder.Services.AddScoped<IErisimAnahtariService, ErisimAnahtariService>();
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ErisimAnahtariHandler>(ErisimAnahtariHandler.Sema, null);

builder.Services.AddAuthorization(options =>
{
    // /mcp ucu sadece erişim anahtarıyla açılır (tarayıcı çereziyle değil)
    options.AddPolicy("McpErisimi", policy => policy
        .AddAuthenticationSchemes(ErisimAnahtariHandler.Sema)
        .RequireAuthenticatedUser());
});

builder.Services.AddScoped<IRandevuService, RandevuService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();

// MCP sunucusu (ModelContextProtocol.AspNetCore). Araçlar HttpContext'teki kullanıcıyı okur.
// Stateless: her istek kendi HttpContext'iyle (ve kendi kullanıcısıyla) bağımsız işlenir, oturum tutulmaz.
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<VetKlinikAraclari>();

// .NET 10'un yerleşik OpenAPI belgesi: /openapi/v1.json (sadece geliştirme ortamında yayınlanır)
builder.Services.AddOpenApi();
builder.Services.AddControllersWithViews(options =>
{
    // Model binding'in kendi ürettiği İngilizce mesajlar ("The value 'abc' is not valid for Kilo.").
    // ValueMustBeANumber istemci tarafında da kullanılır (data-val-number).
    var m = options.ModelBindingMessageProvider;
    // Parametre alan adı değil, girilen değerdir (boş gönderimde ""). Alan adlı sürümü
    // her özellik için TurkceZorunluMesajSaglayici kurar; bu yalnızca yedek mesajdır.
    m.SetValueMustNotBeNullAccessor(_ => "Bu alan boş bırakılamaz.");
    m.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}' değeri {alan} için geçerli değil.");
    m.SetNonPropertyAttemptedValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
    m.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için girilen değer geçerli değil.");
    m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Girilen değer geçerli değil.");
    m.SetValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
    m.SetValueMustBeANumberAccessor(alan => $"{alan} bir sayı olmalıdır.");
    m.SetNonPropertyValueMustBeANumberAccessor(() => "Bu alan bir sayı olmalıdır.");
    m.SetMissingBindRequiredValueAccessor(alan => $"{alan} alanı için değer girilmedi.");
    m.SetMissingKeyOrValueAccessor(() => "Değer girilmesi zorunludur.");
    m.SetMissingRequestBodyRequiredValueAccessor(() => "İstek gövdesi boş olamaz.");

    // Örtük [Required] (int, enum, DateOnly, TimeOnly...), mesajsız [Required] ve boş gönderilen
    // değer tipli alanlar için alan adlı Türkçe mesaj. Ayrıntı sınıfın açıklamasında.
    options.ModelMetadataDetailsProviders.Add(new VetKlinik.Models.TurkceZorunluMesajSaglayici());
});

// Bozuk JSON gönderilince ayrıştırıcının İngilizce iç mesajı ("'b' is an invalid start...")
// istemciye gösterilmez; yerine model binding'in Türkçe mesajı kullanılır.
builder.Services.Configure<JsonOptions>(options => options.AllowInputFormatterExceptionMessages = false);

// REST API hata cevaplarındaki (ProblemDetails) İngilizce başlıklar
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // NotFound(), Unauthorized() gibi gövdesiz cevaplara eklenen başlıklar
    var basliklar = new Dictionary<int, string>
    {
        [400] = "Geçersiz istek",
        [401] = "Giriş yapılmamış",
        [403] = "Bu işlem için yetkiniz yok",
        [404] = "Kayıt bulunamadı",
        [405] = "Bu yöntem desteklenmiyor",
        [406] = "İstenen biçim desteklenmiyor",
        [409] = "Kayıt çakışması",
        [415] = "Gönderilen içerik türü desteklenmiyor",
        [422] = "İşlenemeyen istek",
        [500] = "Sunucu hatası"
    };
    foreach (var (kod, baslik) in basliklar)
        if (options.ClientErrorMapping.TryGetValue(kod, out var bilgi))
            bilgi.Title = baslik;

    // [ApiController]'ın doğrulama hatasında döndürdüğü 400 cevabı: alan mesajları zaten Türkçe,
    // yalnızca "One or more validation errors occurred." başlığını değiştiriyoruz.
    var varsayilan = options.InvalidModelStateResponseFactory;
    options.InvalidModelStateResponseFactory = context =>
    {
        var sonuc = varsayilan(context);
        if (sonuc is ObjectResult { Value: ValidationProblemDetails ayrinti })
        {
            ayrinti.Title = "Gönderilen bilgilerde hata var.";

            // JSON okunamadığında hata mesajsız (yalnızca exception) kaydedilir ve framework
            // "The input was not valid." yazar. Mesajsız hatalara Türkçe açıklama veriyoruz.
            foreach (var (alan, kayit) in context.ModelState)
            {
                if (kayit.Errors.Count == 0 || !ayrinti.Errors.ContainsKey(alan))
                    continue;
                ayrinti.Errors[alan] = kayit.Errors
                    .Select(h => string.IsNullOrEmpty(h.ErrorMessage)
                        ? "Gönderilen değer okunamadı. JSON biçimini ve alan türlerini kontrol edin."
                        : h.ErrorMessage)
                    .ToArray();
            }
        }
        return sonuc;
    };
});

var app = builder.Build();

// Veritabanını güncelle ve başlangıç verilerini ekle
using (var scope = app.Services.CreateScope())
{
    await VeriTohumlayici.TohumlaAsync(scope.ServiceProvider);
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
    app.MapOpenApi();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// 404, 403 gibi gövdesiz cevaplarda Türkçe hata sayfası gösterilir (HataController).
// API ve MCP istemcileri HTML değil, durum kodunu beklediği için onlar hariç tutulur.
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.StartsWithSegments("/mcp"),
    dal => dal.UseStatusCodePagesWithReExecute("/Hata/{0}"));

app.UseHttpsRedirection();
// Çalışırken yüklenen dosyalar (hayvan fotoğrafları) için gerekli.
// MapStaticAssets sadece derleme anında var olan dosyaları sunar.
app.UseStaticFiles();

// Uygulamanın dili bilgisayarın ayarına bağlı kalmasın: sayı, tarih ve para birimi Türkçe biçimde
var turkce = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(turkce),
    SupportedCultures = new[] { turkce },
    SupportedUICultures = new[] { turkce }
});

app.UseRouting();

// Önce kim olduğu (authentication), sonra neye yetkisi olduğu (authorization)
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Area rotası varsayılan rotadan önce gelmeli: /Admin/Hizmetler -> Admin area'sı, Hizmetler controller'ı
app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=Panel}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages()
   .WithStaticAssets();

// MCP ucu: http://localhost:5204/mcp  (Streamable HTTP). Anahtarsız istek 401 alır.
app.MapMcp("/mcp").RequireAuthorization("McpErisimi");

app.Run();