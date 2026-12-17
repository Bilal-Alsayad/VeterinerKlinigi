using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

// Hizmet raporu sayfası: ücreti alınan her hizmet ayrı satır. Hizmet başına toplamlar REST API'de (/api/raporlar/hizmetler).
public class RaporlarController : AdminControllerBase
{
    private readonly IRaporService _raporlar;
    private readonly IKlinikService _klinikler;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public RaporlarController(IRaporService raporlar, IKlinikService klinikler, IKullaniciBaglamiSaglayici baglam)
    {
        _raporlar = raporlar;
        _klinikler = klinikler;
        _baglam = baglam;
    }

    public async Task<IActionResult> Index(DateOnly? baslangic, DateOnly? bitis, int? klinikId)
    {
        var vm = new HizmetRaporuVM { Baslangic = baslangic, Bitis = bitis, KlinikId = klinikId };
        vm.Klinikler = (await _klinikler.ListeleAsync())
            .Select(k => new SelectListItem(k.IsActive ? k.Ad : $"{k.Ad} (pasif)", k.Id.ToString(), k.Id == klinikId))
            .ToList();

        // Adres çubuğuna bozuk tarih yazılırsa filtre sessizce yok sayılmasın.
        if (!ModelState.IsValid)
        {
            vm.Hata = "Filtre değerleri geçersiz. Tarihleri kontrol edin.";
            return View(vm);
        }

        var sonuc = await _raporlar.OdemeKayitlariAsync(baslangic, bitis, klinikId, (await _baglam.GetirAsync())!);
        if (sonuc.Basarili)
        {
            vm.Kayitlar = sonuc.Veri!;
            return View(vm);
        }

        if (sonuc.HataTuru == HataTuru.Yasak)
        {
            return Forbid();
        }

        vm.Hata = sonuc.Mesaj;
        return View(vm);
    }
}
