using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Üyenin randevuları ve randevu alma sayfası (Layout A). İş kuralları RandevuService içinde;
// buradaki sayfa sadece istek bilgilerini toplar. Slot düğmeleri bir kolaylık: sunucu her şeyi yeniden doğrular.
[Authorize(Roles = Roller.Uye)]
public class RandevularimController : PanelControllerBase
{
    private readonly IRandevuService _randevular;
    private readonly IKlinikService _klinikler;
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly IKullaniciBaglamiSaglayici _baglam;
    private readonly ISaat _saat;
    private readonly IBosSaatPanosuService _pano;

    public RandevularimController(IRandevuService randevular, IKlinikService klinikler, IEvcilHayvanService hayvanlar,
        IKullaniciBaglamiSaglayici baglam, ISaat saat, IBosSaatPanosuService pano)
    {
        _pano = pano;
        _randevular = randevular;
        _klinikler = klinikler;
        _hayvanlar = hayvanlar;
        _baglam = baglam;
        _saat = saat;
    }

    public async Task<IActionResult> Index()
    {
        var ctx = (await _baglam.GetirAsync())!;
        var sonuc = await _randevular.ListeleAsync(new RandevuFiltresi(), ctx);
        var simdi = _saat.Simdi;
        var satirlar = sonuc.Veri!.Select(r => RandevuSatiri.Olustur(r, ctx, _randevular)).ToList();

        // Yaklaşanlar (bitmemiş) en yakından uzağa, geçmiş olanlar en yeniden eskiye.
        ViewBag.Yaklasan = satirlar.Where(s => s.Randevu.Bitis >= simdi).OrderBy(s => s.Randevu.Baslangic).ToList();
        ViewBag.Gecmis = satirlar.Where(s => s.Randevu.Bitis < simdi).OrderByDescending(s => s.Randevu.Baslangic).ToList();
        return View();
    }

    // klinikId: klinik detay sayfasındaki "Bu klinikten randevu al" bağlantısı kliniği seçili getirir.
    // hizmetId/veterinerId/tarih/saat: bağlantıda verilirse formda hazır seçili gelir (sunucu yine her şeyi doğrular).
    public async Task<IActionResult> Al([FromQuery] int? klinikId, [FromQuery] int? hizmetId, [FromQuery] int? veterinerId,
        [FromQuery] DateOnly? tarih, [FromQuery] TimeOnly? saat)
    {
        var vm = new RandevuFormVM { KlinikId = klinikId, HizmetId = hizmetId, VeterinerId = veterinerId, Tarih = tarih, Saat = saat };
        ModelState.Clear();
        await ListeleriYukleAsync(vm);
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Al(RandevuFormVM vm)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _randevular.OlusturAsync(vm.ToTalep(), (await _baglam.GetirAsync())!);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu talebiniz alındı, onay bekliyor.";
                return RedirectToAction(nameof(Index));
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        await ListeleriYukleAsync(vm);
        return View(vm);
    }

    // İptal butonu sadece izin varsa görünür; ama sahte POST gelirse de servis aynı kuralı uygular (24 saat, sahiplik).
    [HttpPost]
    public async Task<IActionResult> Iptal([FromRoute] int id)
    {
        var sonuc = await _randevular.IptalAsync(id, (await _baglam.GetirAsync())!);
        return SonucYonlendir(
            sonuc.Basarili ? IslemSonucu.Basari("Randevunuz iptal edildi.") : IslemSonucu.Hata(sonuc.HataTuru!.Value, sonuc.Mesaj),
            nameof(Index));
    }

    private async Task ListeleriYukleAsync(RandevuFormVM vm)
    {
        var ctx = (await _baglam.GetirAsync())!;
        vm.Klinikler = (await _klinikler.ListeleAsync())
            .Where(k => k.IsActive)
            .Select(k => new SelectListItem(k.Ad, k.Id.ToString(), k.Id == vm.KlinikId))
            .ToList();
        // Üye sadece kendi aktif hayvanlarını görür (servis zaten böyle döndürür).
        vm.Hayvanlar = (await _hayvanlar.ListeleAsync(ctx))
            .Select(h => new SelectListItem($"{h.Ad} ({h.TurAd})", h.Id.ToString(), h.Id == vm.EvcilHayvanId))
            .ToList();
        if (vm.VeterinerId is int vetId)
        {
            vm.SeciliVeterinerAd = await _pano.HekimAdiGetirAsync(vetId);
        }
    }
}
