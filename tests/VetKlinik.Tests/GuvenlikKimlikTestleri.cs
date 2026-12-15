using System.Net;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using VetKlinik.Web.Areas.Identity.Pages.Account;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// Giriş, kayıt, çıkış, başlangıç verisi ve pasif hekimin oturumu.
public sealed class GuvenlikKimlikTestleri : IDisposable
{
    private readonly KimlikOrtami _o = new();

    public void Dispose() => _o.Dispose();

    // ---------- Yönetici hesabı ve başlangıç verisi ----------

    [Fact]
    public async Task Seed_YeniYonetici_SifresizOlusur_SauIleGirilemez()
    {
        await _o.SeedAsync("Production");

        var admin = await _o.Kullanicilar.FindByEmailAsync(KimlikOrtami.AdminEposta);
        Assert.NotNull(admin);
        Assert.True(await _o.Kullanicilar.IsInRoleAsync(admin, Roller.Admin));
        Assert.Null(admin.PasswordHash);
        Assert.False((await _o.Girisler.CheckPasswordSignInAsync(admin, "sau", false)).Succeeded);
    }

    [Theory]
    [InlineData("Development", null)]
    [InlineData("Production", "true")]
    public async Task Seed_DemoOrtami_YoneticininIlkSifresiSau(string ortam, string? demo)
    {
        await _o.SeedAsync(ortam, demo);

        var admin = (await _o.Kullanicilar.FindByEmailAsync(KimlikOrtami.AdminEposta))!;
        Assert.True((await _o.Girisler.CheckPasswordSignInAsync(admin, "sau", false)).Succeeded);
    }

    [Fact]
    public async Task Seed_Development_OncedenSifresizOlusanYoneticiyeDeIlkSifreVerilir()
    {
        await _o.SeedAsync("Production");

        await _o.SeedAsync("Development");

        var admin = (await _o.Kullanicilar.FindByEmailAsync(KimlikOrtami.AdminEposta))!;
        Assert.True(await _o.Kullanicilar.CheckPasswordAsync(admin, "sau"));
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task Seed_VeritabanindakiYoneticiSifresiniDegistirmez(string ortam)
    {
        await _o.SeedAsync(ortam);
        var admin = (await _o.Kullanicilar.FindByEmailAsync(KimlikOrtami.AdminEposta))!;
        admin.PasswordHash = new PasswordHasher<ApplicationUser>().HashPassword(admin, "veritabanindaki-sifre");
        await _o.Db.SaveChangesAsync();

        await _o.SeedAsync(ortam);

        Assert.True(await _o.Kullanicilar.CheckPasswordAsync(admin, "veritabanindaki-sifre"));
    }

    [Fact]
    public async Task Seed_YoneticiEpostasiBaskaHesaptaysa_DururVeRolVermez()
    {
        var uye = await _o.KullaniciEkleAsync(KimlikOrtami.AdminEposta, "uye12345");

        await Assert.ThrowsAsync<InvalidOperationException>(() => _o.SeedAsync("Production"));

        Assert.False(await _o.Kullanicilar.IsInRoleAsync(uye, Roller.Admin));
    }

    [Theory]
    [InlineData("Production", null, false)]
    [InlineData("Production", "true", true)]
    [InlineData("Development", null, true)]
    public async Task Seed_DemoVeri_SadeceDevelopmentVeyaAcikIzinle(string ortam, string? demo, bool beklenen)
    {
        await _o.SeedAsync(ortam, demo);

        Assert.Equal(beklenen, await _o.Db.Klinikler.AnyAsync());
        Assert.Equal(beklenen, await _o.Kullanicilar.FindByEmailAsync("ayse.kaya@vetklinik.com") is not null);
    }

    [Fact]
    public async Task SifreKurali_EnAzAltiKarakter()
    {
        var sonuc = await _o.Kullanicilar.CreateAsync(
            new ApplicationUser { UserName = "a@test.com", Email = "a@test.com", Ad = "A", Soyad = "B" }, "12345");

        Assert.Contains(sonuc.Errors, e => e.Code == nameof(IdentityErrorDescriber.PasswordTooShort));
    }

    // ---------- Giriş ----------

    private async Task<LoginModel> GirisDeneAsync(string eposta, string sifre)
    {
        var sayfa = _o.Sayfa<LoginModel>();
        sayfa.Input = new LoginModel.InputModel { Email = eposta, Password = sifre };
        await sayfa.OnPostAsync();
        return sayfa;
    }

    private static string Hatalar(Microsoft.AspNetCore.Mvc.RazorPages.PageModel sayfa) =>
        string.Join(" ", sayfa.ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));

