using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Admin ve hekim panelinin ortak yardımcıları. Controller'lar sadece servis sonucunu sayfaya çevirir.
public abstract class PanelControllerBase : Controller
{
    // Form sayfasında servis hatası varsa: Bulunamadi -> 404, Yasak -> 403,
    // diğerleri ModelState'e eklenir ve null döner (controller formu yeniden gösterir).
    protected IActionResult? FormHatasi(IslemSonucu sonuc) => FormHatasi(sonuc.HataTuru, sonuc.Mesaj);

    protected IActionResult? FormHatasi(HataTuru? tur, string mesaj)
    {
        switch (tur)
        {
            case HataTuru.Bulunamadi:
                return NotFound();
            case HataTuru.Yasak:
                return Forbid();
            default:
                ModelState.AddModelError(string.Empty, mesaj);
                return null;
        }
    }

    // Form göstermeyen işlemler (silme, tatil ekleme vb.): mesajı TempData'ya koyup sayfaya geri döner.
    protected IActionResult SonucYonlendir(IslemSonucu sonuc, string action, object? routeValues = null, string? controller = null)
    {
        if (sonuc.Basarili)
        {
            TempData["Basari"] = sonuc.Mesaj;
        }
        else if (sonuc.HataTuru == HataTuru.Bulunamadi)
        {
            return NotFound();
        }
        else if (sonuc.HataTuru == HataTuru.Yasak)
        {
            return Forbid();
        }
        else
        {
            TempData["Hata"] = sonuc.Mesaj;
        }

        return RedirectToAction(action, controller, routeValues);
    }

    // Küçük "ekle" formlarında doğrulama başarısızsa ilk hata mesajı.
    protected string IlkModelHatasi() =>
        ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage).FirstOrDefault(m => !string.IsNullOrEmpty(m))
        ?? "Form bilgileri geçersiz.";
}
