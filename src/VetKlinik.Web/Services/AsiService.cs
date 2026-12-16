using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record AsiOzeti(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi);

// YediGunIcinde: sonraki doza 7 gün veya daha az kaldıysa true (sarı uyarı).
public record YaklasanAsi(int Id, string AsiAdi, DateOnly YapildigiTarih, DateOnly SonrakiDozTarihi, bool YediGunIcinde);

public record AsiTakvimi(
    IReadOnlyList<AsiOzeti> Gecmis,
    IReadOnlyList<YaklasanAsi> Yaklasan,
    IReadOnlyList<AsiOzeti> Geciken);

public record HayvanOzeti(int Id, string Ad, string TurAdi, string Irk, DateOnly DogumTarihi);

public record AsiGirdisi(string AsiAdi, DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi);

// Düzenleme formunu doldurmak için.
public record AsiDuzenleme(int Id, int EvcilHayvanId, string HayvanAd, AsiGirdisi Girdi);

// Admin / hekim aşı listesi satırı.
public record AsiListeOgesi(int Id, int EvcilHayvanId, string HayvanAd, string SahipAdSoyad, string AsiAdi,
    DateOnly YapildigiTarih, DateOnly? SonrakiDozTarihi);

// Üyenin hayvanları için uyarı: Gecikmis = kırmızı, değilse 7 gün içinde (sarı).
public record AsiUyarisi(int EvcilHayvanId, string HayvanAd, string AsiAdi, DateOnly Tarih, bool Gecikmis);

// Hayvan kartında gösterilecek uyarı: geciken aşı varsa o, yoksa tarihi en yakın olan. Sayi: hayvanın toplam uyarısı.
public record HayvanAsiUyarisi(AsiUyarisi EnOnemli, int Sayi);

public static class AsiUyariOzeti
{
    public static Dictionary<int, HayvanAsiUyarisi> HayvanBasina(IEnumerable<AsiUyarisi> uyarilar) =>
        uyarilar
            .GroupBy(u => u.EvcilHayvanId)
            .ToDictionary(
                g => g.Key,
                g => new HayvanAsiUyarisi(g.OrderByDescending(u => u.Gecikmis).ThenBy(u => u.Tarih).First(), g.Count()));
}

public interface IAsiService
{
    Task<IslemSonucu<AsiTakvimi>> TakvimGetirAsync(int evcilHayvanId, KullaniciBaglami ctx);

    // MCP için: hayvanı adıyla arar, sadece kullanıcının görebildiği aktif hayvanlar arasında.
    // 0, 1 veya birden fazla sonuç dönebilir; açıklamayı çağıran yapar.
    Task<IslemSonucu<IReadOnlyList<HayvanOzeti>>> AdlaBulAsync(string hayvanAdi, KullaniciBaglami ctx);

    // Aşı kaydı CRUD: sadece hekim (görebildiği hayvanlar için) ve admin. Başarılıda hayvanın id'sini döner.
    Task<IslemSonucu<AsiDuzenleme>> GetirAsync(int asiId, KullaniciBaglami ctx);
    Task<IslemSonucu<int>> OlusturAsync(int evcilHayvanId, AsiGirdisi girdi, KullaniciBaglami ctx);
    Task<IslemSonucu<int>> GuncelleAsync(int asiId, AsiGirdisi girdi, KullaniciBaglami ctx);
    Task<IslemSonucu<int>> SilAsync(int asiId, KullaniciBaglami ctx);
    Task<List<AsiListeOgesi>> ListeleAsync(KullaniciBaglami ctx);

    // Üyenin kendi (aktif) hayvanları için yaklaşan ve geciken aşılar. Üye değilse boş liste.
    Task<List<AsiUyarisi>> UyarilariGetirAsync(KullaniciBaglami ctx);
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

        return IslemSonucu<AsiTakvimi>.Basari(Hesapla(kayitlar, Bugun()));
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

