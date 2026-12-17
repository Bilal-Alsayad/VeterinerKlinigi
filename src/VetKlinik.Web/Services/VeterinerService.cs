using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record VeterinerOlusturGirdisi(
    string Ad, string Soyad, string Email, string Sifre, int KlinikId, string? Unvan, IReadOnlyList<int> UzmanlikIdleri);

public record VeterinerGuncelleGirdisi(
    string Ad, string Soyad, string? Unvan, bool IsActive, IReadOnlyList<int> UzmanlikIdleri, IReadOnlyList<int> HizmetIdleri);

public record VeterinerOzeti(
    int Id, string AdSoyad, string Email, string? Unvan, string KlinikAd, string Uzmanliklar, int HizmetSayisi, bool IsActive);

public interface IVeterinerService
{
    Task<List<VeterinerOzeti>> ListeleAsync(int? klinikId);

    // Herkese açık (API): aktif kliniklerdeki aktif hekimler. Verilen her filtre sorguya bir Where ekler.
    Task<List<VeterinerDto>> AktifleriAraAsync(int? klinikId, int? uzmanlikId, int? hizmetId);

    Task<Veteriner?> GetirAsync(int id);
    Task<IslemSonucu<int>> OlusturAsync(VeterinerOlusturGirdisi girdi);
    Task<IslemSonucu> GuncelleAsync(int id, VeterinerGuncelleGirdisi girdi);
    Task<IslemSonucu> UnvanGuncelleAsync(KullaniciBaglami ctx, string? unvan);
    Task<IslemSonucu> PasifeAlAsync(int id);
    Task<IslemSonucu> AktifEtAsync(int id);
}

