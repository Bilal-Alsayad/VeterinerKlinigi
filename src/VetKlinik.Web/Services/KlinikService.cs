using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record KlinikGirdisi(string Ad, string Adres, string Telefon, bool IsActive = true);

// Çalışma saati formundaki bir satır (haftanın bir günü).
public record CalismaSaatiGirdisi(DayOfWeek Gun, bool Kapali, TimeOnly Acilis, TimeOnly Kapanis);

public record KlinikOzeti(int Id, string Ad, string Adres, string Telefon, bool IsActive, int HekimSayisi, int HizmetSayisi);

public interface IKlinikService
{
    Task<List<KlinikOzeti>> ListeleAsync();
    Task<Klinik?> GetirAsync(int id);
    Task<IslemSonucu<int>> OlusturAsync(KlinikGirdisi girdi);
    Task<IslemSonucu> GuncelleAsync(int id, KlinikGirdisi girdi);
    Task<IslemSonucu> PasifeAlAsync(int id);
    Task<IslemSonucu> CalismaSaatleriKaydetAsync(int klinikId, IReadOnlyList<CalismaSaatiGirdisi> gunler);
    Task<IslemSonucu> TatilEkleAsync(int klinikId, DateOnly tarih, string? aciklama);
    Task<IslemSonucu> TatilSilAsync(int klinikId, int tatilId);
}

// Klinik CRUD işleri. Sadece Admin kullanır (controller tarafında [Authorize] var).
public class KlinikService : IKlinikService
{
    private readonly AppDbContext _db;

    public KlinikService(AppDbContext db)
    {
        _db = db;
    }

    public Task<List<KlinikOzeti>> ListeleAsync() =>
        _db.Klinikler
            .AsNoTracking()
            .OrderByDescending(k => k.IsActive).ThenBy(k => k.Ad)
            .Select(k => new KlinikOzeti(k.Id, k.Ad, k.Adres, k.Telefon, k.IsActive,
                k.Veterinerler.Count(v => v.IsActive), k.Hizmetler.Count(h => h.IsActive)))
            .ToListAsync();

    public Task<Klinik?> GetirAsync(int id) =>
        _db.Klinikler
            .AsNoTracking()
            .Include(k => k.CalismaSaatleri)
            .Include(k => k.Tatiller)
            .FirstOrDefaultAsync(k => k.Id == id);

    public async Task<IslemSonucu<int>> OlusturAsync(KlinikGirdisi girdi)
    {
        var klinik = new Klinik { IsActive = true };
        Doldur(klinik, girdi);
        _db.Klinikler.Add(klinik);
        await _db.SaveChangesAsync();
        return IslemSonucu<int>.Basari(klinik.Id, "Klinik eklendi.");
    }

    public async Task<IslemSonucu> GuncelleAsync(int id, KlinikGirdisi girdi)
    {
        var klinik = await _db.Klinikler.FirstOrDefaultAsync(k => k.Id == id);
        if (klinik is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Klinik bulunamadı.");
        }

        Doldur(klinik, girdi);
        klinik.IsActive = girdi.IsActive;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Klinik güncellendi.");
    }

    // Klinik silinmez, pasife alınır (geçmiş randevular bozulmasın).
    public async Task<IslemSonucu> PasifeAlAsync(int id)
    {
        var klinik = await _db.Klinikler.FirstOrDefaultAsync(k => k.Id == id);
        if (klinik is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Klinik bulunamadı.");
        }

        klinik.IsActive = false;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Klinik pasife alındı.");
    }

    // 7 günün hepsi tek formda gelir. Kapalı günün satırı silinir (satır yok = kapalı).
    public async Task<IslemSonucu> CalismaSaatleriKaydetAsync(int klinikId, IReadOnlyList<CalismaSaatiGirdisi> gunler)
    {
        var klinik = await _db.Klinikler.Include(k => k.CalismaSaatleri).FirstOrDefaultAsync(k => k.Id == klinikId);
        if (klinik is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Klinik bulunamadı.");
        }

        if (gunler.GroupBy(g => g.Gun).Any(grup => grup.Count() > 1))
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, "Aynı gün birden fazla kez gönderildi.");
        }

        foreach (var gun in gunler.Where(g => !g.Kapali))
        {
            if (gun.Kapanis <= gun.Acilis)
            {
                return IslemSonucu.Hata(HataTuru.Gecersiz, $"{ZamanKurallari.GunAdi(gun.Gun)}: kapanış saati açılış saatinden sonra olmalı.");
            }
        }

        // Unique index (KlinikId, Gun) yüzünden sil-ekle yapmıyoruz; var olan satırı güncelliyoruz.
        foreach (var gun in gunler)
        {
            var satir = klinik.CalismaSaatleri.FirstOrDefault(s => s.Gun == gun.Gun);
            if (gun.Kapali)
            {
                if (satir is not null)
                {
                    _db.KlinikCalismaSaatleri.Remove(satir);
                }
            }
            else if (satir is null)
            {
                klinik.CalismaSaatleri.Add(new KlinikCalismaSaati { Gun = gun.Gun, Acilis = gun.Acilis, Kapanis = gun.Kapanis });
            }
            else
            {
                satir.Acilis = gun.Acilis;
                satir.Kapanis = gun.Kapanis;
            }
        }

        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Çalışma saatleri kaydedildi.");
    }

    public async Task<IslemSonucu> TatilEkleAsync(int klinikId, DateOnly tarih, string? aciklama)
    {
        if (!await _db.Klinikler.AnyAsync(k => k.Id == klinikId))
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Klinik bulunamadı.");
        }

        if (await _db.KlinikTatilleri.AnyAsync(t => t.KlinikId == klinikId && t.Tarih == tarih))
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu tarih için zaten tatil tanımlı.");
        }

        _db.KlinikTatilleri.Add(new KlinikTatil
        {
            KlinikId = klinikId,
            Tarih = tarih,
            Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim()
        });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Tatil günü eklendi.");
    }

    public async Task<IslemSonucu> TatilSilAsync(int klinikId, int tatilId)
    {
        // Tatil, URL'deki klinike ait değilse 404: id'yi değiştirerek başka klinikten silme olmaz.
        var tatil = await _db.KlinikTatilleri.FirstOrDefaultAsync(t => t.Id == tatilId && t.KlinikId == klinikId);
        if (tatil is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Tatil kaydı bulunamadı.");
        }

        _db.KlinikTatilleri.Remove(tatil);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Tatil günü silindi.");
    }

    private static void Doldur(Klinik klinik, KlinikGirdisi girdi)
    {
        klinik.Ad = girdi.Ad.Trim();
        klinik.Adres = girdi.Adres.Trim();
        klinik.Telefon = girdi.Telefon.Trim();
    }
}
