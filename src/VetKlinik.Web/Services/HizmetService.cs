using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record HizmetGirdisi(int KlinikId, string Ad, string? Aciklama, int SureDakika, decimal Ucret, bool IsActive = true);

public record HizmetOzeti(int Id, string Ad, string KlinikAd, int SureDakika, decimal Ucret, bool IsActive);

public interface IHizmetService
{
    Task<List<HizmetOzeti>> ListeleAsync(int? klinikId);
    Task<Hizmet?> GetirAsync(int id);
    Task<IslemSonucu<int>> OlusturAsync(HizmetGirdisi girdi);
    Task<IslemSonucu> GuncelleAsync(int id, HizmetGirdisi girdi);
    Task<IslemSonucu> PasifeAlAsync(int id);

    // Herkese açık: aktif kliniğin aktif hizmetleri (rezervasyon sayfası ve API için). Klinik yoksa/pasifse Bulunamadi.
    Task<IslemSonucu<List<HizmetDto>>> KlinikHizmetleriAsync(int klinikId);
}

public class HizmetService : IHizmetService
{
    private readonly AppDbContext _db;

    public HizmetService(AppDbContext db)
    {
        _db = db;
    }

    public Task<List<HizmetOzeti>> ListeleAsync(int? klinikId) =>
        _db.Hizmetler
            .AsNoTracking()
            .Where(h => klinikId == null || h.KlinikId == klinikId)
            .OrderByDescending(h => h.IsActive).ThenBy(h => h.Klinik.Ad).ThenBy(h => h.Ad)
            .Select(h => new HizmetOzeti(h.Id, h.Ad, h.Klinik.Ad, h.SureDakika, h.Ucret, h.IsActive))
            .ToListAsync();

    public Task<Hizmet?> GetirAsync(int id) =>
        _db.Hizmetler.AsNoTracking()
            .Include(h => h.Klinik)
            .Include(h => h.Veterinerler).ThenInclude(v => v.User)
            .FirstOrDefaultAsync(h => h.Id == id);

    public async Task<IslemSonucu<int>> OlusturAsync(HizmetGirdisi girdi)
    {
        var hata = Dogrula(girdi);
        if (hata is not null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, hata);
        }

        if (!await _db.Klinikler.AnyAsync(k => k.Id == girdi.KlinikId && k.IsActive))
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, "Seçilen klinik bulunamadı veya pasif.");
        }

        var hizmet = new Hizmet { KlinikId = girdi.KlinikId, IsActive = true };
        Doldur(hizmet, girdi);
        _db.Hizmetler.Add(hizmet);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(hizmet.Id, "Hizmet eklendi.");
    }

    // Klinik sonradan değiştirilemez: hekimlerin hizmet listeleri kliniğe bağlı.
    public async Task<IslemSonucu> GuncelleAsync(int id, HizmetGirdisi girdi)
    {
        var hata = Dogrula(girdi);
        if (hata is not null)
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, hata);
        }

        var hizmet = await _db.Hizmetler.FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hizmet bulunamadı.");
        }

        Doldur(hizmet, girdi);
        hizmet.IsActive = girdi.IsActive;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Hizmet güncellendi.");
    }

    public async Task<IslemSonucu> PasifeAlAsync(int id)
    {
        var hizmet = await _db.Hizmetler.FirstOrDefaultAsync(h => h.Id == id);
        if (hizmet is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hizmet bulunamadı.");
        }

        hizmet.IsActive = false;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Hizmet pasife alındı.");
    }

    public async Task<IslemSonucu<List<HizmetDto>>> KlinikHizmetleriAsync(int klinikId)
    {
        if (!await _db.Klinikler.AnyAsync(k => k.Id == klinikId && k.IsActive))
        {
            return IslemSonucu<List<HizmetDto>>.Hata(HataTuru.Bulunamadi, "Klinik bulunamadı.");
        }

        // Sadece gereken sütunlar okunur (DTO sorgunun içinde oluşturulur).
        var liste = await _db.Hizmetler
            .AsNoTracking()
            .Where(h => h.KlinikId == klinikId && h.IsActive)
            .OrderBy(h => h.Ad)
            .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret))
            .ToListAsync();
        return IslemSonucu<List<HizmetDto>>.Basari(liste);
    }

    private static string? Dogrula(HizmetGirdisi girdi)
    {
        if (girdi.SureDakika is < 5 or > 480)
        {
            return "Süre 5 ile 480 dakika arasında olmalı.";
        }

        if (girdi.Ucret < 0)
        {
            return "Ücret negatif olamaz.";
        }

        return null;
    }

    private static void Doldur(Hizmet hizmet, HizmetGirdisi girdi)
    {
        hizmet.Ad = girdi.Ad.Trim();
        hizmet.Aciklama = string.IsNullOrWhiteSpace(girdi.Aciklama) ? null : girdi.Aciklama.Trim();
        hizmet.SureDakika = girdi.SureDakika;
        hizmet.Ucret = girdi.Ucret;
    }
}