    public async Task<IslemSonucu<AsiDuzenleme>> GetirAsync(int asiId, KullaniciBaglami ctx)
    {
        var kayit = await GorunurAsiAsync(asiId, ctx);
        if (kayit is null)
        {
            return IslemSonucu<AsiDuzenleme>.Hata(HataTuru.Bulunamadi, "Aşı kaydı bulunamadı.");
        }

        if (!YazabilirMi(ctx))
        {
            return IslemSonucu<AsiDuzenleme>.Hata(HataTuru.Yasak, "Aşı kayıtlarını sadece hekim veya yönetici düzenleyebilir.");
        }

        var girdi = new AsiGirdisi(kayit.AsiAdi, kayit.YapildigiTarih, kayit.SonrakiDozTarihi);
        return IslemSonucu<AsiDuzenleme>.Basari(new AsiDuzenleme(kayit.Id, kayit.EvcilHayvanId, kayit.EvcilHayvan.Ad, girdi));
    }

    public async Task<IslemSonucu<int>> OlusturAsync(int evcilHayvanId, AsiGirdisi girdi, KullaniciBaglami ctx)
    {
        // Önce görünürlük (404), sonra yetki (403): görmediği hayvanın var olduğunu belli etmeyiz.
        if (!await _db.GorunurHayvanlar(ctx).AnyAsync(h => h.Id == evcilHayvanId))
        {
            return IslemSonucu<int>.Hata(HataTuru.Bulunamadi, "Evcil hayvan bulunamadı.");
        }

        if (!YazabilirMi(ctx))
        {
            return IslemSonucu<int>.Hata(HataTuru.Yasak, "Aşı kaydını sadece hekim veya yönetici ekleyebilir.");
        }

        var hata = Dogrula(girdi);
        if (hata is not null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, hata);
        }

