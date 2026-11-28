using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

// Ciro sadece Tamamlandi randevuların (randevu anındaki) ücretinden hesaplanır.
public record HizmetRaporSatiri(
    int HizmetId,
    string HizmetAdi,
    string KlinikAdi,
    int Toplam,
    int Bekliyor,
    int Onaylandi,
    int Reddedildi,
    int Tamamlandi,
    int Iptal,
    decimal Ciro);

public interface IRaporService
{
    // Sadece Admin görebilir.
    Task<IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>> HizmetRaporuAsync(
        DateOnly? baslangic, DateOnly? bitis, int? klinikId, KullaniciBaglami ctx);
}

public class RaporService : IRaporService
{
    private readonly AppDbContext _db;

    public RaporService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>> HizmetRaporuAsync(
        DateOnly? baslangic, DateOnly? bitis, int? klinikId, KullaniciBaglami ctx)
    {
        if (!ctx.IsAdmin)
        {
            return IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>.Hata(HataTuru.Yasak, "Bu raporu sadece yönetici görebilir.");
        }

        if (baslangic > bitis)
        {
            return IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>.Hata(HataTuru.Gecersiz, "Başlangıç tarihi bitiş tarihinden sonra olamaz.");
        }

        var sorgu = _db.Randevular.AsQueryable();

        if (baslangic is DateOnly bas)
        {
            var basZamani = bas.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= basZamani);
        }

        if (bitis is DateOnly bit)
        {
            // Bitiş günü dahil: ertesi günün başlangıcından önce.
            var bitZamani = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic < bitZamani);
        }

        if (klinikId is int klinik)
        {
            sorgu = sorgu.Where(r => r.Hizmet.KlinikId == klinik);
        }

        // Gruplama ve toplamlar veritabanında yapılır; sıralama az sayıda satır olduğu için bellekte.
        var gruplar = await sorgu
            .GroupBy(r => new { r.HizmetId, HizmetAdi = r.Hizmet.Ad, KlinikAdi = r.Hizmet.Klinik.Ad })
            .Select(g => new
            {
                g.Key.HizmetId,
                g.Key.HizmetAdi,
                g.Key.KlinikAdi,
                Toplam = g.Count(),
                Bekliyor = g.Count(r => r.Durum == RandevuDurumu.Bekliyor),
                Onaylandi = g.Count(r => r.Durum == RandevuDurumu.Onaylandi),
                Reddedildi = g.Count(r => r.Durum == RandevuDurumu.Reddedildi),
                Tamamlandi = g.Count(r => r.Durum == RandevuDurumu.Tamamlandi),
                Iptal = g.Count(r => r.Durum == RandevuDurumu.Iptal),
                Ciro = g.Sum(r => r.Durum == RandevuDurumu.Tamamlandi ? r.Ucret : 0m)
            })
            .ToListAsync();

        var satirlar = gruplar
            .OrderByDescending(g => g.Ciro)
            .ThenBy(g => g.HizmetAdi)
            .Select(g => new HizmetRaporSatiri(g.HizmetId, g.HizmetAdi, g.KlinikAdi, g.Toplam,
                g.Bekliyor, g.Onaylandi, g.Reddedildi, g.Tamamlandi, g.Iptal, g.Ciro))
            .ToList();

        return IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>.Basari(satirlar);
    }
}
