using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;

namespace VetKlinik.Web.Services;

public record VitrinHekimi(string AdSoyad, string? Unvan, string KlinikAd, int KlinikId, IReadOnlyList<string> Uzmanliklar);

// Ana sayfa görünümünün modeli: klinik kartları, bugün boş saat olup olmadığı ve hekim listesi.
public record AnaSayfaVM(AnaSayfaVerisi Veri, bool BugunYerVar, IReadOnlyList<VitrinHekimi> Hekimler);

public interface IBosSaatPanosuService
{
    // Ana sayfa başlığı ("bugün yer var" / "yakında yer var") için: bugün en az bir boş saat var mı?
    Task<bool> BugunYerVarMiAsync();

    // Aktif kliniklerdeki aktif hekimler ve uzmanlıkları.
    Task<IReadOnlyList<VitrinHekimi>> HekimleriGetirAsync();

    // Randevu formu bağlantısında gelen hekimin adı (formdaki bekleyen seçim için). Aktif değilse null.
    Task<string?> HekimAdiGetirAsync(int veterinerId);
}

// Randevu formu, API ve MCP ile aynı kuralı kullanır (UygunSaatleriGetirAsync); hayvan seçilmediği için tür-uzmanlık filtresi yok.
public class BosSaatPanosuService : IBosSaatPanosuService
{
    private readonly AppDbContext _db;
    private readonly IRandevuService _randevular;
    private readonly ISaat _saat;

    public BosSaatPanosuService(AppDbContext db, IRandevuService randevular, ISaat saat)
    {
        _db = db;
        _randevular = randevular;
        _saat = saat;
    }

    public async Task<bool> BugunYerVarMiAsync()
    {
        var bugun = DateOnly.FromDateTime(_saat.Simdi);

        // Kısa hizmetin boş saat bulma ihtimali yüksek; onlardan başlanır ve ilk boş saatte durulur.
        var hizmetIdleri = await _db.Hizmetler
            .Where(h => h.IsActive && h.Klinik.IsActive)
            .OrderBy(h => h.SureDakika)
            .Select(h => h.Id)
            .ToListAsync();

        foreach (var hizmetId in hizmetIdleri)
        {
            var sonuc = await _randevular.UygunSaatleriGetirAsync(hizmetId, bugun);
            if (sonuc.Basarili && sonuc.Veri!.Hekimler.Any(h => h.Saatler.Count > 0))
            {
                return true;
            }
        }

        return false;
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
