using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Data;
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
    .AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.AddScoped<IRandevuService, RandevuService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();
builder.Services.AddControllersWithViews();

var app = builder.Build();

// Veritabanını güncelle ve başlangıç verilerini ekle
using (var scope = app.Services.CreateScope())
{
    await VeriTohumlayici.TohumlaAsync(scope.ServiceProvider);
}

if (app.Environment.IsDevelopment())
{
    app.UseMigrationsEndPoint();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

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

app.Run();