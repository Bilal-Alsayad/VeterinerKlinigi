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

// Ödeme kaydı: tamamlanan ve ücreti alınan bir randevu. Tutar, randevu alındığı andaki ücrettir.
public record OdemeKaydi(
    int RandevuId,
    DateTime Tarih,
    string HizmetAdi,
    string HayvanAdi,
    string SahipAdSoyad,
    string HekimAdSoyad,
    string KlinikAdi,
    decimal Tutar);

// İki raporu da sadece Admin görebilir. Tarihler randevu gününe göredir, bitiş günü dahildir.
public interface IRaporService
{
    // Yönetici sayfası: her ödeme ayrı satır, en yeniden eskiye.
    Task<IslemSonucu<IReadOnlyList<OdemeKaydi>>> OdemeKayitlariAsync(
        DateOnly? baslangic, DateOnly? bitis, int? klinikId, KullaniciBaglami ctx);

    // REST API: hizmet başına toplamlar.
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

    public async Task<IslemSonucu<IReadOnlyList<OdemeKaydi>>> OdemeKayitlariAsync(
        DateOnly? baslangic, DateOnly? bitis, int? klinikId, KullaniciBaglami ctx)
    {
        var kontrol = Kontrol(baslangic, bitis, ctx);
        if (!kontrol.Basarili)
        {
            return IslemSonucu<IReadOnlyList<OdemeKaydi>>.Hata(kontrol);
        }

        var kayitlar = await Filtrele(baslangic, bitis, klinikId)
            .Where(r => r.Durum == RandevuDurumu.Tamamlandi && r.Ucret > 0)
            .OrderByDescending(r => r.Baslangic).ThenByDescending(r => r.Id)
            .Select(r => new OdemeKaydi(
                r.Id, r.Baslangic, r.Hizmet.Ad, r.EvcilHayvan.Ad,
                r.EvcilHayvan.Sahip.Ad + " " + r.EvcilHayvan.Sahip.Soyad,
                r.Veteriner.User.Ad + " " + r.Veteriner.User.Soyad,
                r.Hizmet.Klinik.Ad, r.Ucret))
            .ToListAsync();

        return IslemSonucu<IReadOnlyList<OdemeKaydi>>.Basari(kayitlar);
    }

    public async Task<IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>> HizmetRaporuAsync(
        DateOnly? baslangic, DateOnly? bitis, int? klinikId, KullaniciBaglami ctx)
    {
        var kontrol = Kontrol(baslangic, bitis, ctx);
        if (!kontrol.Basarili)
        {
            return IslemSonucu<IReadOnlyList<HizmetRaporSatiri>>.Hata(kontrol);
        }

        // Gruplama ve toplamlar veritabanında yapılır; sıralama az sayıda satır olduğu için bellekte.
        var gruplar = await Filtrele(baslangic, bitis, klinikId)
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

    private static IslemSonucu Kontrol(DateOnly? baslangic, DateOnly? bitis, KullaniciBaglami ctx)
    {
        if (!ctx.IsAdmin)
        {
            return IslemSonucu.Hata(HataTuru.Yasak, "Bu raporu sadece yönetici görebilir.");
        }

        return baslangic > bitis
            ? IslemSonucu.Hata(HataTuru.Gecersiz, "Başlangıç tarihi bitiş tarihinden sonra olamaz.")
            : IslemSonucu.Basari();
    }

    private IQueryable<Randevu> Filtrele(DateOnly? baslangic, DateOnly? bitis, int? klinikId)
    {
        var sorgu = _db.Randevular.AsNoTracking();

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

        return sorgu;
    }
}
