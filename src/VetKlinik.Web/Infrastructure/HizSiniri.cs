using System.Threading.RateLimiting;

namespace VetKlinik.Web.Infrastructure;

// Giriş ve kayıt formlarına IP başına deneme sınırı. Sayfayı açmak (GET) sayılmaz, sadece form gönderimi sayılır.
public static class HizSiniri
{
    public const string Giris = "giris";
    public const string Kayit = "kayit";

    private const int DenemeSayisi = 10;

    public static IServiceCollection AddHizSiniri(this IServiceCollection services) =>
        services.AddRateLimiter(o =>
        {
            o.AddPolicy(Giris, GirisBolumu);
            o.AddPolicy(Kayit, KayitBolumu);
            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (ctx, iptal) =>
            {
                ctx.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
                await ctx.HttpContext.Response.WriteAsync(
                    "Çok fazla deneme yaptınız. Lütfen birkaç dakika sonra tekrar deneyin.", iptal);
            };
        });

    public static RateLimitPartition<string> GirisBolumu(HttpContext ctx) => IpBasina(ctx, TimeSpan.FromMinutes(1));

    public static RateLimitPartition<string> KayitBolumu(HttpContext ctx) => IpBasina(ctx, TimeSpan.FromMinutes(10));

    private static RateLimitPartition<string> IpBasina(HttpContext ctx, TimeSpan pencere)
    {
        if (!HttpMethods.IsPost(ctx.Request.Method))
        {
            return RateLimitPartition.GetNoLimiter("");
        }

        return RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "bilinmiyor",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = DenemeSayisi, Window = pencere });
    }
}
