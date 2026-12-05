using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Mcp;

// /mcp için kimlik doğrulama: "Authorization: Bearer vk_..." başlığındaki token doğrulanır.
// Yapay zeka istemcilerinin tarayıcı çerezi olmadığı için Identity çerezi burada çalışmaz.
public class McpTokenAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SemaAdi = "McpToken";
    public const string PolitikaAdi = "Mcp";

    public McpTokenAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var baslik = Request.Headers.Authorization.ToString();
        if (string.IsNullOrEmpty(baslik))
        {
            return AuthenticateResult.NoResult();
        }

        const string onek = "Bearer ";
        if (!baslik.StartsWith(onek, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.Fail("Authorization başlığı 'Bearer <token>' biçiminde olmalı.");
        }

        var token = baslik[onek.Length..].Trim();
        var sahip = await Context.RequestServices.GetRequiredService<IMcpTokenService>().DogrulaAsync(token);
        if (sahip is null)
        {
            return AuthenticateResult.Fail("Token geçersiz veya iptal edilmiş.");
        }

        var claimler = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, sahip.UserId),
            new(ClaimTypes.Name, sahip.AdSoyad)
        };
        claimler.AddRange(sahip.Roller.Select(r => new Claim(ClaimTypes.Role, r)));

        var kimlik = new ClaimsIdentity(claimler, SemaAdi);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(kimlik), SemaAdi));
    }

    // Token yoksa ya da geçersizse: 401 ve WWW-Authenticate: Bearer
    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = StatusCodes.Status401Unauthorized;
        Response.Headers.WWWAuthenticate = "Bearer";
        return Task.CompletedTask;
    }
}
