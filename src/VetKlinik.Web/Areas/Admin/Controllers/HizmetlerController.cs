using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class HizmetlerController : AdminControllerBase
{
    private readonly IHizmetService _hizmetler;
    private readonly IKlinikService _klinikler;

    public HizmetlerController(IHizmetService hizmetler, IKlinikService klinikler)
    {
        _hizmetler = hizmetler;
        _klinikler = klinikler;
    }

    public async Task<IActionResult> Index(int? klinikId)
    {
        ViewBag.Klinikler = await KlinikSecenekleriAsync(klinikId);
        ViewBag.KlinikId = klinikId;
        return View(await _hizmetler.ListeleAsync(klinikId));
    }

    public async Task<IActionResult> Details([FromRoute] int id)
    {
        var hizmet = await _hizmetler.GetirAsync(id);
        return hizmet is null ? NotFound() : View(hizmet);
    }

    public async Task<IActionResult> Create(int? klinikId)
    {
        var vm = new HizmetFormVM { KlinikId = klinikId };
        await KlinikleriYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(HizmetFormVM vm)
    {
        if (!ModelState.IsValid)
        {
            await KlinikleriYukleAsync(vm);
            return View("Form", vm);
        }

        var sonuc = await _hizmetler.OlusturAsync(Girdi(vm));
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Index), new { klinikId = vm.KlinikId });
        }

        var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
        await KlinikleriYukleAsync(vm);
        return hata ?? View("Form", vm);
    }

    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var hizmet = await _hizmetler.GetirAsync(id);
        if (hizmet is null)
        {
            return NotFound();
        }

        var vm = new HizmetFormVM
        {
            Id = hizmet.Id, KlinikId = hizmet.KlinikId, Ad = hizmet.Ad, Aciklama = hizmet.Aciklama,
            SureDakika = hizmet.SureDakika, Ucret = hizmet.Ucret, IsActive = hizmet.IsActive
        };
        await KlinikleriYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, HizmetFormVM vm)
    {
        vm.Id = id;
        var mevcut = await _hizmetler.GetirAsync(id);
        if (mevcut is null)
        {
            return NotFound();
        }

        // Klinik düzenlemede değişmez; formdan gelen değeri yok sayıp kayıttakini kullanıyoruz.
        vm.KlinikId = mevcut.KlinikId;
        ModelState.Remove(nameof(vm.KlinikId));

        if (!ModelState.IsValid)
        {
            await KlinikleriYukleAsync(vm);
            return View("Form", vm);
        }

        var sonuc = await _hizmetler.GuncelleAsync(id, Girdi(vm));
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Index), new { klinikId = mevcut.KlinikId });
        }

        var hata = FormHatasi(sonuc);
        await KlinikleriYukleAsync(vm);
        return hata ?? View("Form", vm);
    }

    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var hizmet = await _hizmetler.GetirAsync(id);
        if (hizmet is null)
        {
            return NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Hizmet",
            Ad = $"{hizmet.Ad} ({hizmet.Klinik.Ad})",
            Mesaj = "Bu hizmet pasife alınacak. Eski randevularda adı görünmeye devam eder.",
            Dugme = "Pasife al"
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id) =>
        SonucYonlendir(await _hizmetler.PasifeAlAsync(id), nameof(Index));

    private static HizmetGirdisi Girdi(HizmetFormVM vm) =>
        new(vm.KlinikId!.Value, vm.Ad, vm.Aciklama, vm.SureDakika!.Value, vm.Ucret!.Value, vm.IsActive);

    // Yeni hizmette sadece aktif klinikler, düzenlemede kendi kliniği (değiştirilemez) listelenir.
    private async Task KlinikleriYukleAsync(HizmetFormVM vm)
    {
        vm.KlinikDegistirilebilir = vm.Id == 0;
        var klinikler = await _klinikler.ListeleAsync();
        vm.Klinikler = klinikler
            .Where(k => vm.Id == 0 ? k.IsActive : k.Id == vm.KlinikId)
            .Select(k => new SelectListItem(k.Ad, k.Id.ToString(), k.Id == vm.KlinikId))
            .ToList();
    }

    private async Task<List<SelectListItem>> KlinikSecenekleriAsync(int? secili) =>
        (await _klinikler.ListeleAsync())
            .Select(k => new SelectListItem(k.IsActive ? k.Ad : $"{k.Ad} (pasif)", k.Id.ToString(), k.Id == secili))
            .ToList();
}
