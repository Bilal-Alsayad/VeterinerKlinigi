using Microsoft.AspNetCore.Identity;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Infrastructure;

// Identity ayarları tek yerde: hem uygulama hem testler aynı kurulumu kullanır.
public static class KimlikKurulumu
{
    public const int EnFazlaHataliGiris = 5;
    public const int KilitDakikasi = 5;

    public static IServiceCollection AddVetKlinikKimlik(this IServiceCollection services)
    {
        // AddDefaultIdentity rolleri içermez, bu yüzden AddRoles zorunlu.
        services.AddDefaultIdentity<ApplicationUser>(o =>
        {
            o.SignIn.RequireConfirmedAccount = false;   // e-posta onayı yok
            o.Password.RequiredLength = 6;
            o.Password.RequireDigit = false;
            o.Password.RequireUppercase = false;
            o.Password.RequireLowercase = false;
            o.Password.RequireNonAlphanumeric = false;
            o.Password.RequiredUniqueChars = 1;
            o.User.RequireUniqueEmail = true;

            // Şifre tahminine karşı: art arda 5 hatalı denemede hesap 5 dakika kilitlenir.
            o.Lockout.MaxFailedAccessAttempts = EnFazlaHataliGiris;
            o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(KilitDakikasi);
        })
        .AddRoles<IdentityRole>()
        .AddErrorDescriber<TurkceIdentityHataAciklayici>()
        .AddEntityFrameworkStores<AppDbContext>()
        .AddSignInManager<KlinikSignInManager>();

        // Çıkış yapan veya pasife alınan kullanıcının açık oturumu en geç 1 dakika içinde düşer (varsayılan 30 dakika).
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

        return services;
    }
}
