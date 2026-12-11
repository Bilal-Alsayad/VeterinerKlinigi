using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    private const int ListeSiniri = 8;

    private readonly IYonetimOzetiService _ozet;
    private readonly IRandevuService _randevular;
    private readonly IKullaniciBaglamiSaglayici _baglam;
    private readonly ISaat _saat;

    public DashboardController(IYonetimOzetiService ozet, IRandevuService randevular, IKullaniciBaglamiSaglayici baglam, ISaat saat)
    {
        _ozet = ozet;
        _randevular = randevular;
        _baglam = baglam;
        _saat = saat;
    }

    public async Task<IActionResult> Index()
    {
        var ctx = (await _baglam.GetirAsync())!;
        var bugun = DateOnly.FromDateTime(_saat.Simdi);

        var bugunku = (await _randevular.ListeleAsync(new RandevuFiltresi(BaslangicTarihi: bugun, BitisTarihi: bugun), ctx)).Veri!;
        var bekleyen = (await _randevular.ListeleAsync(new RandevuFiltresi(Durum: RandevuDurumu.Bekliyor), ctx)).Veri!;

        return View(new AdminDashboardVM
        {
            Ozet = await _ozet.GetirAsync(),
            Bugun = bugunku.Take(ListeSiniri).Select(r => RandevuSatiri.Olustur(r, ctx, _randevular)).ToList(),
            Bekleyenler = bekleyen.Take(ListeSiniri).Select(r => RandevuSatiri.Olustur(r, ctx, _randevular)).ToList(),
            BekleyenSayisi = bekleyen.Count,
            BugunSayisi = bugunku.Count(r => r.Durum is not (RandevuDurumu.Iptal or RandevuDurumu.Reddedildi))
        });
    }
}
