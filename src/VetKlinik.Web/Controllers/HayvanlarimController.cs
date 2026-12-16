using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Üyenin kendi evcil hayvanları (Layout A). Her işlem servis üzerinden, giriş yapan kullanıcının bağlamıyla yapılır:
// başkasının hayvanının id'si yazılırsa servis "bulunamadı" döner ve burada 404 olur.
[Authorize(Roles = Roller.Uye)]
public class HayvanlarimController : PanelControllerBase
{
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly ITurService _turler;
    private readonly IAsiService _asi;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public HayvanlarimController(IEvcilHayvanService hayvanlar, ITurService turler, IAsiService asi, IKullaniciBaglamiSaglayici baglam)
    {
        _hayvanlar = hayvanlar;
        _turler = turler;
        _asi = asi;
        _baglam = baglam;
    }

    // Navbar rozetiyle aynı uyarılar: geciken aşısı olan hayvan kırmızı, sadece yaklaşan aşısı olan sarı görünür.
    public async Task<IActionResult> Index()
    {
        var ctx = (await _baglam.GetirAsync())!;
        var uyarilar = AsiUyariOzeti.HayvanBasina(await _asi.UyarilariGetirAsync(ctx));
        return View(new HayvanlarimVM(await _hayvanlar.ListeleAsync(ctx), uyarilar));
    }

    public async Task<IActionResult> Detay([FromRoute] int id)
    {
        var sonuc = await _hayvanlar.DetayGetirAsync(id, (await _baglam.GetirAsync())!);
        return sonuc.Basarili ? View(sonuc.Veri) : FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? NotFound();
    }

    public async Task<IActionResult> Ekle()
    {
        var vm = new HayvanFormVM { Controller = "Hayvanlarim" };
        await TurleriYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    public async Task<IActionResult> Ekle(HayvanFormVM vm)
    {
        if (ModelState.IsValid)
        {
            var girdi = new HayvanGirdisi(vm.Ad, vm.TurId!.Value, vm.Irk, vm.DogumTarihi!.Value, vm.Kilo!.Value);
            var sonuc = await _hayvanlar.OlusturAsync(girdi, vm.Foto.FotoGirdisineCevir(), (await _baglam.GetirAsync())!);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction(nameof(Detay), new { id = sonuc.Veri });
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        vm.Controller = "Hayvanlarim";
        await TurleriYukleAsync(vm);
        return View("Form", vm);
    }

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
            Id = id, Ad = g.Ad, TurId = g.TurId, Irk = g.Irk, DogumTarihi = g.DogumTarihi, Kilo = g.Kilo,
            MevcutFotoYolu = sonuc.Veri.FotoYolu, Controller = "Hayvanlarim"
        };
        await TurleriYukleAsync(vm);
        return View("Form", vm);
    }

    // Hayvanın numarası adresten (route) alınır; formdaki gizli Id kullanılmaz.
    [HttpPost]
    public async Task<IActionResult> Duzenle([FromRoute] int id, HayvanFormVM vm)
    {
        vm.Id = id;
        var ctx = (await _baglam.GetirAsync())!;
        if (ModelState.IsValid)
        {
            var girdi = new HayvanGirdisi(vm.Ad, vm.TurId!.Value, vm.Irk, vm.DogumTarihi!.Value, vm.Kilo!.Value);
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

        // Formda gösterilen mevcut fotoğraf formdan gelmez; tekrar okunur.
        var mevcut = await _hayvanlar.DuzenlemeGetirAsync(id, ctx);
        if (!mevcut.Basarili)
        {
            return NotFound();
        }

        vm.MevcutFotoYolu = mevcut.Veri!.FotoYolu;
        vm.Controller = "Hayvanlarim";
        await TurleriYukleAsync(vm);
        return View("Form", vm);
    }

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
            Ad = sonuc.Veri!.Ad,
            Mesaj = "Bu hayvan pasife alınacak ve listenizde görünmeyecek. Geçmiş randevu ve aşı kayıtları silinmez.",
            Dugme = "Pasife al"
        });
    }

    [HttpPost, ActionName("Sil")]
    public async Task<IActionResult> SilOnayla([FromRoute] int id) =>
        SonucYonlendir(await _hayvanlar.PasifeAlAsync(id, (await _baglam.GetirAsync())!), nameof(Index));

    private async Task TurleriYukleAsync(HayvanFormVM vm) =>
        vm.Turler = (await _turler.ListeleAsync())
            .Select(t => new SelectListItem(t.Ad, t.Id.ToString(), t.Id == vm.TurId))
            .ToList();
}
