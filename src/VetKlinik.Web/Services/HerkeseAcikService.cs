using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record KlinikKarti(int Id, string Ad, string Adres, string Telefon, bool SuAnAcik, string BugunMetni, IReadOnlyList<string> Hizmetler);

public record AnaSayfaVerisi(IReadOnlyList<KlinikKarti> Klinikler, int AktifKlinikSayisi, int AktifHekimSayisi);

public record GunSatiri(DayOfWeek Gun, string Metin, bool Bugun);

public record TatilSatiri(DateOnly Tarih, string? Aciklama);

public record HekimKarti(string AdSoyad, string? Unvan, IReadOnlyList<string> Uzmanliklar, int HizmetSayisi);

public record KlinikSayfasi(
    int Id, string Ad, string Adres, string Telefon, bool SuAnAcik,
    IReadOnlyList<GunSatiri> Saatler, IReadOnlyList<TatilSatiri> Tatiller,
    IReadOnlyList<HizmetDto> Hizmetler, IReadOnlyList<HekimKarti> Hekimler);

public interface IHerkeseAcikService
{
    Task<AnaSayfaVerisi> AnaSayfaAsync();

    // Klinik yoksa veya pasifse Bulunamadi.
    Task<IslemSonucu<KlinikSayfasi>> KlinikGetirAsync(int id);
}

// Giriş gerektirmeyen sayfaların verisi (ana sayfa, klinik detayı). Sadece aktif kayıtlar görünür.
public class HerkeseAcikService : IHerkeseAcikService
{
    private readonly AppDbContext _db;
    private readonly ISaat _saat;

    public HerkeseAcikService(AppDbContext db, ISaat saat)
    {
        _db = db;
        _saat = saat;
    }

    public async Task<AnaSayfaVerisi> AnaSayfaAsync()
    {
        var klinikler = await _db.Klinikler
            .AsNoTracking()
            .Where(k => k.IsActive)
            .Include(k => k.CalismaSaatleri)
            .Include(k => k.Tatiller)
            .Include(k => k.Hizmetler.Where(h => h.IsActive))
            .AsSplitQuery()
            .OrderBy(k => k.Ad)
            .ToListAsync();

        var hekimSayisi = await _db.Veterinerler.CountAsync(v => v.IsActive && v.Klinik.IsActive);

        var kartlar = klinikler
            .Select(k =>
            {
                var (acik, bugunMetni) = BugunDurumu(k);
                return new KlinikKarti(k.Id, k.Ad, k.Adres, k.Telefon, acik, bugunMetni,
                    k.Hizmetler.Select(h => h.Ad).OrderBy(ad => ad).ToList());
            })
            .ToList();

        return new AnaSayfaVerisi(kartlar, kartlar.Count, hekimSayisi);
    }

    public async Task<IslemSonucu<KlinikSayfasi>> KlinikGetirAsync(int id)
    {
        var klinik = await _db.Klinikler
            .AsNoTracking()
            .Include(k => k.CalismaSaatleri)
            .Include(k => k.Tatiller)
            .Include(k => k.Hizmetler.Where(h => h.IsActive))
            .AsSplitQuery()
            .FirstOrDefaultAsync(k => k.Id == id && k.IsActive);
        if (klinik is null)
        {
            return IslemSonucu<KlinikSayfasi>.Hata(HataTuru.Bulunamadi, "Klinik bulunamadı.");
        }

        var hekimler = await _db.Veterinerler
            .AsNoTracking()
            .Where(v => v.KlinikId == id && v.IsActive)
            .OrderBy(v => v.User.Ad).ThenBy(v => v.User.Soyad)
            .Select(v => new
            {
                v.User.Ad,
                v.User.Soyad,
                v.Unvan,
                Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList(),
                HizmetSayisi = v.Hizmetler.Count(h => h.IsActive)
            })
            .ToListAsync();

        var bugun = DateOnly.FromDateTime(_saat.Simdi);

        // Haftanın 7 günü Pazartesi'den başlar; satırı olmayan gün "Kapalı".
        var saatler = ZamanKurallari.HaftaSirasi
            .Select(gun => new GunSatiri(gun, SaatMetni(klinik.CalismaSaatleri.FirstOrDefault(s => s.Gun == gun)), gun == bugun.DayOfWeek))
            .ToList();

        return IslemSonucu<KlinikSayfasi>.Basari(new KlinikSayfasi(
            klinik.Id, klinik.Ad, klinik.Adres, klinik.Telefon, BugunDurumu(klinik).Acik,
            saatler,
            klinik.Tatiller.Where(t => t.Tarih >= bugun).OrderBy(t => t.Tarih)
                .Select(t => new TatilSatiri(t.Tarih, t.Aciklama)).ToList(),
            klinik.Hizmetler.OrderBy(h => h.Ad)
                .Select(h => new HizmetDto(h.Id, h.Ad, h.Aciklama, h.SureDakika, h.Ucret)).ToList(),
            hekimler.Select(h => new HekimKarti($"{h.Ad} {h.Soyad}", h.Unvan, h.Uzmanliklar, h.HizmetSayisi)).ToList()));
    }

    // "Şu an açık": bugün tatil değil, çalışma satırı var ve saat açılış (dahil) ile kapanış (hariç) arasında.
    // CalismaSaatleri ve Tatiller yüklenmiş olmalı.
    private (bool Acik, string BugunMetni) BugunDurumu(Klinik klinik)
    {
        var simdi = _saat.Simdi;
        var bugun = DateOnly.FromDateTime(simdi);
        if (klinik.Tatiller.Any(t => t.Tarih == bugun))
        {
            return (false, "Tatil");
        }

        var satir = klinik.CalismaSaatleri.FirstOrDefault(s => s.Gun == bugun.DayOfWeek);
        var saat = TimeOnly.FromDateTime(simdi);
        var acik = satir is not null && saat >= satir.Acilis && saat < satir.Kapanis;
        return (acik, SaatMetni(satir));
    }

    private static string SaatMetni(KlinikCalismaSaati? satir) =>
        satir is null ? "Kapalı" : $"{satir.Acilis:HH\\:mm}–{satir.Kapanis:HH\\:mm}";
}
