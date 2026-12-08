using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

// Bearer erişim anahtarını doğrulayıp kullanıcıyı rolleriyle oturum açmış sayan şema
public class ErisimAnahtariHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Sema = "ErisimAnahtari";

    // Anahtar servisi ve kullanıcı yöneticisi
    private readonly IErisimAnahtariService _anahtarlar;
    private readonly UserManager<ApplicationUser> _userManager;

    public ErisimAnahtariHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
        UrlEncoder encoder, IErisimAnahtariService anahtarlar, UserManager<ApplicationUser> userManager)
        : base(options, logger, encoder)
    {
        _anahtarlar = anahtarlar;
        _userManager = userManager;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Başlıktaki anahtarı alıp doğruluyoruz
        var baslik = Request.Headers.Authorization.ToString();
        if (!baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();   // başlık yoksa bu şema karar vermez

        var kullaniciId = await _anahtarlar.DogrulaAsync(baslik["Bearer ".Length..].Trim());
        if (kullaniciId is null)
            return AuthenticateResult.Fail("Geçersiz veya iptal edilmiş erişim anahtarı.");

        var kullanici = await _userManager.FindByIdAsync(kullaniciId);
        if (kullanici is null)
            return AuthenticateResult.Fail("Kullanıcı bulunamadı.");

        // Kullanıcı id'si ve adıyla claim listesi
        var talepler = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, kullanici.Id),
            new(ClaimTypes.Name, kullanici.UserName ?? kullanici.Id)
        };
        // Roller her istekte veritabanından okunuyor, değişiklik hemen yansısın
        foreach (var rol in await _userManager.GetRolesAsync(kullanici))
            talepler.Add(new Claim(ClaimTypes.Role, rol));

        var kimlik = new ClaimsIdentity(talepler, Sema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(kimlik), Sema));
    }

    // Yetkisiz istekte 401 ve Bearer başlığı dönüyoruz
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