public class VeterinerService : IVeterinerService
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinerService(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<List<VeterinerOzeti>> ListeleAsync(int? klinikId)
    {
        var satirlar = await _db.Veterinerler
            .AsNoTracking()
            .Where(v => klinikId == null || v.KlinikId == klinikId)
            .OrderByDescending(v => v.IsActive).ThenBy(v => v.Klinik.Ad).ThenBy(v => v.User.Ad)
            .Select(v => new
            {
                v.Id,
                v.User.Ad,
                v.User.Soyad,
                Email = v.User.Email ?? "",
                v.Unvan,
                KlinikAd = v.Klinik.Ad,
                Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList(),
                HizmetSayisi = v.Hizmetler.Count,
                v.IsActive
            })
            .ToListAsync();

        return satirlar
            .Select(v => new VeterinerOzeti(v.Id, $"{v.Ad} {v.Soyad}", v.Email, v.Unvan, v.KlinikAd,
                string.Join(", ", v.Uzmanliklar), v.HizmetSayisi, v.IsActive))
            .ToList();
    }

    public async Task<List<VeterinerDto>> AktifleriAraAsync(int? klinikId, int? uzmanlikId, int? hizmetId)
    {
        var sorgu = _db.Veterinerler.AsNoTracking().Where(v => v.IsActive && v.Klinik.IsActive);

        if (klinikId is int klinik)
        {
            sorgu = sorgu.Where(v => v.KlinikId == klinik);
        }

        if (uzmanlikId is int uzmanlik)
        {
            sorgu = sorgu.Where(v => v.Uzmanliklar.Any(u => u.Id == uzmanlik));
        }

        if (hizmetId is int hizmet)
        {
            sorgu = sorgu.Where(v => v.Hizmetler.Any(h => h.Id == hizmet && h.IsActive));
        }

        var satirlar = await sorgu
            .OrderBy(v => v.Klinik.Ad).ThenBy(v => v.User.Ad).ThenBy(v => v.User.Soyad)
            .Select(v => new
            {
                v.Id,
                v.User.Ad,
                v.User.Soyad,
                v.Unvan,
                v.KlinikId,
                KlinikAd = v.Klinik.Ad,
                Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList()
            })
            .ToListAsync();

        return satirlar
            .Select(v => new VeterinerDto(v.Id, $"{v.Ad} {v.Soyad}", v.Unvan, v.KlinikId, v.KlinikAd, v.Uzmanliklar))
            .ToList();
    }

    public Task<Veteriner?> GetirAsync(int id) =>
        _db.Veterinerler
            .AsNoTracking()
            .Include(v => v.User)
            .Include(v => v.Klinik)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == id);

    // Kullanıcı + rol + Veteriner satırı tek transaction'da oluşur. Bir adım patlarsa hiçbiri kaydedilmez.
    public async Task<IslemSonucu<int>> OlusturAsync(VeterinerOlusturGirdisi girdi)
    {
        if (!await _db.Klinikler.AnyAsync(k => k.Id == girdi.KlinikId && k.IsActive))
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, "Seçilen klinik bulunamadı veya pasif.");
        }

        var uzmanliklar = await UzmanliklariGetirAsync(girdi.UzmanlikIdleri);
        if (uzmanliklar is null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, "Seçilen uzmanlıklardan biri bulunamadı.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        var kullanici = new ApplicationUser
        {
            UserName = girdi.Email.Trim(),
            Email = girdi.Email.Trim(),
            EmailConfirmed = true,
            Ad = girdi.Ad.Trim(),
            Soyad = girdi.Soyad.Trim()
        };

        var kullaniciSonucu = await _userManager.CreateAsync(kullanici, girdi.Sifre);
        if (!kullaniciSonucu.Succeeded)
        {
            await transaction.RollbackAsync();
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, IdentityHatalari(kullaniciSonucu));
        }

        var rolSonucu = await _userManager.AddToRoleAsync(kullanici, Roller.Veteriner);
        if (!rolSonucu.Succeeded)
        {
            await transaction.RollbackAsync();
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, IdentityHatalari(rolSonucu));
        }

        var veteriner = new Veteriner
        {
            UserId = kullanici.Id,
            KlinikId = girdi.KlinikId,
            Unvan = Temizle(girdi.Unvan),
            IsActive = true,
            Uzmanliklar = uzmanliklar
        };
        _db.Veterinerler.Add(veteriner);
        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
        return IslemSonucu<int>.Basari(veteriner.Id, "Hekim eklendi.");
    }

    // Hizmetler sadece hekimin kendi kliniğindeki aktif hizmetlerden seçilebilir; burada sunucu da kontrol eder.
    public async Task<IslemSonucu> GuncelleAsync(int id, VeterinerGuncelleGirdisi girdi)
    {
        var veteriner = await _db.Veterinerler
            .Include(v => v.User)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Hizmetler)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var uzmanliklar = await UzmanliklariGetirAsync(girdi.UzmanlikIdleri);
        if (uzmanliklar is null)
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, "Seçilen uzmanlıklardan biri bulunamadı.");
        }

        var hizmetIdleri = girdi.HizmetIdleri.Distinct().ToList();
        var hizmetler = await _db.Hizmetler
            .Where(h => hizmetIdleri.Contains(h.Id) && h.KlinikId == veteriner.KlinikId && h.IsActive)
            .ToListAsync();
        if (hizmetler.Count != hizmetIdleri.Count)
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, "Seçilen hizmetlerden biri bu hekimin kliniğine ait değil.");
        }

        veteriner.User.Ad = girdi.Ad.Trim();
        veteriner.User.Soyad = girdi.Soyad.Trim();
        veteriner.Unvan = Temizle(girdi.Unvan);
        veteriner.IsActive = girdi.IsActive;

        veteriner.Uzmanliklar.Clear();
        foreach (var uzmanlik in uzmanliklar)
        {
            veteriner.Uzmanliklar.Add(uzmanlik);
        }

        veteriner.Hizmetler.Clear();
        foreach (var hizmet in hizmetler)
        {
            veteriner.Hizmetler.Add(hizmet);
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Hekim güncellendi.");
    }

    // Hekim kendi profilinde sadece Unvan'ını değiştirebilir.
    public async Task<IslemSonucu> UnvanGuncelleAsync(KullaniciBaglami ctx, string? unvan)
    {
        if (ctx.VeterinerId is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim kaydı bulunamadı.");
        }

        var veteriner = await _db.Veterinerler.FirstOrDefaultAsync(v => v.Id == ctx.VeterinerId);
        if (veteriner is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim kaydı bulunamadı.");
        }

        veteriner.Unvan = Temizle(unvan);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Unvan güncellendi.");
    }

    public async Task<IslemSonucu> PasifeAlAsync(int id)
    {
        var veteriner = await _db.Veterinerler.FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        veteriner.IsActive = false;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Hekim pasife alındı.");
    }

    public async Task<IslemSonucu> AktifEtAsync(int id)
    {
        var veteriner = await _db.Veterinerler.Include(v => v.Klinik).FirstOrDefaultAsync(v => v.Id == id);
        if (veteriner is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        veteriner.IsActive = true;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari(veteriner.Klinik.IsActive
            ? "Hekim aktif edildi."
            : "Hekim aktif edildi ama kliniği pasif; klinik aktif olana kadar giriş yapamaz ve randevu alamaz.");
    }

    // İstenen id'lerin hepsi varsa liste döner; biri bile yoksa null.
    private async Task<List<Uzmanlik>?> UzmanliklariGetirAsync(IReadOnlyList<int> idler)
    {
        var tekilIdler = idler.Distinct().ToList();
        var uzmanliklar = await _db.Uzmanliklar.Where(u => tekilIdler.Contains(u.Id)).ToListAsync();
        return uzmanliklar.Count == tekilIdler.Count ? uzmanliklar : null;
    }

    private static string? Temizle(string? metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    private static string IdentityHatalari(IdentityResult sonuc) =>
        string.Join(" ", sonuc.Errors.Select(e => e.Description).Distinct()); // aynı e-posta için iki hata gelir, birini yeterli
}
