using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Infrastructure;

// Pasif üye ve pasif hekim (veya kliniği pasif olan hekim) giriş yapamaz, açık oturumu da düşer.
// Durum her seferinde veritabanından okunur: hesap tekrar aktif edilince ayrıca bir şey yapmak gerekmez.
public class KlinikSignInManager : SignInManager<ApplicationUser>
{
    private readonly AppDbContext _db;

    public KlinikSignInManager(UserManager<ApplicationUser> userManager, IHttpContextAccessor contextAccessor,
        IUserClaimsPrincipalFactory<ApplicationUser> claimsFactory, IOptions<IdentityOptions> optionsAccessor,
        ILogger<SignInManager<ApplicationUser>> logger, IAuthenticationSchemeProvider schemes,
        IUserConfirmation<ApplicationUser> confirmation, AppDbContext db)
        : base(userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
    {
        _db = db;
    }

    public override async Task<bool> CanSignInAsync(ApplicationUser user) =>
        await base.CanSignInAsync(user) && await HesapAcikMiAsync(user);

    // Çerez doğrulanırken periyodik olarak çağrılır; null dönerse oturum kapanır.
    public override async Task<ApplicationUser?> ValidateSecurityStampAsync(ClaimsPrincipal? principal)
    {
        var kullanici = await base.ValidateSecurityStampAsync(principal);
        return kullanici is not null && await HesapAcikMiAsync(kullanici) ? kullanici : null;
    }

    private async Task<bool> HesapAcikMiAsync(ApplicationUser kullanici) =>
        kullanici.IsActive
        && (!await UserManager.IsInRoleAsync(kullanici, Roller.Veteriner)
            || await _db.CalisanHekimler().AnyAsync(v => v.UserId == kullanici.Id));
}