    [Fact]
    public async Task Giris_BesHataliDeneme_HesabiKilitler()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "dogru123", Roller.Uye);

        for (var i = 0; i < 4; i++)
        {
            await GirisDeneAsync("uye@test.com", "yanlis");
        }
        Assert.False(await _o.Kullanicilar.IsLockedOutAsync(uye));

        await GirisDeneAsync("uye@test.com", "yanlis");
        Assert.True(await _o.Kullanicilar.IsLockedOutAsync(uye));

        // Kilit kısa süreli: 5 dakika.
        Assert.InRange(uye.LockoutEnd!.Value, DateTimeOffset.UtcNow.AddMinutes(4), DateTimeOffset.UtcNow.AddMinutes(6));
    }

    [Fact]
    public async Task Giris_KilitliHesapVeOlmayanHesap_AyniMesajiGorur()
    {
        await _o.KullaniciEkleAsync("uye@test.com", "dogru123", Roller.Uye);
        for (var i = 0; i < 5; i++)
        {
            await GirisDeneAsync("uye@test.com", "yanlis");
        }

        var kilitli = Hatalar(await GirisDeneAsync("uye@test.com", "dogru123"));
        var olmayan = Hatalar(await GirisDeneAsync("yok@test.com", "dogru123"));

        Assert.Equal(olmayan, kilitli);
        Assert.Contains("5 dakika", kilitli);
    }

    // ---------- Pasif hekim / pasif klinik ----------

    [Fact]
    public async Task PasifHekim_GirisYapamaz_AktiflesinceYapar()
    {
        var hekim = await _o.HekimEkleAsync("hekim@test.com", "hekim123");
        Assert.True((await _o.Girisler.CheckPasswordSignInAsync(hekim.User, "hekim123", false)).Succeeded);

        hekim.IsActive = false;
        await _o.Db.SaveChangesAsync();
        Assert.False((await _o.Girisler.CheckPasswordSignInAsync(hekim.User, "hekim123", false)).Succeeded);

        hekim.IsActive = true;
        await _o.Db.SaveChangesAsync();
        Assert.True((await _o.Girisler.CheckPasswordSignInAsync(hekim.User, "hekim123", false)).Succeeded);
    }

    [Fact]
    public async Task PasifKliniginHekimi_GirisYapamaz()
    {
        var hekim = await _o.HekimEkleAsync("hekim@test.com", "hekim123");
        hekim.Klinik.IsActive = false;
        await _o.Db.SaveChangesAsync();

        Assert.False((await _o.Girisler.CheckPasswordSignInAsync(hekim.User, "hekim123", false)).Succeeded);
    }

    [Fact]
    public async Task PasifHekim_AcikOturumuGecersizOlur()
    {
        var hekim = await _o.HekimEkleAsync("hekim@test.com", "hekim123");
        var oturum = await _o.Girisler.CreateUserPrincipalAsync(hekim.User);
        Assert.NotNull(await _o.Girisler.ValidateSecurityStampAsync(oturum));

        hekim.IsActive = false;
        await _o.Db.SaveChangesAsync();

        Assert.Null(await _o.Girisler.ValidateSecurityStampAsync(oturum));
    }

    [Fact]
    public async Task UyeVeAdmin_HekimKuralindanEtkilenmez()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye12345", Roller.Uye);
        var admin = await _o.KullaniciEkleAsync("admin@test.com", "admin123", Roller.Admin);

        Assert.True((await _o.Girisler.CheckPasswordSignInAsync(uye, "uye12345", false)).Succeeded);
        Assert.True((await _o.Girisler.CheckPasswordSignInAsync(admin, "admin123", false)).Succeeded);
    }

    [Fact]
    public void OturumKontrolu_EnGecBirDakikadaBir()
    {
        var ayar = _o.Servisler.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value;

        Assert.True(ayar.ValidationInterval <= TimeSpan.FromMinutes(1));
    }

    private async Task<KullaniciBaglami?> BaglamAsync(Veteriner hekim)
    {
        var erisim = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = await _o.Girisler.CreateUserPrincipalAsync(hekim.User) }
        };
        return await new KullaniciBaglamiSaglayici(erisim, _o.Db).GetirAsync();
    }

    [Fact]
    public async Task KullaniciBaglami_PasifHekimeVeyaPasifKlinigeHekimYetkisiVermez()
    {
        var hekim = await _o.HekimEkleAsync("hekim@test.com", "hekim123");
        Assert.Equal(hekim.Id, (await BaglamAsync(hekim))!.VeterinerId);

        hekim.IsActive = false;
        await _o.Db.SaveChangesAsync();
        Assert.Null((await BaglamAsync(hekim))!.VeterinerId);

        hekim.IsActive = true;
        hekim.Klinik.IsActive = false;
        await _o.Db.SaveChangesAsync();
        Assert.Null((await BaglamAsync(hekim))!.VeterinerId);
    }

    // ---------- Çıkış ve kayıt ----------

    [Fact]
    public async Task Cikis_KopyalanmisOturumuDaGecersizKilar()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye12345", Roller.Uye);
        var kopya = await _o.Girisler.CreateUserPrincipalAsync(uye);
        var sayfa = _o.Sayfa<LogoutModel>();
        sayfa.HttpContext.User = kopya;

        await sayfa.OnPostAsync("/");

        Assert.Null(await _o.Girisler.ValidateSecurityStampAsync(kopya));
    }

    [Fact]
    public async Task Kayit_KayitliEposta_HesabinVarligiAcikcaSoylenmez()
    {
        await _o.KullaniciEkleAsync("uye@test.com", "uye12345", Roller.Uye);
        var sayfa = _o.Sayfa<RegisterModel>();
        sayfa.Input = new RegisterModel.InputModel
        {
            Ad = "A", Soyad = "B", Email = "uye@test.com", Password = "uye12345", ConfirmPassword = "uye12345"
        };

        await sayfa.OnPostAsync();

        var hata = Assert.Single(sayfa.ModelState.Values.SelectMany(v => v.Errors)).ErrorMessage;
        Assert.DoesNotContain("zaten bir hesap var", hata);
        Assert.Contains("kayıt oluşturulamadı", hata);
    }

    // ---------- Hız sınırı ----------

    private static DefaultHttpContext Istek(string metot, string ip) => new()
    {
        Request = { Method = metot },
        Connection = { RemoteIpAddress = IPAddress.Parse(ip) }
    };

    [Theory]
    [InlineData("giris")]
    [InlineData("kayit")]
    public void HizSiniri_IpBasinaOnPost_GetVeBaskaIpEtkilenmez(string ad)
    {
        using var sinir = PartitionedRateLimiter.Create<HttpContext, string>(
            ad == "giris" ? HizSiniri.GirisBolumu : HizSiniri.KayitBolumu);

        for (var i = 0; i < 10; i++)
        {
            Assert.True(sinir.AttemptAcquire(Istek("POST", "10.0.0.1")).IsAcquired);
        }

        Assert.False(sinir.AttemptAcquire(Istek("POST", "10.0.0.1")).IsAcquired);
        Assert.True(sinir.AttemptAcquire(Istek("GET", "10.0.0.1")).IsAcquired);
        Assert.True(sinir.AttemptAcquire(Istek("POST", "10.0.0.2")).IsAcquired);
    }

    [Theory]
    [InlineData(typeof(LoginModel), HizSiniri.Giris)]
    [InlineData(typeof(RegisterModel), HizSiniri.Kayit)]
    public void HizSiniri_SayfalardaAcik(Type sayfa, string politika) =>
        Assert.Equal(politika, sayfa.GetCustomAttributes(typeof(EnableRateLimitingAttribute), false)
            .Cast<EnableRateLimitingAttribute>().SingleOrDefault()?.PolicyName);
}
