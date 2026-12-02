using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class UzmanliklarController : AdminControllerBase
{
    private readonly IUzmanlikService _uzmanliklar;

    public UzmanliklarController(IUzmanlikService uzmanliklar)
    {
        _uzmanliklar = uzmanliklar;
    }

    public async Task<IActionResult> Index() => View(await _uzmanliklar.ListeleAsync());

    public IActionResult Create() => View("Form", new UzmanlikFormVM());

    [HttpPost]
    public async Task<IActionResult> Create(UzmanlikFormVM vm)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", vm);
        }

        var sonuc = await _uzmanliklar.OlusturAsync(vm.Ad);
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Index));
        }

        return FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? View("Form", vm);
    }

    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var uzmanlik = await _uzmanliklar.GetirAsync(id);
        return uzmanlik is null ? NotFound() : View("Form", new UzmanlikFormVM { Id = uzmanlik.Id, Ad = uzmanlik.Ad });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, UzmanlikFormVM vm)
    {
        vm.Id = id;
        if (!ModelState.IsValid)
        {
            return View("Form", vm);
        }

        var sonuc = await _uzmanliklar.GuncelleAsync(id, vm.Ad);
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Index));
        }

        return FormHatasi(sonuc) ?? View("Form", vm);
    }

    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var uzmanlik = await _uzmanliklar.GetirAsync(id);
        if (uzmanlik is null)
        {
            return NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Uzmanlık",
            Ad = uzmanlik.Ad,
            Mesaj = "Bu uzmanlık kalıcı olarak silinecek. Hekim veya türler tarafından kullanılıyorsa silinemez."
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id) =>
        SonucYonlendir(await _uzmanliklar.SilAsync(id), nameof(Index));
}
