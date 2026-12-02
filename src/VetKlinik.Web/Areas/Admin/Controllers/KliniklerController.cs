using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class KliniklerController : AdminControllerBase
{
    private readonly IKlinikService _klinikler;

    public KliniklerController(IKlinikService klinikler)
    {
        _klinikler = klinikler;
    }

    public async Task<IActionResult> Index() => View(await _klinikler.ListeleAsync());

    public async Task<IActionResult> Details([FromRoute] int id)
    {
        var klinik = await _klinikler.GetirAsync(id);
        return klinik is null ? NotFound() : View(klinik);
    }

    public IActionResult Create() => View("Form", new KlinikFormVM());

    [HttpPost]
    public async Task<IActionResult> Create(KlinikFormVM vm)
    {
        if (!ModelState.IsValid)
        {
            return View("Form", vm);
        }

        var sonuc = await _klinikler.OlusturAsync(new KlinikGirdisi(vm.Ad, vm.Adres, vm.Telefon));
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Details), new { id = sonuc.Veri });
        }

        return FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? View("Form", vm);
    }

    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var klinik = await _klinikler.GetirAsync(id);
        if (klinik is null)
        {
            return NotFound();
        }

        return View("Form", new KlinikFormVM
        {
            Id = klinik.Id, Ad = klinik.Ad, Adres = klinik.Adres, Telefon = klinik.Telefon, IsActive = klinik.IsActive
        });
    }

    // Kayıt numarası formdaki gizli alandan değil adresten (route) alınır; oynanırsa etkisi olmaz.
    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, KlinikFormVM vm)
    {
        vm.Id = id;
        if (!ModelState.IsValid)
        {
            return View("Form", vm);
        }

        var sonuc = await _klinikler.GuncelleAsync(id, new KlinikGirdisi(vm.Ad, vm.Adres, vm.Telefon, vm.IsActive));
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Details), new { id });
        }

        return FormHatasi(sonuc) ?? View("Form", vm);
    }

    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var klinik = await _klinikler.GetirAsync(id);
        if (klinik is null)
        {
            return NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Klinik",
            Ad = klinik.Ad,
            Mesaj = "Bu klinik pasife alınacak. Geçmiş randevular silinmez.",
            Dugme = "Pasife al"
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id) =>
        SonucYonlendir(await _klinikler.PasifeAlAsync(id), nameof(Index));

    public async Task<IActionResult> CalismaSaatleri([FromRoute] int id)
    {
        var klinik = await _klinikler.GetirAsync(id);
        if (klinik is null)
        {
            return NotFound();
        }

        // 7 satır: kayıtlı günler dolu gelir, kaydı olmayan gün "Kapalı" işaretli gelir.
        var vm = new CalismaSaatleriVM { KlinikId = klinik.Id, KlinikAd = klinik.Ad };
        foreach (var gun in ZamanKurallari.HaftaSirasi)
        {
            var kayit = klinik.CalismaSaatleri.FirstOrDefault(s => s.Gun == gun);
            vm.Gunler.Add(kayit is null
                ? new CalismaGunuVM { Gun = gun, Kapali = true }
                : new CalismaGunuVM { Gun = gun, Acilis = kayit.Acilis, Kapanis = kayit.Kapanis });
        }

        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> CalismaSaatleri([FromRoute] int id, CalismaSaatleriVM vm)
    {
        vm.KlinikId = id;
        if (!ModelState.IsValid)
        {
            return View(vm);
        }

        // Kapalı günde saatler kullanılmaz; boş gelebilecekleri için varsayılan veriyoruz.
        var gunler = vm.Gunler
            .Select(g => new CalismaSaatiGirdisi(g.Gun, g.Kapali, g.Acilis ?? default, g.Kapanis ?? default))
            .ToList();
        var sonuc = await _klinikler.CalismaSaatleriKaydetAsync(id, gunler);
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
            return RedirectToAction(nameof(Details), new { id });
        }

        return FormHatasi(sonuc) ?? View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> TatilEkle([FromRoute] int id, TatilVM vm)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkModelHatasi();
            return RedirectToAction(nameof(Details), new { id });
        }

        var sonuc = await _klinikler.TatilEkleAsync(id, vm.Tarih!.Value, vm.Aciklama);
        return SonucYonlendir(sonuc, nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> TatilSil([FromRoute] int id, int tatilId) =>
        SonucYonlendir(await _klinikler.TatilSilAsync(id, tatilId), nameof(Details), new { id });
}
