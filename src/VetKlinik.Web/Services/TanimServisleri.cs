using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record UzmanlikOzeti(int Id, string Ad, int HekimSayisi, int TurSayisi);

public record TurOzeti(int Id, string Ad, int? GerekliUzmanlikId, string? GerekliUzmanlikAd, int HayvanSayisi);

public interface IUzmanlikService
{
    Task<List<UzmanlikOzeti>> ListeleAsync();
    Task<Uzmanlik?> GetirAsync(int id);
    Task<IslemSonucu<int>> OlusturAsync(string ad);
    Task<IslemSonucu> GuncelleAsync(int id, string ad);
    Task<IslemSonucu> SilAsync(int id);
}

public interface ITurService
{
    Task<List<TurOzeti>> ListeleAsync();
    Task<Tur?> GetirAsync(int id);
    Task<IslemSonucu<int>> OlusturAsync(string ad, int? gerekliUzmanlikId);
    Task<IslemSonucu> GuncelleAsync(int id, string ad, int? gerekliUzmanlikId);
    Task<IslemSonucu> SilAsync(int id);
}

// Uzmanlık ve Tür pasife alınmaz, gerçekten silinir. Kullanımdaysa (FK Restrict) silme engellenir.
public class UzmanlikService : IUzmanlikService
{
    private readonly AppDbContext _db;

    public UzmanlikService(AppDbContext db)
    {
        _db = db;
    }

    public Task<List<UzmanlikOzeti>> ListeleAsync() =>
        _db.Uzmanliklar
            .AsNoTracking()
            .OrderBy(u => u.Ad)
            .Select(u => new UzmanlikOzeti(u.Id, u.Ad, u.Veterinerler.Count, u.Turler.Count))
            .ToListAsync();

    public Task<Uzmanlik?> GetirAsync(int id) =>
        _db.Uzmanliklar.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);

    public async Task<IslemSonucu<int>> OlusturAsync(string ad)
    {
        ad = ad.Trim();
        if (await AdVarMiAsync(ad, haricId: null))
        {
            return IslemSonucu<int>.Hata(HataTuru.Cakisma, "Bu isimde bir uzmanlık zaten var.");
        }

        var uzmanlik = new Uzmanlik { Ad = ad };
        _db.Uzmanliklar.Add(uzmanlik);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(uzmanlik.Id, "Uzmanlık eklendi.");
    }

    public async Task<IslemSonucu> GuncelleAsync(int id, string ad)
    {
        var uzmanlik = await _db.Uzmanliklar.FirstOrDefaultAsync(u => u.Id == id);
        if (uzmanlik is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Uzmanlık bulunamadı.");
        }

        ad = ad.Trim();
        if (await AdVarMiAsync(ad, haricId: id))
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu isimde bir uzmanlık zaten var.");
        }

        uzmanlik.Ad = ad;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Uzmanlık güncellendi.");
    }

    public async Task<IslemSonucu> SilAsync(int id)
    {
        var uzmanlik = await _db.Uzmanliklar.FirstOrDefaultAsync(u => u.Id == id);
        if (uzmanlik is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Uzmanlık bulunamadı.");
        }

        var kullanimda = await _db.Veterinerler.AnyAsync(v => v.Uzmanliklar.Any(u => u.Id == id))
            || await _db.Turler.AnyAsync(t => t.GerekliUzmanlikId == id);
        if (kullanimda)
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu kayıt kullanımda olduğu için silinemez.");
        }

        _db.Uzmanliklar.Remove(uzmanlik);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Uzmanlık silindi.");
    }

    // Büyük/küçük harf farkı olmadan aynı isim var mı? Liste küçük olduğu için bellekte kıyaslıyoruz (SQLite testleri de çalışsın).
    private async Task<bool> AdVarMiAsync(string ad, int? haricId)
    {
        var adlar = await _db.Uzmanliklar.Where(u => u.Id != haricId).Select(u => u.Ad).ToListAsync();
        return adlar.Any(a => string.Equals(a, ad, StringComparison.CurrentCultureIgnoreCase));
    }
}

public class TurService : ITurService
{
    private readonly AppDbContext _db;

    public TurService(AppDbContext db)
    {
        _db = db;
    }

    public Task<List<TurOzeti>> ListeleAsync() =>
        _db.Turler
            .AsNoTracking()
            .OrderBy(t => t.Ad)
            .Select(t => new TurOzeti(t.Id, t.Ad, t.GerekliUzmanlikId,
                t.GerekliUzmanlik != null ? t.GerekliUzmanlik.Ad : null, t.EvcilHayvanlar.Count))
            .ToListAsync();

    public Task<Tur?> GetirAsync(int id) =>
        _db.Turler.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);

    public async Task<IslemSonucu<int>> OlusturAsync(string ad, int? gerekliUzmanlikId)
    {
        ad = ad.Trim();
        var hata = await DogrulaAsync(ad, gerekliUzmanlikId, haricId: null);
        if (hata is not null)
        {
            return IslemSonucu<int>.Hata(hata.HataTuru ?? HataTuru.Gecersiz, hata.Mesaj);
        }

        var tur = new Tur { Ad = ad, GerekliUzmanlikId = gerekliUzmanlikId };
        _db.Turler.Add(tur);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(tur.Id, "Tür eklendi.");
    }

    public async Task<IslemSonucu> GuncelleAsync(int id, string ad, int? gerekliUzmanlikId)
    {
        var tur = await _db.Turler.FirstOrDefaultAsync(t => t.Id == id);
        if (tur is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Tür bulunamadı.");
        }

        ad = ad.Trim();
        var hata = await DogrulaAsync(ad, gerekliUzmanlikId, haricId: id);
        if (hata is not null)
        {
            return hata;
        }

        tur.Ad = ad;
        tur.GerekliUzmanlikId = gerekliUzmanlikId;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Tür güncellendi.");
    }

    public async Task<IslemSonucu> SilAsync(int id)
    {
        var tur = await _db.Turler.FirstOrDefaultAsync(t => t.Id == id);
        if (tur is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Tür bulunamadı.");
        }

        if (await _db.EvcilHayvanlar.AnyAsync(h => h.TurId == id))
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu kayıt kullanımda olduğu için silinemez.");
        }

        _db.Turler.Remove(tur);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Tür silindi.");
    }

    private async Task<IslemSonucu?> DogrulaAsync(string ad, int? gerekliUzmanlikId, int? haricId)
    {
        var adlar = await _db.Turler.Where(t => t.Id != haricId).Select(t => t.Ad).ToListAsync();
        if (adlar.Any(a => string.Equals(a, ad, StringComparison.CurrentCultureIgnoreCase)))
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu isimde bir tür zaten var.");
        }

        if (gerekliUzmanlikId is not null && !await _db.Uzmanliklar.AnyAsync(u => u.Id == gerekliUzmanlikId))
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, "Seçilen uzmanlık bulunamadı.");
        }

        return null;
    }
}