        var kayit = new AsiKaydi { EvcilHayvanId = evcilHayvanId };
        Doldur(kayit, girdi);
        _db.AsiKayitlari.Add(kayit);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(evcilHayvanId, "Aşı kaydı eklendi.");
    }

    public async Task<IslemSonucu<int>> GuncelleAsync(int asiId, AsiGirdisi girdi, KullaniciBaglami ctx)
    {
        var kayit = await GorunurAsiAsync(asiId, ctx);
        if (kayit is null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Bulunamadi, "Aşı kaydı bulunamadı.");
        }

        if (!YazabilirMi(ctx))
        {
            return IslemSonucu<int>.Hata(HataTuru.Yasak, "Aşı kayıtlarını sadece hekim veya yönetici düzenleyebilir.");
        }

        var hata = Dogrula(girdi);
        if (hata is not null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, hata);
        }

        Doldur(kayit, girdi);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(kayit.EvcilHayvanId, "Aşı kaydı güncellendi.");
    }

    // AsiKaydi gerçekten silinir (E1: aşı kaydı hard delete).
    public async Task<IslemSonucu<int>> SilAsync(int asiId, KullaniciBaglami ctx)
    {
        var kayit = await GorunurAsiAsync(asiId, ctx);
        if (kayit is null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Bulunamadi, "Aşı kaydı bulunamadı.");
        }

        if (!YazabilirMi(ctx))
        {
            return IslemSonucu<int>.Hata(HataTuru.Yasak, "Aşı kayıtlarını sadece hekim veya yönetici silebilir.");
        }

        _db.AsiKayitlari.Remove(kayit);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(kayit.EvcilHayvanId, "Aşı kaydı silindi.");
    }

    public Task<List<AsiListeOgesi>> ListeleAsync(KullaniciBaglami ctx)
    {
        var gorunurHayvanlar = _db.GorunurHayvanlar(ctx);
        return _db.AsiKayitlari
            .AsNoTracking()
            .Where(a => gorunurHayvanlar.Any(h => h.Id == a.EvcilHayvanId))
            .OrderByDescending(a => a.YapildigiTarih).ThenBy(a => a.Id)
            .Select(a => new AsiListeOgesi(a.Id, a.EvcilHayvanId, a.EvcilHayvan.Ad,
                a.EvcilHayvan.Sahip.Ad + " " + a.EvcilHayvan.Sahip.Soyad, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi))
            .ToListAsync();
    }

    public async Task<List<AsiUyarisi>> UyarilariGetirAsync(KullaniciBaglami ctx)
    {
        // Uyarılar sadece üyeye gösterilir (navbar rozeti ve panel). Admin/hekim için boş.
        if (ctx.IsAdmin || ctx.VeterinerId is not null)
        {
            return [];
        }

        var kayitlar = await _db.AsiKayitlari
            .AsNoTracking()
            .Include(a => a.EvcilHayvan)
            .Where(a => a.EvcilHayvan.SahipId == ctx.UserId && a.EvcilHayvan.IsActive)
            .ToListAsync();

        var bugun = Bugun();
        var uyarilar = new List<AsiUyarisi>();
        foreach (var hayvanKayitlari in kayitlar.GroupBy(a => a.EvcilHayvanId))
        {
            var hayvanAd = hayvanKayitlari.First().EvcilHayvan.Ad;
            var takvim = Hesapla(hayvanKayitlari.ToList(), bugun);

            uyarilar.AddRange(takvim.Geciken.Select(a =>
                new AsiUyarisi(hayvanKayitlari.Key, hayvanAd, a.AsiAdi, a.SonrakiDozTarihi!.Value, Gecikmis: true)));
            uyarilar.AddRange(takvim.Yaklasan.Where(a => a.YediGunIcinde).Select(a =>
                new AsiUyarisi(hayvanKayitlari.Key, hayvanAd, a.AsiAdi, a.SonrakiDozTarihi, Gecikmis: false)));
        }

        return uyarilar.OrderBy(u => u.Tarih).ToList();
    }

    private DateOnly Bugun() => DateOnly.FromDateTime(_saat.Simdi);

    // Aşı takvimi kuralları (plane.md 5.6). Hem hayvan sayfası hem de uyarılar bunu kullanır.
    private static AsiTakvimi Hesapla(List<AsiKaydi> kayitlar, DateOnly bugun)
    {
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

        return new AsiTakvimi(gecmis, yaklasan, geciken);
    }

    // Aşı kaydını sadece hayvanı görebilen kullanıcı bulabilir.
    private async Task<AsiKaydi?> GorunurAsiAsync(int asiId, KullaniciBaglami ctx)
    {
        var gorunurHayvanlar = _db.GorunurHayvanlar(ctx);
        return await _db.AsiKayitlari
            .Include(a => a.EvcilHayvan)
            .FirstOrDefaultAsync(a => a.Id == asiId && gorunurHayvanlar.Any(h => h.Id == a.EvcilHayvanId));
    }

    private static bool YazabilirMi(KullaniciBaglami ctx) => ctx.IsAdmin || ctx.VeterinerId is not null;

    private string? Dogrula(AsiGirdisi girdi)
    {
        if (string.IsNullOrWhiteSpace(girdi.AsiAdi) || girdi.AsiAdi.Trim().Length > 100)
        {
            return "Aşı adı zorunludur ve en fazla 100 karakter olabilir.";
        }

        if (girdi.YapildigiTarih > Bugun())
        {
            return "Yapıldığı tarih bugünden sonra olamaz.";
        }

        if (girdi.SonrakiDozTarihi is DateOnly sonraki && sonraki <= girdi.YapildigiTarih)
        {
            return "Sonraki doz tarihi yapıldığı tarihten sonra olmalı.";
        }

        return null;
    }

    private static void Doldur(AsiKaydi kayit, AsiGirdisi girdi)
    {
        kayit.AsiAdi = girdi.AsiAdi.Trim();
        kayit.YapildigiTarih = girdi.YapildigiTarih;
        kayit.SonrakiDozTarihi = girdi.SonrakiDozTarihi;
    }
}
