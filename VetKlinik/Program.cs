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

// SQLite bağlantısı appsettings'ten okunuyor
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(connectionString));
builder.Services.AddDatabaseDeveloperPageExceptionFilter();

// Identity ayarları ve roller
builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
    {
        // E-posta gönderici olmadığı için hesap onayı istenmiyor
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;

        // Kayıt şifre kuralı, admin şifresi tohumlamada atandığı için buna takılmıyor
        options.Password.RequiredLength = 6;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    // Identity hata mesajlarını Türkçe veriyoruz
    .AddErrorDescriber<TurkceIdentityHatalari>();

// /api isteklerinde yönlendirme yerine 401 ve 403 dönüyoruz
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

// MCP ve API için Bearer erişim anahtarıyla çalışan ikinci kimlik doğrulama şeması
builder.Services.AddScoped<IErisimAnahtariService, ErisimAnahtariService>();
builder.Services.AddAuthentication()
    .AddScheme<AuthenticationSchemeOptions, ErisimAnahtariHandler>(ErisimAnahtariHandler.Sema, null);

builder.Services.AddAuthorization(options =>
{
    // /mcp ucu çerezle değil, sadece erişim anahtarıyla açılıyor
    options.AddPolicy("McpErisimi", policy => policy
        .AddAuthenticationSchemes(ErisimAnahtariHandler.Sema)
        .RequireAuthenticatedUser());
});

// Uygulama servisleri
builder.Services.AddScoped<IRandevuService, RandevuService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();

// Durumsuz çalışan MCP sunucusu, araçlar kullanıcıyı HttpContext'ten okuyor
builder.Services.AddHttpContextAccessor();
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    .WithTools<VetKlinikAraclari>();

// Geliştirme ortamında /openapi/v1.json belgesi yayınlanıyor
builder.Services.AddOpenApi();
builder.Services.AddControllersWithViews(options =>
{
    // Model binding'in İngilizce hata mesajlarını Türkçeleştiriyoruz
    var m = options.ModelBindingMessageProvider;
    // Bu yalnızca yedek mesaj, alan adlı sürümü TurkceZorunluMesajSaglayici veriyor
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

    // Değer tipli ve mesajsız zorunlu alanlar için alan adlı Türkçe mesaj
    options.ModelMetadataDetailsProviders.Add(new VetKlinik.Models.TurkceZorunluMesajSaglayici());
});

// Bozuk JSON'da İngilizce ayrıştırıcı mesajı istemciye gösterilmiyor
builder.Services.Configure<JsonOptions>(options => options.AllowInputFormatterExceptionMessages = false);

// REST API hata cevaplarındaki başlıkları Türkçe yapıyoruz
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    // Gövdesiz hata cevaplarına eklenen başlıklar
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

    // Doğrulama hatasında dönen 400 cevabının başlığını değiştiriyoruz
    var varsayilan = options.InvalidModelStateResponseFactory;
    options.InvalidModelStateResponseFactory = context =>
    {
        var sonuc = varsayilan(context);
        if (sonuc is ObjectResult { Value: ValidationProblemDetails ayrinti })
        {
            ayrinti.Title = "Gönderilen bilgilerde hata var.";

            // Mesajsız kalan hatalara (okunamayan JSON gibi) Türkçe açıklama yazıyoruz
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

// Veritabanını güncelleyip başlangıç verilerini ekliyoruz
using (var scope = app.Services.CreateScope())
{
    await VeriTohumlayici.TohumlaAsync(scope.ServiceProvider);
}

// Ortama göre hata sayfası ve OpenAPI ayarı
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

// API ve MCP dışındaki isteklerde 404, 403 için Türkçe hata sayfası gösteriliyor
app.UseWhen(
    context => !context.Request.Path.StartsWithSegments("/api") && !context.Request.Path.StartsWithSegments("/mcp"),
    dal => dal.UseStatusCodePagesWithReExecute("/Hata/{0}"));

app.UseHttpsRedirection();
// Sonradan yüklenen hayvan fotoğrafları için UseStaticFiles gerekiyor
app.UseStaticFiles();

// Sayı, tarih ve para birimi her bilgisayarda Türkçe biçimde görünsün
var turkce = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(turkce),
    SupportedCultures = new[] { turkce },
    SupportedUICultures = new[] { turkce }
});

app.UseRouting();

// Önce kimlik doğrulama, sonra yetkilendirme
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

// Area rotası varsayılan rotadan önce tanımlanmalı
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

// MCP ucu /mcp adresinde, anahtarsız istek 401 alıyor
app.MapMcp("/mcp").RequireAuthorization("McpErisimi");

app.Run();