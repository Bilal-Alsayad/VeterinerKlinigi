using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using VetKlinik.Web.Data;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Tests;

// Identity içeren testler için: uygulamanın kendi kimlik kurulumu (AddVetKlinikKimlik) + SQLite in-memory.
public sealed class KimlikOrtami : IDisposable
{
    public const string AdminEposta = "yonetici@test.com";

    private readonly SqliteConnection _baglanti;
    private readonly ServiceProvider _kok;
    private readonly IServiceScope _kapsam;

    public IServiceProvider Servisler => _kapsam.ServiceProvider;
    public AppDbContext Db => Servisler.GetRequiredService<AppDbContext>();
    public UserManager<ApplicationUser> Kullanicilar => Servisler.GetRequiredService<UserManager<ApplicationUser>>();
    public SignInManager<ApplicationUser> Girisler => Servisler.GetRequiredService<SignInManager<ApplicationUser>>();

    public KimlikOrtami()
    {
        _baglanti = new SqliteConnection("DataSource=:memory:");
        _baglanti.Open();

        var servisler = new ServiceCollection();
        servisler.AddLogging();
        servisler.AddHttpContextAccessor();
        servisler.AddSingleton<IWebHostEnvironment>(new SahteOrtam("Production"));
        servisler.AddDbContext<AppDbContext>(o => o.UseSqlite(_baglanti));
        servisler.AddVetKlinikKimlik();
        _kok = servisler.BuildServiceProvider();
        _kapsam = _kok.CreateScope();
        Db.Database.EnsureCreated();

        Servisler.GetRequiredService<IHttpContextAccessor>().HttpContext = new DefaultHttpContext { RequestServices = Servisler };
    }

    public async Task<ApplicationUser> KullaniciEkleAsync(string eposta, string sifre, string? rol = null)
    {
        var kullanici = new ApplicationUser { UserName = eposta, Email = eposta, Ad = "Test", Soyad = "Kişi" };
        var sonuc = await Kullanicilar.CreateAsync(kullanici, sifre);
        Assert.True(sonuc.Succeeded, string.Join("; ", sonuc.Errors.Select(e => e.Description)));
        if (rol is not null)
        {
            var roller = Servisler.GetRequiredService<RoleManager<IdentityRole>>();
            if (!await roller.RoleExistsAsync(rol))
            {
                await roller.CreateAsync(new IdentityRole(rol));
            }
            await Kullanicilar.AddToRoleAsync(kullanici, rol);
        }
        return kullanici;
    }

    public async Task<Veteriner> HekimEkleAsync(string eposta, string sifre)
    {
        var kullanici = await KullaniciEkleAsync(eposta, sifre, Roller.Veteriner);
        var hekim = new Veteriner
        {
            UserId = kullanici.Id,
            Klinik = new Klinik { Ad = "Pati", Adres = "Sakarya", Telefon = "0264", IsActive = true },
            IsActive = true
        };
        Db.Veterinerler.Add(hekim);
        await Db.SaveChangesAsync();
        return hekim;
    }

    public Task SeedAsync(string ortam, string? demo = null) =>
        DbSeeder.SeedAsync(Servisler,
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Seed:AdminEmail"] = AdminEposta,
                ["Seed:Demo"] = demo
            }).Build(),
            new SahteOrtam(ortam));

    // Razor Page modelini gerçek servislerle kurar; sadece Url ve istek sahte.
    public T Sayfa<T>() where T : PageModel
    {
        var http = Servisler.GetRequiredService<IHttpContextAccessor>().HttpContext!;
        var sayfa = ActivatorUtilities.CreateInstance<T>(Servisler);
        sayfa.PageContext = new PageContext { HttpContext = http, RouteData = new RouteData() };
        sayfa.Url = new SahteUrl(sayfa.PageContext);
        return sayfa;
    }

    public void Dispose()
    {
        _kapsam.Dispose();
        _kok.Dispose();
        _baglanti.Dispose();
    }

    private sealed class SahteOrtam(string ad) : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = ad;
        public string ApplicationName { get; set; } = "VetKlinik.Tests";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class SahteUrl(ActionContext ctx) : IUrlHelper
    {
        public ActionContext ActionContext => ctx;
        public string? Action(UrlActionContext actionContext) => "/";
        public string? Content(string? contentPath) => contentPath?.Replace("~/", "/");
        public bool IsLocalUrl(string? url) => url is not null && url.StartsWith('/') && !url.StartsWith("//");
        public string? Link(string? routeName, object? values) => "/";
        public string? RouteUrl(UrlRouteContext routeContext) => "/";
    }
}
