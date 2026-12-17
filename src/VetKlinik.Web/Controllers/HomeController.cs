using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Giriş gerektirmeyen sayfalar: ana sayfa (klinikler ve hizmetleri) ve klinik detayı.
public class HomeController : Controller
{
    private readonly IHerkeseAcikService _vitrin;
    private readonly IBosSaatPanosuService _pano;

    public HomeController(IHerkeseAcikService vitrin, IBosSaatPanosuService pano)
    {
        _vitrin = vitrin;
        _pano = pano;
    }

    public async Task<IActionResult> Index() =>
        View(new AnaSayfaVM(await _vitrin.AnaSayfaAsync(), await _pano.BugunYerVarMiAsync(), await _pano.HekimleriGetirAsync()));

    public async Task<IActionResult> Klinik([FromRoute] int id)
    {
        var sonuc = await _vitrin.KlinikGetirAsync(id);
        return sonuc.Basarili ? View(sonuc.Veri) : NotFound();
    }

    // Hata sayfası POST isteklerinden sonra da gösterilebilmeli, bu yüzden token istemez.
    [IgnoreAntiforgeryToken]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
