using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class TurlerController : AdminControllerBase
{
    private readonly ITurService _turler;
    private readonly IUzmanlikService _uzmanliklar;

    public TurlerController(ITurService turler, IUzmanlikService uzmanliklar)
    {
        _turler = turler;
        _uzmanliklar = uzmanliklar;
    }

    public async Task<IActionResult> Index() => View(await _turler.ListeleAsync());

    public async Task<IActionResult> Create()
    {
        var vm = new TurFormVM();
        await UzmanliklariYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(TurFormVM vm)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _turler.OlusturAsync(vm.Ad, vm.GerekliUzmanlikId);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Index));
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        await UzmanliklariYukleAsync(vm);
        return View("Form", vm);
    }

    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var tur = await _turler.GetirAsync(id);
        if (tur is null)
        {
            return NotFound();
        }

        var vm = new TurFormVM { Id = tur.Id, Ad = tur.Ad, GerekliUzmanlikId = tur.GerekliUzmanlikId };
        await UzmanliklariYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, TurFormVM vm)
    {
        vm.Id = id;
        if (ModelState.IsValid)
        {
            var sonuc = await _turler.GuncelleAsync(id, vm.Ad, vm.GerekliUzmanlikId);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Index));
            }

            var hata = FormHatasi(sonuc);
            if (hata is not null)
            {
                return hata;
            }
        }

        await UzmanliklariYukleAsync(vm);
        return View("Form", vm);
    }

    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var tur = await _turler.GetirAsync(id);
        if (tur is null)
        {
            return NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Tür",
            Ad = tur.Ad,
            Mesaj = "Bu tür kalıcı olarak silinecek. Evcil hayvanlar tarafından kullanılıyorsa silinemez."
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id) =>
        SonucYonlendir(await _turler.SilAsync(id), nameof(Index));

    private async Task UzmanliklariYukleAsync(TurFormVM vm) =>
        vm.Uzmanliklar = (await _uzmanliklar.ListeleAsync())
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString(), u.Id == vm.GerekliUzmanlikId))
            .ToList();
}
