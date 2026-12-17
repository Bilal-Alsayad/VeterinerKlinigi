using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record UyeHayvani(int Id, string Ad, string TurAd, string Irk, string Yas, bool IsActive);

// GelecekRandevuSayisi: henüz başlamamış, bekleyen veya onaylı randevular.
public record UyeBilgisi(
    string Id, string Ad, string Soyad, string Email, bool IsActive, int RandevuSayisi, int GelecekRandevuSayisi,
    IReadOnlyList<UyeHayvani> Hayvanlar)
{
    public string AdSoyad => $"{Ad} {Soyad}";
}

public record UyeGirdisi(string Ad, string Soyad, string Email, bool IsActive);

public interface IUyeService
{
    Task<List<UyeBilgisi>> ListeleAsync();

    // Kullanıcı yoksa veya üye değilse (hekim, yönetici) null döner.
    Task<UyeBilgisi?> GetirAsync(string id);

    Task<IslemSonucu> GuncelleAsync(string id, UyeGirdisi girdi);

    // Hiç randevusu olmayan üye tamamen silinir; randevusu olan üye pasife alınır.
    Task<IslemSonucu> SilAsync(string id);

    Task<IslemSonucu> AktifEtAsync(string id);
}

// Yönetici için üye işlemleri; sayfası Admin rolüne açıktır. Hekim ve yönetici hesapları burada "yok" sayılır.
public class UyeService : IUyeService
{
    private readonly AppDbContext _db;
    private readonly ISaat _saat;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IFotografService _fotograf;

    public UyeService(AppDbContext db, ISaat saat, UserManager<ApplicationUser> userManager, IFotografService fotograf)
    {
        _db = db;
        _saat = saat;
        _userManager = userManager;
        _fotograf = fotograf;
    }

    public Task<List<UyeBilgisi>> ListeleAsync() => SorgulaAsync(null);

    public async Task<UyeBilgisi?> GetirAsync(string id) => (await SorgulaAsync(id)).SingleOrDefault();

    public async Task<IslemSonucu> GuncelleAsync(string id, UyeGirdisi girdi)
    {
        var uye = await Uyeler().FirstOrDefaultAsync(u => u.Id == id);
        if (uye is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Üye bulunamadı.");
        }

        uye.Ad = girdi.Ad.Trim();
        uye.Soyad = girdi.Soyad.Trim();
        uye.IsActive = girdi.IsActive;
        // Girişte kullanıcı adı olarak e-posta kullanılır; ikisi birlikte değişir.
        uye.Email = girdi.Email.Trim();
        uye.UserName = uye.Email;

        // UserManager aynı e-postayla başka hesap var mı diye de bakar.
        var sonuc = await _userManager.UpdateAsync(uye);
        return sonuc.Succeeded
            ? IslemSonucu.Basari("Üye güncellendi.")
            : IslemSonucu.Hata(HataTuru.Gecersiz, string.Join(" ", sonuc.Errors.Select(e => e.Description).Distinct()));
    }

    public async Task<IslemSonucu> SilAsync(string id)
    {
        var uye = await Uyeler().FirstOrDefaultAsync(u => u.Id == id);
        if (uye is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Üye bulunamadı.");
        }

        // Randevular silinirse muayene geçmişi ve ödeme kayıtları da kaybolur; bu yüzden hesap sadece kapatılır.
        if (await _db.Randevular.AnyAsync(r => r.EvcilHayvan.SahipId == id))
        {
            uye.IsActive = false;
            await _db.SaveChangesAsync();
            return IslemSonucu.Basari("Üyenin randevu geçmişi olduğu için hesabı silinmedi, pasife alındı.");
        }

        var hayvanlar = await _db.EvcilHayvanlar.Include(h => h.AsiKayitlari).Where(h => h.SahipId == id).ToListAsync();
        _db.AsiKayitlari.RemoveRange(hayvanlar.SelectMany(h => h.AsiKayitlari));
        _db.EvcilHayvanlar.RemoveRange(hayvanlar);
        _db.McpTokenleri.RemoveRange(_db.McpTokenleri.Where(t => t.UserId == id));

        try
        {
            // DeleteAsync aynı DbContext'i kaydeder: yukarıdaki silmelerle birlikte ya hepsi olur ya hiçbiri.
            var sonuc = await _userManager.DeleteAsync(uye);
            if (!sonuc.Succeeded)
            {
                return IslemSonucu.Hata(HataTuru.Cakisma, "Üye silinemedi. Sayfayı yenileyip tekrar deneyin.");
            }
        }
        catch (DbUpdateException)
        {
            // Tam bu sırada üye yeni hayvan veya randevu eklediyse veritabanı silmeyi reddeder.
            return IslemSonucu.Hata(HataTuru.Cakisma, "Üye silinemedi. Sayfayı yenileyip tekrar deneyin.");
        }

        foreach (var hayvan in hayvanlar.Where(h => h.FotoYolu is not null))
        {
            _fotograf.Sil(hayvan.FotoYolu);
        }

        return IslemSonucu.Basari("Üye silindi.");
    }

    public async Task<IslemSonucu> AktifEtAsync(string id)
    {
        var uye = await Uyeler().FirstOrDefaultAsync(u => u.Id == id);
        if (uye is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Üye bulunamadı.");
        }

        uye.IsActive = true;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Üye aktif edildi.");
    }

    private IQueryable<ApplicationUser> Uyeler() =>
        from u in _db.Users
        join kr in _db.UserRoles on u.Id equals kr.UserId
        join rol in _db.Roles on kr.RoleId equals rol.Id
        where rol.Name == Roller.Uye
        select u;

    // id boşsa bütün üyeler gelir.
    private async Task<List<UyeBilgisi>> SorgulaAsync(string? id)
    {
        var simdi = _saat.Simdi;

        // Şifre özeti gibi alanlar hiç okunmaz; sadece sayfada gösterilenler seçilir.
        var satirlar = await Uyeler()
            .AsNoTracking()
            .Where(u => id == null || u.Id == id)
            .OrderByDescending(u => u.IsActive).ThenBy(u => u.Ad).ThenBy(u => u.Soyad).ThenBy(u => u.Id)
            .Select(u => new
            {
                u.Id, u.Ad, u.Soyad, u.Email, u.IsActive,
                RandevuSayisi = u.EvcilHayvanlar.SelectMany(h => h.Randevular).Count(),
                GelecekRandevuSayisi = u.EvcilHayvanlar.SelectMany(h => h.Randevular).Count(r => r.Baslangic > simdi
                    && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)),
                Hayvanlar = u.EvcilHayvanlar
                    .OrderBy(h => h.Ad)
                    .Select(h => new { h.Id, h.Ad, TurAd = h.Tur.Ad, h.Irk, h.DogumTarihi, h.IsActive })
                    .ToList()
            })
            .ToListAsync();

        var bugun = DateOnly.FromDateTime(simdi);
        return satirlar
            .Select(u => new UyeBilgisi(u.Id, u.Ad, u.Soyad, u.Email ?? "", u.IsActive, u.RandevuSayisi, u.GelecekRandevuSayisi,
                u.Hayvanlar
                    .Select(h => new UyeHayvani(h.Id, h.Ad, h.TurAd, h.Irk, YasHesabi.Metin(h.DogumTarihi, bugun), h.IsActive))
                    .ToList()))
            .ToList();
    }
}
