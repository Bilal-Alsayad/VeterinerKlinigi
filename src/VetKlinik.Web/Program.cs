using System.Globalization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Infrastructure;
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

builder.Services.AddControllersWithViews(options =>
{
    // Formlarda "4,5" ve "4.5" aynı şekilde okunsun.
    options.ModelBinderProviders.Insert(0, new OndalikModelBinderProvider());

    // Boş string alanları [Required] ile kendimiz işaretliyoruz; null olmayan tip kendiliğinden zorunlu sayılmasın.
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

    // Her POST için antiforgery token zorunlu.
    options.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute());
});
builder.Services.AddRazorPages();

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

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapAreaControllerRoute(
    name: "admin",
    areaName: "Admin",
    pattern: "Admin/{controller=Dashboard}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages().WithStaticAssets();

app.Run();
