using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Hekim ve admin için hayvan sayfaları (Layout B).
// Hekim: sadece randevusu olan hastalarını görür. Admin: hepsini görür ve düzenler. Kurallar serviste.
[Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
public class HayvanlarController : PanelControllerBase
{
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly ITurService _turler;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public HayvanlarController(IEvcilHayvanService hayvanlar, ITurService turler, IKullaniciBaglamiSaglayici baglam)
    {
        _hayvanlar = hayvanlar;
        _turler = turler;
        _baglam = baglam;
    }

    public async Task<IActionResult> Index() => View(await _hayvanlar.ListeleAsync((await _baglam.GetirAsync())!));

    public async Task<IActionResult> Detay([FromRoute] int id)
    {
        var sonuc = await _hayvanlar.DetayGetirAsync(id, (await _baglam.GetirAsync())!);
        return sonuc.Basarili ? View(sonuc.Veri) : FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? NotFound();
    }

    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Duzenle([FromRoute] int id)
    {
        var sonuc = await _hayvanlar.DuzenlemeGetirAsync(id, (await _baglam.GetirAsync())!);
        if (!sonuc.Basarili)
        {
            return FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? NotFound();
        }

        var g = sonuc.Veri!.Girdi;
        var vm = new HayvanFormVM
        {
            Id = id, Ad = g.Ad, TurId = g.TurId, Irk = g.Irk, DogumTarihi = g.DogumTarihi, Kilo = g.Kilo, IsActive = g.IsActive,
            MevcutFotoYolu = sonuc.Veri.FotoYolu, Controller = "Hayvanlar", AktiflikGoster = true
        };
        await TurleriYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Duzenle([FromRoute] int id, HayvanFormVM vm)
    {
        vm.Id = id;
        var ctx = (await _baglam.GetirAsync())!;
        if (ModelState.IsValid)
        {
            var girdi = new HayvanGirdisi(vm.Ad, vm.TurId!.Value, vm.Irk, vm.DogumTarihi!.Value, vm.Kilo!.Value, vm.IsActive);
            var sonuc = await _hayvanlar.GuncelleAsync(id, girdi, vm.Foto.FotoGirdisineCevir(), ctx);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Detay), new { id });
            }

            var hata = FormHatasi(sonuc);
            if (hata is not null)
            {
                return hata;
            }
        }

        var mevcut = await _hayvanlar.DuzenlemeGetirAsync(id, ctx);
        if (!mevcut.Basarili)
        {
            return NotFound();
        }

        vm.MevcutFotoYolu = mevcut.Veri!.FotoYolu;
        vm.Controller = "Hayvanlar";
        vm.AktiflikGoster = true;
        await TurleriYukleAsync(vm);
        return View("Form", vm);
    }

    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Sil([FromRoute] int id)
    {
        var sonuc = await _hayvanlar.DetayGetirAsync(id, (await _baglam.GetirAsync())!);
        if (!sonuc.Basarili)
        {
            return NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Evcil hayvan",
            Ad = $"{sonuc.Veri!.Ad} ({sonuc.Veri.SahipAdSoyad})",
            Mesaj = "Bu hayvan pasife alınacak. Geçmiş randevu ve aşı kayıtları silinmez.",
            Dugme = "Pasife al"
        });
    }

    [HttpPost, ActionName("Sil")]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> SilOnayla([FromRoute] int id) =>
        SonucYonlendir(await _hayvanlar.PasifeAlAsync(id, (await _baglam.GetirAsync())!), nameof(Index));

    private async Task TurleriYukleAsync(HayvanFormVM vm) =>
        vm.Turler = (await _turler.ListeleAsync())
            .Select(t => new SelectListItem(t.Ad, t.Id.ToString(), t.Id == vm.TurId))
            .ToList();
}
