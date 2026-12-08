using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using VetKlinik.Models.Entities;

namespace VetKlinik.Services;

// "ErisimAnahtari" kimlik doğrulama şeması.
// İstekteki "Authorization: Bearer vk_..." başlığını okur, anahtarı doğrular ve
// kullanıcının id'si ve rolleriyle bir ClaimsPrincipal üretir. Böylece MCP araçları ve API'de
// User.IslemYapanOlarak() çerezle giriş yapmış kullanıcıdaki gibi çalışır.
public class ErisimAnahtariHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string Sema = "ErisimAnahtari";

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
        var baslik = Request.Headers.Authorization.ToString();
        if (!baslik.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return AuthenticateResult.NoResult();   // başlık yoksa bu şema karar vermez

        var kullaniciId = await _anahtarlar.DogrulaAsync(baslik["Bearer ".Length..].Trim());
        if (kullaniciId is null)
            return AuthenticateResult.Fail("Geçersiz veya iptal edilmiş erişim anahtarı.");

        var kullanici = await _userManager.FindByIdAsync(kullaniciId);
        if (kullanici is null)
            return AuthenticateResult.Fail("Kullanıcı bulunamadı.");

        var talepler = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, kullanici.Id),
            new(ClaimTypes.Name, kullanici.UserName ?? kullanici.Id)
        };
        // Roller her istekte veritabanından okunur: admin bir rolü kaldırırsa anahtar hemen etkilenir
        foreach (var rol in await _userManager.GetRolesAsync(kullanici))
            talepler.Add(new Claim(ClaimTypes.Role, rol));

        var kimlik = new ClaimsIdentity(talepler, Sema);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(kimlik), Sema));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
