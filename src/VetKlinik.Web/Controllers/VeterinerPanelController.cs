using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Hekimin kendi paneli (Layout B). Hekim sadece kendi kaydını görür: id her zaman giriş yapan hekimden gelir.
// Bugün / Randevular / Hastalar sayfaları randevu ekranlarıyla birlikte eklenecek.
[Authorize(Roles = Roller.Veteriner)]
public class VeterinerPanelController : PanelControllerBase
{
    private readonly IVeterinerService _hekimler;
    private readonly IVeterinerTakvimService _takvim;
    private readonly IKullaniciBaglamiSaglayici _baglam;
    private readonly IRandevuService _randevular;
    private readonly ISaat _saat;

    public VeterinerPanelController(IVeterinerService hekimler, IVeterinerTakvimService takvim, IKullaniciBaglamiSaglayici baglam,
        IRandevuService randevular, ISaat saat)
    {
        _randevular = randevular;
        _saat = saat;
        _hekimler = hekimler;
        _takvim = takvim;
        _baglam = baglam;
    }

    // Hekimin ana sayfası "Bugün": bugünkü randevular ve karar bekleyen randevu sayısı.
    public async Task<IActionResult> Index()
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        var bugun = DateOnly.FromDateTime(_saat.Simdi);
        var bugunku = await _randevular.ListeleAsync(new RandevuFiltresi(BaslangicTarihi: bugun, BitisTarihi: bugun), ctx);
        var bekleyen = await _randevular.ListeleAsync(new RandevuFiltresi(Durum: RandevuDurumu.Bekliyor), ctx);

        return View("Bugun", new BugunVM
        {
            Tarih = bugun,
            Bugun = bugunku.Veri!.Select(r => RandevuSatiri.Olustur(r, ctx, _randevular)).ToList(),
            BekleyenSayisi = bekleyen.Veri!.Count
        });
    }

    public async Task<IActionResult> Profil()
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        var hekim = await _hekimler.GetirAsync(ctx.VeterinerId.Value);
        if (hekim is null)
        {
            return NotFound();
        }

        return View(new ProfilVM
        {
            AdSoyad = $"{hekim.User.Ad} {hekim.User.Soyad}",
            Email = hekim.User.Email ?? "",
            KlinikAd = hekim.Klinik.Ad,
            Unvan = hekim.Unvan
        });
    }

    // Hekim sadece Unvan'ını değiştirebilir; formda başka alan yok, gelse de kullanılmaz.
    [HttpPost]
    public async Task<IActionResult> Profil(ProfilVM vm)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        var hekim = await _hekimler.GetirAsync(ctx.VeterinerId.Value);
        if (hekim is null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var sonuc = await _hekimler.UnvanGuncelleAsync(ctx, vm.Unvan);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Profil));
            }

            var hata = FormHatasi(sonuc);
            if (hata is not null)
            {
                return hata;
            }
        }

        vm.AdSoyad = $"{hekim.User.Ad} {hekim.User.Soyad}";
        vm.Email = hekim.User.Email ?? "";
        vm.KlinikAd = hekim.Klinik.Ad;
        return View(vm);
    }

    public async Task<IActionResult> Musaitlik()
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        var sonuc = await _takvim.MusaitlikListeleAsync(ctx.VeterinerId.Value, ctx);
        if (!sonuc.Basarili)
        {
            return NotFound();
        }

        return View(new TakvimBolumuVM<VeterinerMusaitlik, MusaitlikFormVM>
        {
            VeterinerId = ctx.VeterinerId.Value, Area = "", Controller = "VeterinerPanel", Liste = sonuc.Veri!, Form = new()
        });
    }

    [HttpPost]
    public async Task<IActionResult> MusaitlikEkle(MusaitlikFormVM vm)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkModelHatasi();
            return RedirectToAction(nameof(Musaitlik));
        }

        var sonuc = await _takvim.MusaitlikEkleAsync(ctx.VeterinerId.Value, vm.Gun!.Value, vm.Baslangic!.Value, vm.Bitis!.Value, ctx);
        return SonucYonlendir(sonuc, nameof(Musaitlik));
    }

    [HttpPost]
    public async Task<IActionResult> MusaitlikSil(int musaitlikId)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        return SonucYonlendir(await _takvim.MusaitlikSilAsync(ctx.VeterinerId.Value, musaitlikId, ctx), nameof(Musaitlik));
    }

    public async Task<IActionResult> Izinler()
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        var sonuc = await _takvim.IzinListeleAsync(ctx.VeterinerId.Value, ctx);
        if (!sonuc.Basarili)
        {
            return NotFound();
        }

        return View(new TakvimBolumuVM<VeterinerIzin, IzinFormVM>
        {
            VeterinerId = ctx.VeterinerId.Value, Area = "", Controller = "VeterinerPanel", Liste = sonuc.Veri!, Form = new()
        });
    }

    [HttpPost]
    public async Task<IActionResult> IzinEkle(IzinFormVM vm)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkModelHatasi();
            return RedirectToAction(nameof(Izinler));
        }

        var sonuc = await _takvim.IzinEkleAsync(ctx.VeterinerId.Value, vm.Tarih!.Value, vm.Aciklama, ctx);
        return SonucYonlendir(sonuc, nameof(Izinler));
    }

    [HttpPost]
    public async Task<IActionResult> IzinSil(int izinId)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx?.VeterinerId is null)
        {
            return NotFound();
        }

        return SonucYonlendir(await _takvim.IzinSilAsync(ctx.VeterinerId.Value, izinId, ctx), nameof(Izinler));
    }
}
