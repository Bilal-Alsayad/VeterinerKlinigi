using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class HekimlerController : AdminControllerBase
{
    private readonly IVeterinerService _hekimler;
    private readonly IVeterinerTakvimService _takvim;
    private readonly IKlinikService _klinikler;
    private readonly IUzmanlikService _uzmanliklar;
    private readonly IHizmetService _hizmetler;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public HekimlerController(IVeterinerService hekimler, IVeterinerTakvimService takvim, IKlinikService klinikler,
        IUzmanlikService uzmanliklar, IHizmetService hizmetler, IKullaniciBaglamiSaglayici baglam)
    {
        _hekimler = hekimler;
        _takvim = takvim;
        _klinikler = klinikler;
        _uzmanliklar = uzmanliklar;
        _hizmetler = hizmetler;
        _baglam = baglam;
    }

    public async Task<IActionResult> Index(int? klinikId)
    {
        ViewBag.Klinikler = (await _klinikler.ListeleAsync())
            .Select(k => new SelectListItem(k.IsActive ? k.Ad : $"{k.Ad} (pasif)", k.Id.ToString(), k.Id == klinikId))
            .ToList();
        ViewBag.KlinikId = klinikId;
        return View(await _hekimler.ListeleAsync(klinikId));
    }

    public async Task<IActionResult> Details([FromRoute] int id)
    {
        var hekim = await _hekimler.GetirAsync(id);
        if (hekim is null)
        {
            return NotFound();
        }

        var ctx = await _baglam.GetirAsync();
        var musaitlik = await _takvim.MusaitlikListeleAsync(id, ctx!);
        var izin = await _takvim.IzinListeleAsync(id, ctx!);

        ViewBag.Musaitlik = new TakvimBolumuVM<VeterinerMusaitlik, MusaitlikFormVM>
        {
            VeterinerId = id, Area = "Admin", Controller = "Hekimler", Liste = musaitlik.Veri ?? new(), Form = new()
        };
        ViewBag.Izin = new TakvimBolumuVM<VeterinerIzin, IzinFormVM>
        {
            VeterinerId = id, Area = "Admin", Controller = "Hekimler", Liste = izin.Veri ?? new(), Form = new()
        };
        return View(hekim);
    }

    public async Task<IActionResult> Create(int? klinikId)
    {
        var vm = new HekimOlusturVM { KlinikId = klinikId };
        await SecenekleriYukleAsync(vm);
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Create(HekimOlusturVM vm)
    {
        if (ModelState.IsValid)
        {
            var girdi = new VeterinerOlusturGirdisi(vm.Ad, vm.Soyad, vm.Email, vm.Sifre, vm.KlinikId!.Value, vm.Unvan, vm.UzmanlikIdleri);
            var sonuc = await _hekimler.OlusturAsync(girdi);
            if (sonuc.Basarili)
            {
                // Hizmetler klinik belli olduktan sonra seçilir: doğrudan düzenleme sayfasına gidiyoruz.
                TempData["Basari"] = "Hekim eklendi. Şimdi verdiği hizmetleri seçin.";
                return RedirectToAction(nameof(Edit), new { id = sonuc.Veri });
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        await SecenekleriYukleAsync(vm);
        return View(vm);
    }

    public async Task<IActionResult> Edit([FromRoute] int id)
    {
        var hekim = await _hekimler.GetirAsync(id);
        if (hekim is null)
        {
            return NotFound();
        }

        var vm = new HekimDuzenleVM
        {
            Id = hekim.Id,
            Email = hekim.User.Email ?? "",
            KlinikAd = hekim.Klinik.Ad,
            Ad = hekim.User.Ad,
            Soyad = hekim.User.Soyad,
            Unvan = hekim.Unvan,
            IsActive = hekim.IsActive,
            UzmanlikIdleri = hekim.Uzmanliklar.Select(u => u.Id).ToList(),
            HizmetIdleri = hekim.Hizmetler.Select(h => h.Id).ToList()
        };
        await SecenekleriYukleAsync(vm, hekim.KlinikId);
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Edit([FromRoute] int id, HekimDuzenleVM vm)
    {
        vm.Id = id;
        var hekim = await _hekimler.GetirAsync(id);
        if (hekim is null)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            var sonuc = await _hekimler.GuncelleAsync(id,
                new VeterinerGuncelleGirdisi(vm.Ad, vm.Soyad, vm.Unvan, vm.IsActive, vm.UzmanlikIdleri, vm.HizmetIdleri));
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

        // Sayfada gösterilen salt okunur bilgiler formdan gelmez; tekrar dolduruluyor.
        vm.Email = hekim.User.Email ?? "";
        vm.KlinikAd = hekim.Klinik.Ad;
        await SecenekleriYukleAsync(vm, hekim.KlinikId);
        return View(vm);
    }

    public async Task<IActionResult> Delete([FromRoute] int id)
    {
        var hekim = await _hekimler.GetirAsync(id);
        if (hekim is null)
        {
            return NotFound();
        }

        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Hekim",
            Ad = $"{hekim.User.Ad} {hekim.User.Soyad}",
            Mesaj = "Bu hekim pasife alınacak. Geçmiş randevular silinmez.",
            Dugme = "Pasife al"
        });
    }

    [HttpPost, ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed([FromRoute] int id) =>
        SonucYonlendir(await _hekimler.PasifeAlAsync(id), nameof(Index));

    [HttpPost]
    public async Task<IActionResult> AktifEt([FromRoute] int id) =>
        SonucYonlendir(await _hekimler.AktifEtAsync(id), nameof(Index));

    [HttpPost]
    public async Task<IActionResult> MusaitlikEkle([FromRoute] int id, MusaitlikFormVM vm)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkModelHatasi();
            return RedirectToAction(nameof(Details), new { id });
        }

        var sonuc = await _takvim.MusaitlikEkleAsync(id, vm.Gun!.Value, vm.Baslangic!.Value, vm.Bitis!.Value, (await _baglam.GetirAsync())!);
        return SonucYonlendir(sonuc, nameof(Details), new { id });
    }

    public async Task<IActionResult> MusaitlikDuzenle([FromRoute] int id, int musaitlikId)
    {
        var sonuc = await _takvim.MusaitlikListeleAsync(id, (await _baglam.GetirAsync())!);
        var blok = sonuc.Veri?.FirstOrDefault(m => m.Id == musaitlikId);
        if (blok is null)
        {
            return NotFound();
        }

        var form = new MusaitlikFormVM { Gun = blok.Gun, Baslangic = blok.Baslangic, Bitis = blok.Bitis };
        return View("~/Views/Shared/MusaitlikDuzenle.cshtml", await DuzenleModeliAsync(id, musaitlikId, form));
    }

    [HttpPost]
    public async Task<IActionResult> MusaitlikDuzenle([FromRoute] int id, int musaitlikId, [Bind(Prefix = "Form")] MusaitlikFormVM form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _takvim.MusaitlikGuncelleAsync(id, musaitlikId, form.Gun!.Value, form.Baslangic!.Value, form.Bitis!.Value,
                (await _baglam.GetirAsync())!);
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

        return View("~/Views/Shared/MusaitlikDuzenle.cshtml", await DuzenleModeliAsync(id, musaitlikId, form));
    }

    public async Task<IActionResult> IzinDuzenle([FromRoute] int id, int izinId)
    {
        var sonuc = await _takvim.IzinListeleAsync(id, (await _baglam.GetirAsync())!);
        var izin = sonuc.Veri?.FirstOrDefault(i => i.Id == izinId);
        if (izin is null)
        {
            return NotFound();
        }

        var form = new IzinFormVM { Tarih = izin.Tarih, Aciklama = izin.Aciklama };
        return View("~/Views/Shared/IzinDuzenle.cshtml", await DuzenleModeliAsync(id, izinId, form));
    }

    [HttpPost]
    public async Task<IActionResult> IzinDuzenle([FromRoute] int id, int izinId, [Bind(Prefix = "Form")] IzinFormVM form)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _takvim.IzinGuncelleAsync(id, izinId, form.Tarih!.Value, form.Aciklama, (await _baglam.GetirAsync())!);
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

        return View("~/Views/Shared/IzinDuzenle.cshtml", await DuzenleModeliAsync(id, izinId, form));
    }

    private async Task<TakvimDuzenleVM<T>> DuzenleModeliAsync<T>(int veterinerId, int kayitId, T form) where T : new()
    {
        var hekim = await _hekimler.GetirAsync(veterinerId);
        return new TakvimDuzenleVM<T>
        {
            VeterinerId = veterinerId, KayitId = kayitId, Area = "Admin", Controller = "Hekimler", GeriAction = nameof(Details),
            HekimAd = hekim is null ? "" : $"{hekim.User.Ad} {hekim.User.Soyad}", Form = form
        };
    }

    [HttpPost]
    public async Task<IActionResult> MusaitlikSil([FromRoute] int id, int musaitlikId) =>
        SonucYonlendir(await _takvim.MusaitlikSilAsync(id, musaitlikId, (await _baglam.GetirAsync())!), nameof(Details), new { id });

    [HttpPost]
    public async Task<IActionResult> IzinEkle([FromRoute] int id, IzinFormVM vm)
    {
        if (!ModelState.IsValid)
        {
            TempData["Hata"] = IlkModelHatasi();
            return RedirectToAction(nameof(Details), new { id });
        }

        var sonuc = await _takvim.IzinEkleAsync(id, vm.Tarih!.Value, vm.Aciklama, (await _baglam.GetirAsync())!);
        return SonucYonlendir(sonuc, nameof(Details), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> IzinSil([FromRoute] int id, int izinId) =>
        SonucYonlendir(await _takvim.IzinSilAsync(id, izinId, (await _baglam.GetirAsync())!), nameof(Details), new { id });

    private async Task SecenekleriYukleAsync(HekimOlusturVM vm)
    {
        vm.Klinikler = (await _klinikler.ListeleAsync())
            .Where(k => k.IsActive)
            .Select(k => new SelectListItem(k.Ad, k.Id.ToString(), k.Id == vm.KlinikId))
            .ToList();
        vm.Uzmanliklar = (await _uzmanliklar.ListeleAsync())
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString()))
            .ToList();
    }

    // Hizmetler sadece hekimin kendi kliniğinin aktif hizmetleri.
    private async Task SecenekleriYukleAsync(HekimDuzenleVM vm, int klinikId)
    {
        vm.Uzmanliklar = (await _uzmanliklar.ListeleAsync())
            .Select(u => new SelectListItem(u.Ad, u.Id.ToString()))
            .ToList();
        vm.Hizmetler = (await _hizmetler.ListeleAsync(klinikId))
            .Where(h => h.IsActive)
            .Select(h => new SelectListItem(h.Ad, h.Id.ToString()))
            .ToList();
    }
}
