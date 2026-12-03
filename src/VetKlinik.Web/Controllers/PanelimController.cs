using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Üyenin ana sayfası: hayvan sayısı, yaklaşan randevular ve aşı uyarıları (E3).
[Authorize(Roles = Roller.Uye)]
public class PanelimController : Controller
{
    private readonly IRandevuService _randevular;
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly IAsiService _asi;
    private readonly IKullaniciBaglamiSaglayici _baglam;
    private readonly ISaat _saat;
    private readonly UserManager<ApplicationUser> _kullanicilar;

    public PanelimController(IRandevuService randevular, IEvcilHayvanService hayvanlar, IAsiService asi,
        IKullaniciBaglamiSaglayici baglam, ISaat saat, UserManager<ApplicationUser> kullanicilar)
    {
        _kullanicilar = kullanicilar;
        _randevular = randevular;
        _hayvanlar = hayvanlar;
        _asi = asi;
        _baglam = baglam;
        _saat = saat;
    }

    public async Task<IActionResult> Index()
    {
        var ctx = (await _baglam.GetirAsync())!;
        var simdi = _saat.Simdi;

        var hayvanlar = await _hayvanlar.ListeleAsync(ctx);
        var randevular = (await _randevular.ListeleAsync(new RandevuFiltresi(), ctx)).Veri!;

        // Yaklaşan: henüz bitmemiş ve iptal/red edilmemiş randevular.
        var yaklasan = randevular
            .Where(r => r.Bitis >= simdi && r.Durum is RandevuDurumu.Bekliyor or RandevuDurumu.Onaylandi)
            .OrderBy(r => r.Baslangic)
            .Select(r => RandevuSatiri.Olustur(r, ctx, _randevular))
            .ToList();

        var vm = new PanelimVM
        {
            Ad = (await _kullanicilar.GetUserAsync(User))?.Ad ?? "",
            Tarih = DateOnly.FromDateTime(simdi),
            HayvanSayisi = hayvanlar.Count,
            HayvanAdlari = string.Join(", ", hayvanlar.Select(h => h.Ad)),
            Yaklasan = yaklasan,
            AsiUyarilari = await _asi.UyarilariGetirAsync(ctx)
        };
        return View(vm);
    }
}
