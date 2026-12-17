using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

// Üyelerin bilgileri ve hayvanları: listeleme, düzenleme, silme. Hayvan düzenleme Hayvanlar sayfasında.
public class UyelerController : AdminControllerBase
{
    private readonly IUyeService _uyeler;

    public UyelerController(IUyeService uyeler)
    {
        _uyeler = uyeler;
    }

    public async Task<IActionResult> Index() => View(await _uyeler.ListeleAsync());

    public async Task<IActionResult> Details([FromRoute] string id)
    {
        var uye = await _uyeler.GetirAsync(id);
        return uye is null ? NotFound() : View(uye);
    }

    public async Task<IActionResult> Edit([FromRoute] string id)
    {
        var uye = await _uyeler.GetirAsync(id);
        return uye is null
            ? NotFound()
            : View(new UyeDuzenleVM { Id = uye.Id, Ad = uye.Ad, Soyad = uye.Soyad, Email = uye.Email, IsActive = uye.IsActive });
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] string id, UyeDuzenleVM vm)
    {
        vm.Id = id;
        if (ModelState.IsValid)
        {
            var sonuc = await _uyeler.GuncelleAsync(id, new UyeGirdisi(vm.Ad, vm.Soyad, vm.Email, vm.IsActive));
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Details), new { id });
            }

            var hata = FormHatasi(sonuc);
            if (hata is not null)
            {
                return hata;
            }
        }

        return View(vm);
    }

    // Onay sayfası, üyenin silineceğini mi yoksa pasife mi alınacağını önceden söyler.
    public async Task<IActionResult> Delete([FromRoute] string id)
    {
        var uye = await _uyeler.GetirAsync(id);
        if (uye is null)
        {
            return NotFound();
        }

        var silinecek = uye.RandevuSayisi == 0;
        var mesaj = silinecek
            ? $"Üyenin hesabı{(uye.Hayvanlar.Count > 0 ? $", {uye.Hayvanlar.Count} evcil hayvanı ve aşı kayıtları" : "")} kalıcı olarak silinecek. Bu işlem geri alınamaz."
            : $"Bu üyenin {uye.RandevuSayisi} randevu kaydı olduğu için hesabı silinmez, pasife alınır: giriş yapamaz, geçmişi ve ödeme kayıtları kalır.";
        if (uye.GelecekRandevuSayisi > 0)
        {
            mesaj += $" Gelecekteki {uye.GelecekRandevuSayisi} randevusu iptal edilmez; gerekiyorsa Randevular sayfasından iptal edin.";
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Üye", Ad = $"{uye.AdSoyad} ({uye.Email})", Mesaj = mesaj, Dugme = silinecek ? "Sil" : "Pasife al"
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] string id) =>
        SonucYonlendir(await _uyeler.SilAsync(id), nameof(Index));

    [HttpPost]
    public async Task<IActionResult> AktifEt([FromRoute] string id) =>
        SonucYonlendir(await _uyeler.AktifEtAsync(id), nameof(Index));
}
