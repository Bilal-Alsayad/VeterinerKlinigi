using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;

namespace VetKlinik.Web.Services;

public record PanoHekimi(
    int VeterinerId, string AdSoyad, string? Unvan, IReadOnlyList<string> Uzmanliklar,
    int KlinikId, string KlinikAd, int HizmetId, IReadOnlyList<string> Saatler);

// Ana sayfadaki "boş saatler" panosu: en yakın boş saati olan gün ve o gün her hekimin boş saatleri.
public record BosSaatPanosu(DateOnly Tarih, bool Bugun, string HizmetAd, int SureDakika, IReadOnlyList<PanoHekimi> Hekimler);

public record VitrinHekimi(string AdSoyad, string? Unvan, string KlinikAd, int KlinikId, IReadOnlyList<string> Uzmanliklar);

// Ana sayfa görünümünün modeli: klinik kartları, boş saat panosu ve hekim listesi.
public record AnaSayfaVM(AnaSayfaVerisi Veri, BosSaatPanosu? Pano, IReadOnlyList<VitrinHekimi> Hekimler);

public interface IBosSaatPanosuService
{
    // Önümüzdeki 7 gün içinde boş saat yoksa null.
    Task<BosSaatPanosu?> GetirAsync();

    // Aktif kliniklerdeki aktif hekimler ve uzmanlıkları.
    Task<IReadOnlyList<VitrinHekimi>> HekimleriGetirAsync();

    // Ana sayfadan seçilen hekimin adı (randevu formundaki bekleyen seçim için). Aktif değilse null.
    Task<string?> HekimAdiGetirAsync(int veterinerId);
}

// Randevu formu, API ve MCP ile aynı kuralı kullanır (UygunSaatleriGetirAsync); hayvan seçilmediği için tür-uzmanlık filtresi yok.
public class BosSaatPanosuService : IBosSaatPanosuService
{
    private const string VitrinHizmeti = "Muayene";
    private const int BakilacakGun = 7;

    private readonly AppDbContext _db;
    private readonly IRandevuService _randevular;
    private readonly ISaat _saat;

    public BosSaatPanosuService(AppDbContext db, IRandevuService randevular, ISaat saat)
    {
        _db = db;
        _randevular = randevular;
        _saat = saat;
    }

    public async Task<BosSaatPanosu?> GetirAsync()
    {
        // Her aktif klinikten bir hizmet: adı "Muayene" olan, yoksa en kısa süren.
        var hizmetler = await _db.Hizmetler.AsNoTracking()
            .Where(h => h.IsActive && h.Klinik.IsActive)
            .Select(h => new { h.Id, h.Ad, h.SureDakika, h.KlinikId, KlinikAd = h.Klinik.Ad })
            .ToListAsync();

        var secilen = hizmetler
            .GroupBy(h => h.KlinikId)
            .Select(g => g.FirstOrDefault(h => h.Ad == VitrinHizmeti) ?? g.OrderBy(h => h.SureDakika).ThenBy(h => h.Id).First())
            .OrderBy(h => h.KlinikAd)
            .ToList();
        if (secilen.Count == 0)
        {
            return null;
        }

        var bugun = DateOnly.FromDateTime(_saat.Simdi);
        for (var i = 0; i < BakilacakGun; i++)
        {
            var tarih = bugun.AddDays(i);
            var satirlar = new List<PanoHekimi>();
            foreach (var h in secilen)
            {
                var sonuc = await _randevular.UygunSaatleriGetirAsync(h.Id, tarih);
                if (!sonuc.Basarili)
                {
                    continue;
                }

                satirlar.AddRange(sonuc.Veri!.Hekimler
                    .Where(v => v.Saatler.Count > 0)
                    .Select(v => new PanoHekimi(v.VeterinerId, v.AdSoyad, v.Unvan, v.Uzmanliklar, h.KlinikId, h.KlinikAd, h.Id, v.Saatler)));
            }

            if (satirlar.Count > 0)
            {
                var ornek = secilen[0];
                var ad = secilen.All(h => h.Ad == ornek.Ad) ? ornek.Ad : VitrinHizmeti;
                return new BosSaatPanosu(tarih, i == 0, ad, ornek.SureDakika, satirlar);
            }
        }

        return null;
    }

    public async Task<IReadOnlyList<VitrinHekimi>> HekimleriGetirAsync()
    {
        var liste = await _db.Veterinerler.AsNoTracking()
            .Where(v => v.IsActive && v.Klinik.IsActive)
            .OrderBy(v => v.Klinik.Ad).ThenBy(v => v.User.Ad).ThenBy(v => v.User.Soyad)
            .Select(v => new
            {
                v.User.Ad,
                v.User.Soyad,
                v.Unvan,
                KlinikAd = v.Klinik.Ad,
                v.KlinikId,
                Uzmanliklar = v.Uzmanliklar.Select(u => u.Ad).OrderBy(a => a).ToList()
            })
            .ToListAsync();

        return liste.Select(v => new VitrinHekimi($"{v.Ad} {v.Soyad}", v.Unvan, v.KlinikAd, v.KlinikId, v.Uzmanliklar)).ToList();
    }

    public async Task<string?> HekimAdiGetirAsync(int veterinerId)
    {
        var hekim = await _db.Veterinerler.AsNoTracking()
            .Where(v => v.Id == veterinerId && v.IsActive)
            .Select(v => new { v.User.Ad, v.User.Soyad })
            .FirstOrDefaultAsync();
        return hekim is null ? null : $"{hekim.Ad} {hekim.Soyad}";
    }
}
