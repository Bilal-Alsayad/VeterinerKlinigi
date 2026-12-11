using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Mcp;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Bağlantı dizesi sadece User Secrets içinde tutulur; yoksa uygulama hiç başlamaz.
var baglantiDizesi = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(baglantiDizesi))
{
    throw new InvalidOperationException(
        "Bağlantı dizesi User Secrets içinde tanımlanmalı: " +
        "dotnet user-secrets set \"ConnectionStrings:Default\" \"<PostgreSQL bağlantı dizesi>\" (örnek için README'ye bakın).");
}

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(baglantiDizesi));

// AddDefaultIdentity rolleri içermez, bu yüzden AddRoles zorunlu.
builder.Services.AddDefaultIdentity<ApplicationUser>(o =>
{
    o.SignIn.RequireConfirmedAccount = false;   // e-posta onayı yok
    o.Password.RequiredLength = 3;              // yönetici şifresi "sau" için gerekli
    o.Password.RequireDigit = false;
    o.Password.RequireUppercase = false;
    o.Password.RequireLowercase = false;
    o.Password.RequireNonAlphanumeric = false;
    o.Password.RequiredUniqueChars = 1;
    o.User.RequireUniqueEmail = true;
})
.AddRoles<IdentityRole>()
.AddErrorDescriber<TurkceIdentityHataAciklayici>()
.AddEntityFrameworkStores<AppDbContext>();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Identity/Account/Login";
    o.AccessDeniedPath = "/Identity/Account/AccessDenied";

    // /api çağrıları giriş sayfasına yönlendirilmez: giriş yoksa 401, rol yetmiyorsa 403 döner.
    o.Events.OnRedirectToLogin = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
    o.Events.OnRedirectToAccessDenied = ctx =>
    {
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// İş kuralları servis katmanında; MVC, API ve MCP aynı servisleri kullanır.
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<ISaat, SistemSaati>();
builder.Services.AddScoped<IKullaniciBaglamiSaglayici, KullaniciBaglamiSaglayici>();
builder.Services.AddScoped<IRandevuService, RandevuService>();
builder.Services.AddScoped<IAsiService, AsiService>();
builder.Services.AddScoped<IRaporService, RaporService>();
builder.Services.AddScoped<IKlinikService, KlinikService>();
builder.Services.AddScoped<IHizmetService, HizmetService>();
builder.Services.AddScoped<IUzmanlikService, UzmanlikService>();
builder.Services.AddScoped<ITurService, TurService>();
builder.Services.AddScoped<IVeterinerService, VeterinerService>();
builder.Services.AddScoped<IVeterinerTakvimService, VeterinerTakvimService>();
builder.Services.AddScoped<IYonetimOzetiService, YonetimOzetiService>();
builder.Services.AddScoped<IEvcilHayvanService, EvcilHayvanService>();
builder.Services.AddScoped<IMcpTokenService, McpTokenService>();
builder.Services.AddScoped<IHerkeseAcikService, HerkeseAcikService>();
builder.Services.AddScoped<IBosSaatPanosuService, BosSaatPanosuService>();

// Fotoğraflar wwwroot/uploads/pets içine kaydedilir.
builder.Services.AddSingleton<IFotografService>(sp =>
    new FotografService(sp.GetRequiredService<IWebHostEnvironment>().WebRootPath));

builder.Services.AddControllersWithViews(options =>
{
    // Formlarda "4,5" ve "4.5" aynı şekilde okunsun.
    options.ModelBinderProviders.Insert(0, new OndalikModelBinderProvider());

    // Boş string alanları [Required] ile kendimiz işaretliyoruz; null olmayan tip kendiliğinden zorunlu sayılmasın.
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

    // Model binding'in hazır İngilizce mesajları Türkçeye çevrilir (istemci tarafı sayı doğrulaması da bunu kullanır).
    var mesajlar = options.ModelBindingMessageProvider;
    mesajlar.SetValueMustBeANumberAccessor(alan => $"{alan} sayı olmalı (en fazla 2 ondalık basamak, örn. 1250,50).");
    mesajlar.SetValueMustNotBeNullAccessor(alan => $"{alan} zorunludur.");
    mesajlar.SetValueIsInvalidAccessor(deger => $"'{deger}' geçerli bir değer değil.");
    mesajlar.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}', {alan} için geçerli değil.");
    mesajlar.SetMissingBindRequiredValueAccessor(alan => $"{alan} zorunludur.");
    mesajlar.SetMissingKeyOrValueAccessor(() => "Değer zorunludur.");
    mesajlar.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için geçerli bir değer girin.");

    // Her POST için antiforgery token zorunlu.
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddRazorPages();

// MCP sunucusu /mcp adresinde (Streamable HTTP). Her istek bağımsızdır (stateless): oturum tutulmaz,
// her çağrıda Authorization başlığındaki token doğrulanır.
builder.Services.AddMcpServer()
    .WithHttpTransport(o => o.Stateless = true)
    .WithToolsFromAssembly();

// /mcp için Identity çerezi yerine kişisel erişim tokeni (Bearer) kullanılır; sadece "Uye" rolü girebilir.
// AddScheme, Identity'nin varsayılan çerez şemasını değiştirmez.
builder.Services.AddAuthentication()
    .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, McpTokenAuthenticationHandler>(
        McpTokenAuthenticationHandler.SemaAdi, null);
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(McpTokenAuthenticationHandler.PolitikaAdi, politika => politika
        .AddAuthenticationSchemes(McpTokenAuthenticationHandler.SemaAdi)
        .RequireAuthenticatedUser()
        .RequireRole(VetKlinik.Web.Models.Roller.Uye));

// API hataları ProblemDetails biçiminde döner; durumlar (enum) metin olarak yazılır.
builder.Services.AddProblemDetails();
builder.Services.Configure<Microsoft.AspNetCore.Mvc.JsonOptions>(o =>
    o.JsonSerializerOptions.Converters.Add(new System.Text.Json.Serialization.JsonStringEnumConverter()));

// OpenAPI belgesi (.NET yerleşik) ve Scalar arayüzü: /openapi/v1.json ve /scalar
builder.Services.AddOpenApi();

var app = builder.Build();

// Açılışta migration'lar uygulanır, sonra başlangıç verileri yüklenir.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    await DbSeeder.SeedAsync(scope.ServiceProvider, app.Configuration);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();

// Varsayılan ve tek desteklenen kültür: tr-TR
var trKulturu = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(trKulturu),
    SupportedCultures = [trKulturu],
    SupportedUICultures = [trKulturu]
});

// MapStaticAssets sadece derleme zamanındaki dosyaları sunar; kullanıcının sonradan yüklediği fotoğraflar için gerekli.
app.UseStaticFiles();

// Kullanmadığımız hazır Identity sayfaları 404 döner.
app.UseIdentitySayfaKisitlamasi();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllers(); // attribute route kullanan /api controller'ları

app.MapMcp("/mcp").RequireAuthorization(McpTokenAuthenticationHandler.PolitikaAdi);

// API dokümantasyonu sunum için her ortamda açık.
app.MapOpenApi();
app.MapScalarApiReference();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages().WithStaticAssets();

app.Run();
