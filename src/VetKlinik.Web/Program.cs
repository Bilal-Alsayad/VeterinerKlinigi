using System.Globalization;
using Microsoft.AspNetCore.Localization;

var builder = WebApplication.CreateBuilder(args);

// Bağlantı dizesi sadece User Secrets içinde tutulur; yoksa uygulama hiç başlamaz.
var baglantiDizesi = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(baglantiDizesi))
{
    throw new InvalidOperationException(
        "Bağlantı dizesi User Secrets içinde tanımlanmalı: " +
        "dotnet user-secrets set \"ConnectionStrings:Default\" \"Host=localhost;Port=5432;Database=vetklinik;Username=postgres;Password=...\"");
}

builder.Services.AddControllersWithViews();

var app = builder.Build();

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

app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
