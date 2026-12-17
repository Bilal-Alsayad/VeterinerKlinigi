using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;

namespace VetKlinik.Web.Services;

public record YonetimOzeti(int KlinikSayisi, int HekimSayisi, int UyeSayisi, int HayvanSayisi);

public interface IYonetimOzetiService
{
    Task<YonetimOzeti> GetirAsync();
}

// Admin ana sayfasındaki sayaçlar. Bugünkü randevu ve onay bekleyenler randevu ekranlarıyla birlikte eklenecek.
public class YonetimOzetiService : IYonetimOzetiService
{
    private readonly AppDbContext _db;

    public YonetimOzetiService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<YonetimOzeti> GetirAsync()
    {
        var klinikSayisi = await _db.Klinikler.CountAsync(k => k.IsActive);
        var hekimSayisi = await _db.Veterinerler.CountAsync(v => v.IsActive);
        var hayvanSayisi = await _db.EvcilHayvanlar.CountAsync(h => h.IsActive);
        var uyeSayisi = await (
            from kr in _db.UserRoles
            join rol in _db.Roles on kr.RoleId equals rol.Id
            join u in _db.Users on kr.UserId equals u.Id
            where rol.Name == Roller.Uye && u.IsActive
            select kr.UserId).CountAsync();

        return new YonetimOzeti(klinikSayisi, hekimSayisi, uyeSayisi, hayvanSayisi);
    }
}
