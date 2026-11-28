using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;

namespace VetKlinik.Web.Services;

public record AsiOzeti(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi);

// YediGunIcinde: sonraki doza 7 gün veya daha az kaldıysa true (sarı uyarı).
public record YaklasanAsi(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly SonrakiDozTarihi, bool YediGunIcinde);

public record AsiTakvimi(
    IReadOnlyList<AsiOzeti> Gecmis,
    IReadOnlyList<YaklasanAsi> Yaklasan,
    IReadOnlyList<AsiOzeti> Geciken);

public record HayvanOzeti(int Id, string Ad, string TurAdi, string Irk, DateOnly DogumTarihi);

public interface IAsiService
{
    Task<IslemSonucu<AsiTakvimi>> TakvimGetirAsync(int evcilHayvanId, KullaniciBaglami ctx);

    // MCP için: hayvanı adıyla arar, sadece kullanıcının görebildiği aktif hayvanlar arasında.
    // 0, 1 veya birden fazla sonuç dönebilir; açıklamayı çağıran yapar.
    Task<IslemSonucu<IReadOnlyList<HayvanOzeti>>> AdlaBulAsync(string hayvanAdi, KullaniciBaglami ctx);
}

public class AsiService : IAsiService
{
    private readonly AppDbContext _db;
    private readonly ISaat _saat;

    public AsiService(AppDbContext db, ISaat saat)
    {
        _db = db;
        _saat = saat;
    }

    public async Task<IslemSonucu<AsiTakvimi>> TakvimGetirAsync(int evcilHayvanId, KullaniciBaglami ctx)
    {
        var gorunur = await _db.GorunurHayvanlar(ctx).AnyAsync(h => h.Id == evcilHayvanId);
        if (!gorunur)
        {
            return IslemSonucu<AsiTakvimi>.Hata(HataTuru.Bulunamadi, "Evcil hayvan bulunamadı.");
        }

        var kayitlar = await _db.AsiKayitlari
            .Where(a => a.EvcilHayvanId == evcilHayvanId)
            .ToListAsync();

        var bugun = DateOnly.FromDateTime(_saat.Simdi);
        var yediGunSonra = bugun.AddDays(7);

        var gecmis = kayitlar
            .OrderByDescending(a => a.YapildigiTarih)
            .Select(a => new AsiOzeti(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi))
            .ToList();

        var yaklasan = kayitlar
            .Where(a => a.SonrakiDozTarihi >= bugun)
            .OrderBy(a => a.SonrakiDozTarihi)
            .Select(a => new YaklasanAsi(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi!.Value,
                a.SonrakiDozTarihi.Value <= yediGunSonra))
            .ToList();

        // Geciken: sonraki doz tarihi geçmiş VE aynı aşı o kayıttan sonra tekrar yapılmamış.
        var geciken = kayitlar
            .Where(a => a.SonrakiDozTarihi < bugun &&
                        !kayitlar.Any(b => b.Id != a.Id &&
                                           string.Equals(b.AsiAdi, a.AsiAdi, StringComparison.OrdinalIgnoreCase) &&
                                           b.YapildigiTarih > a.YapildigiTarih))
            .OrderBy(a => a.SonrakiDozTarihi)
            .Select(a => new AsiOzeti(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi))
            .ToList();

        return IslemSonucu<AsiTakvimi>.Basari(new AsiTakvimi(gecmis, yaklasan, geciken));
    }

    public async Task<IslemSonucu<IReadOnlyList<HayvanOzeti>>> AdlaBulAsync(string hayvanAdi, KullaniciBaglami ctx)
    {
        var ad = hayvanAdi?.Trim();
        if (string.IsNullOrEmpty(ad))
        {
            return IslemSonucu<IReadOnlyList<HayvanOzeti>>.Hata(HataTuru.Gecersiz, "Hayvan adı boş olamaz.");
        }

        // ILike'ta % ve _ özel karakter olduğu için kullanıcı girdisinde kaçış yapılır.
        var kalip = ad.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        var liste = await _db.GorunurHayvanlar(ctx)
            .Where(h => h.IsActive && EF.Functions.ILike(h.Ad, kalip))
            .OrderBy(h => h.Ad)
            .Select(h => new HayvanOzeti(h.Id, h.Ad, h.Tur.Ad, h.Irk, h.DogumTarihi))
            .ToListAsync();

        return IslemSonucu<IReadOnlyList<HayvanOzeti>>.Basari(liste);
    }
}
