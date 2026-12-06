namespace VetKlinik.Web.Infrastructure;

// Identity UI paketi İngilizce hazır sayfalar da getirir (şifremi unuttum, hesap yönetimi, hesap silme...).
// E-posta gönderimi yok ve geçmiş kayıtlar olan hesap silinemez; bu yüzden sadece kendi yazdığımız sayfalar açık.
public static class IdentitySayfaKisitlamasi
{
    private static readonly string[] AcikSayfalar =
    [
        "/Identity/Account/Login",
        "/Identity/Account/Register",
        "/Identity/Account/Logout",
        "/Identity/Account/AccessDenied"
    ];

    public static bool KapaliMi(PathString yol) =>
        yol.StartsWithSegments("/Identity") &&
        !AcikSayfalar.Contains(yol.Value!.TrimEnd('/'), StringComparer.OrdinalIgnoreCase);

    public static IApplicationBuilder UseIdentitySayfaKisitlamasi(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            if (KapaliMi(context.Request.Path))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next();
        });
}
