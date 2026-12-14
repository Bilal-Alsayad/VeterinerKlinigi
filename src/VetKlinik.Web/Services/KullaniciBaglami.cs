using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;

namespace VetKlinik.Web.Services;

// Servis metotlarına açıkça verilen kullanıcı bilgisi. HttpContext'e bağlı olmadığı için test edilebilir.
// Admin değilse ve VeterinerId boşsa kullanıcı normal üyedir (Uye).
public record KullaniciBaglami(string UserId, bool IsAdmin, int? VeterinerId);

public interface IKullaniciBaglamiSaglayici
{
    // Giriş yapılmamışsa null döner.
    Task<KullaniciBaglami?> GetirAsync();
}

public class KullaniciBaglamiSaglayici : IKullaniciBaglamiSaglayici
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly AppDbContext _db;

    public KullaniciBaglamiSaglayici(IHttpContextAccessor httpContextAccessor, AppDbContext db)
    {
        _httpContextAccessor = httpContextAccessor;
        _db = db;
    }

    public async Task<KullaniciBaglami?> GetirAsync()
    {
        var kullanici = _httpContextAccessor.HttpContext?.User;
        if (kullanici?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var userId = kullanici.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        int? veterinerId = null;
        if (kullanici.IsInRole(Roller.Veteriner))
        {
            // Hekim ya da kliniği pasifse hekim yetkisi verilmez.
            veterinerId = await _db.CalisanHekimler()
                .Where(v => v.UserId == userId)
                .Select(v => (int?)v.Id)
                .FirstOrDefaultAsync();
        }

        return new KullaniciBaglami(userId, kullanici.IsInRole(Roller.Admin), veterinerId);
    }
}
