using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Aşı kaydı ekleme/düzenleme/silme: hekim (kendi hastaları için) ve admin. Üye sadece okur (hayvan sayfasında).
[Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
public class AsiKayitlariController : PanelControllerBase
{
    private readonly IAsiService _asi;
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public AsiKayitlariController(IAsiService asi, IEvcilHayvanService hayvanlar, IKullaniciBaglamiSaglayici baglam)
    {
        _asi = asi;
        _hayvanlar = hayvanlar;
        _baglam = baglam;
    }

    public async Task<IActionResult> Index() => View(await _asi.ListeleAsync((await _baglam.GetirAsync())!));

    public async Task<IActionResult> Detay([FromRoute] int id)
    {
        var sonuc = await _asi.GetirAsync(id, (await _baglam.GetirAsync())!);
        return sonuc.Basarili ? View(sonuc.Veri) : FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? NotFound();
    }

    public async Task<IActionResult> Ekle([FromQuery] int hayvanId)
    {
        var hayvan = await _hayvanlar.DetayGetirAsync(hayvanId, (await _baglam.GetirAsync())!);
        if (!hayvan.Basarili)
        {
            return NotFound();
        }

        return View("Form", new AsiFormVM { EvcilHayvanId = hayvanId, HayvanAd = hayvan.Veri!.Ad });
    }

    [HttpPost]
    public async Task<IActionResult> Ekle([FromQuery] int hayvanId, AsiFormVM vm)
    {
        var ctx = (await _baglam.GetirAsync())!;
        vm.EvcilHayvanId = hayvanId;
        if (ModelState.IsValid)
        {
            var sonuc = await _asi.OlusturAsync(hayvanId, Girdi(vm), ctx);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction("Detay", "Hayvanlar", new { id = hayvanId });
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        var hayvan = await _hayvanlar.DetayGetirAsync(hayvanId, ctx);
        if (!hayvan.Basarili)
        {
            return NotFound();
        }

        vm.HayvanAd = hayvan.Veri!.Ad;
        return View("Form", vm);
    }

    public async Task<IActionResult> Duzenle([FromRoute] int id)
    {
        var sonuc = await _asi.GetirAsync(id, (await _baglam.GetirAsync())!);
        if (!sonuc.Basarili)
        {
            return FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? NotFound();
        }

        var a = sonuc.Veri!;
        return View("Form", new AsiFormVM
        {
            Id = a.Id, EvcilHayvanId = a.EvcilHayvanId, HayvanAd = a.HayvanAd, AsiAdi = a.Girdi.AsiAdi,
            YapildigiTarih = a.Girdi.YapildigiTarih, SonrakiDozTarihi = a.Girdi.SonrakiDozTarihi
        });
    }

    // Kayıt numarası adresten alınır; hayvan numarası formdan değil kayıttan bulunur (tahrif edilemez).
    [HttpPost]
    public async Task<IActionResult> Duzenle([FromRoute] int id, AsiFormVM vm)
    {
        var ctx = (await _baglam.GetirAsync())!;
        var mevcut = await _asi.GetirAsync(id, ctx);
        if (!mevcut.Basarili)
        {
            return FormHatasi(mevcut.HataTuru, mevcut.Mesaj) ?? NotFound();
        }

        vm.Id = id;
        vm.EvcilHayvanId = mevcut.Veri!.EvcilHayvanId;
        vm.HayvanAd = mevcut.Veri.HayvanAd;
        if (ModelState.IsValid)
        {
            var sonuc = await _asi.GuncelleAsync(id, Girdi(vm), ctx);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = sonuc.Mesaj;
                return RedirectToAction("Detay", "Hayvanlar", new { id = sonuc.Veri });
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        return View("Form", vm);
    }

    public async Task<IActionResult> Sil([FromRoute] int id)
    {
        var sonuc = await _asi.GetirAsync(id, (await _baglam.GetirAsync())!);
        if (!sonuc.Basarili)
        {
            return FormHatasi(sonuc.HataTuru, sonuc.Mesaj) ?? NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Aşı kaydı",
            Ad = $"{sonuc.Veri!.Girdi.AsiAdi} ({sonuc.Veri.HayvanAd})",
            Mesaj = "Bu aşı kaydı kalıcı olarak silinecek."
        });
    }

    [HttpPost, ActionName("Sil")]
    public async Task<IActionResult> SilOnayla([FromRoute] int id)
    {
        var sonuc = await _asi.SilAsync(id, (await _baglam.GetirAsync())!);
        // Başarılıysa kaydın hayvanının sayfasına, değilse listeye döneriz.
        var ozet = sonuc.Basarili ? IslemSonucu.Basari(sonuc.Mesaj) : IslemSonucu.Hata(sonuc.HataTuru!.Value, sonuc.Mesaj);
        return sonuc.Basarili
            ? SonucYonlendir(ozet, "Detay", new { id = sonuc.Veri }, "Hayvanlar")
            : SonucYonlendir(ozet, nameof(Index));
    }

    private static AsiGirdisi Girdi(AsiFormVM vm) => new(vm.AsiAdi, vm.YapildigiTarih!.Value, vm.SonrakiDozTarihi);
}
