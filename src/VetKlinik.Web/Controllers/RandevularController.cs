using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Hekim ve admin için randevu yönetimi (Layout B).
//   Liste/Detay/Onayla/Reddet/Tamamla/Not: hekim (sadece kendi randevuları) ve admin.
//   Oluştur/Düzenle/Sil/İptal: sadece admin.
// Başka hekimin randevusu "bulunamadı" (404) olur; bu kural serviste.
[Authorize(Roles = $"{Roller.Admin},{Roller.Veteriner}")]
public class RandevularController : PanelControllerBase
{
    private readonly IRandevuService _randevular;
    private readonly IKlinikService _klinikler;
    private readonly IVeterinerService _hekimler;
    private readonly IEvcilHayvanService _hayvanlar;
    private readonly IKullaniciBaglamiSaglayici _baglam;
    private readonly UserManager<ApplicationUser> _kullanicilar;

    public RandevularController(IRandevuService randevular, IKlinikService klinikler, IVeterinerService hekimler,
        IEvcilHayvanService hayvanlar, IKullaniciBaglamiSaglayici baglam, UserManager<ApplicationUser> kullanicilar)
    {
        _kullanicilar = kullanicilar;
        _randevular = randevular;
        _klinikler = klinikler;
        _hekimler = hekimler;
        _hayvanlar = hayvanlar;
        _baglam = baglam;
    }

    public async Task<IActionResult> Index(RandevuDurumu? durum, DateOnly? baslangicTarihi, DateOnly? bitisTarihi, int? klinikId, int? veterinerId)
    {
        var ctx = (await _baglam.GetirAsync())!;
        var filtre = new RandevuFiltresi(durum, baslangicTarihi, bitisTarihi, ctx.IsAdmin ? klinikId : null, ctx.IsAdmin ? veterinerId : null);
        var sonuc = await _randevular.ListeleAsync(filtre, ctx);

        var vm = new RandevuListeVM
        {
            AdminMi = ctx.IsAdmin,
            Durum = durum, BaslangicTarihi = baslangicTarihi, BitisTarihi = bitisTarihi, KlinikId = klinikId, VeterinerId = veterinerId,
            Satirlar = sonuc.Veri!.Select(r => RandevuSatiri.Olustur(r, ctx, _randevular)).ToList()
        };

        if (ctx.IsAdmin)
        {
            vm.Klinikler = (await _klinikler.ListeleAsync())
                .Select(k => new SelectListItem(k.Ad, k.Id.ToString(), k.Id == klinikId)).ToList();
            vm.Hekimler = (await _hekimler.ListeleAsync(null))
                .Select(h => new SelectListItem($"{h.AdSoyad} ({h.KlinikAd})", h.Id.ToString(), h.Id == veterinerId)).ToList();
        }

        return View(vm);
    }

    public async Task<IActionResult> Detay([FromRoute] int id)
    {
        var ctx = (await _baglam.GetirAsync())!;
        var sonuc = await _randevular.GetirAsync(id, ctx);
        if (!sonuc.Basarili)
        {
            return NotFound();
        }

        // Kimin işlem yaptığı admin için ad olarak gösterilir.
        var islemYapan = sonuc.Veri!.IslemYapanKullaniciId is null ? null : await _kullanicilar.FindByIdAsync(sonuc.Veri.IslemYapanKullaniciId);
        ViewBag.IslemYapan = islemYapan is null ? null : $"{islemYapan.Ad} {islemYapan.Soyad}";
        return View(RandevuSatiri.Olustur(sonuc.Veri, ctx, _randevular));
    }

    // ----- Durum işlemleri (POST, antiforgery token zorunlu). Geri dönüş adresi sadece site içi olabilir. -----

    [HttpPost]
    public async Task<IActionResult> Onayla([FromRoute] int id, string? donus) =>
        Donus(await Ozet(_randevular.OnaylaAsync(id, (await _baglam.GetirAsync())!), "Randevu onaylandı."), donus);

    [HttpPost]
    public async Task<IActionResult> Reddet([FromRoute] int id, string? neden, string? donus) =>
        Donus(await Ozet(_randevular.ReddetAsync(id, neden, (await _baglam.GetirAsync())!), "Randevu reddedildi."), donus);

    [HttpPost]
    public async Task<IActionResult> Tamamla([FromRoute] int id, string? not, string? donus) =>
        Donus(await Ozet(_randevular.TamamlaAsync(id, not, (await _baglam.GetirAsync())!), "Randevu tamamlandı."), donus);

    [HttpPost]
    public async Task<IActionResult> Not([FromRoute] int id, string? not, string? donus) =>
        Donus(await Ozet(_randevular.MuayeneNotuKaydetAsync(id, not, (await _baglam.GetirAsync())!), "Muayene notu kaydedildi."), donus);

    [HttpPost]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Iptal([FromRoute] int id, string? donus) =>
        Donus(await Ozet(_randevular.IptalAsync(id, (await _baglam.GetirAsync())!), "Randevu iptal edildi."), donus);

    // ----- Admin: oluştur / düzenle / sil -----

    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Olustur()
    {
        var vm = new RandevuFormVM { Baslik = "Yeni randevu", Controller = "Randevular", Action = "Olustur" };
        await ListeleriYukleAsync(vm);
        return View("Form", vm);
    }

    [HttpPost]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Olustur(RandevuFormVM vm)
    {
        if (ModelState.IsValid)
        {
            var sonuc = await _randevular.OlusturAsync(vm.ToTalep(), (await _baglam.GetirAsync())!);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu oluşturuldu (Bekliyor).";
                return RedirectToAction(nameof(Detay), new { id = sonuc.Veri!.Id });
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        vm.Baslik = "Yeni randevu";
        vm.Controller = "Randevular";
        vm.Action = "Olustur";
        await ListeleriYukleAsync(vm);
        return View("Form", vm);
    }

    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Duzenle([FromRoute] int id)
    {
        var sonuc = await _randevular.GetirAsync(id, (await _baglam.GetirAsync())!);
        if (!sonuc.Basarili)
        {
            return NotFound();
        }

        var r = sonuc.Veri!;
        var vm = new RandevuFormVM
        {
            Id = id, KlinikId = r.Hizmet.KlinikId, HizmetId = r.HizmetId, EvcilHayvanId = r.EvcilHayvanId,
            Tarih = DateOnly.FromDateTime(r.Baslangic), Saat = TimeOnly.FromDateTime(r.Baslangic), VeterinerId = r.VeterinerId,
            Baslik = "Randevuyu düzenle", Controller = "Randevular", Action = "Duzenle", GeriAction = "Detay",
            MevcutOzet = $"{r.Baslangic:dd.MM.yyyy HH:mm} · {r.Hizmet.Ad} · {r.Veteriner.User.Ad} {r.Veteriner.User.Soyad}"
        };
        await ListeleriYukleAsync(vm);
        return View("Form", vm);
    }

    // Kayıt numarası adresten alınır. Servis tüm rezervasyon kontrollerini (kendisi hariç) yeniden çalıştırır.
    [HttpPost]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Duzenle([FromRoute] int id, RandevuFormVM vm)
    {
        vm.Id = id;
        if (ModelState.IsValid)
        {
            var sonuc = await _randevular.AdminGuncelleAsync(id, vm.ToTalep(), (await _baglam.GetirAsync())!);
            if (sonuc.Basarili)
            {
                TempData["Basari"] = "Randevu güncellendi.";
                return RedirectToAction(nameof(Detay), new { id });
            }

            var hata = FormHatasi(sonuc.HataTuru, sonuc.Mesaj);
            if (hata is not null)
            {
                return hata;
            }
        }

        vm.Baslik = "Randevuyu düzenle";
        vm.Controller = "Randevular";
        vm.Action = "Duzenle";
        vm.GeriAction = "Detay";
        await ListeleriYukleAsync(vm);
        return View("Form", vm);
    }

    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> Sil([FromRoute] int id)
    {
        var sonuc = await _randevular.GetirAsync(id, (await _baglam.GetirAsync())!);
        if (!sonuc.Basarili)
        {
            return NotFound();
        }

        var r = sonuc.Veri!;
        return View("~/Views/Shared/Sil.cshtml", new SilOnayVM
        {
            Baslik = "Randevu",
            Ad = $"{r.Baslangic:dd.MM.yyyy HH:mm} · {r.EvcilHayvan.Ad} · {r.Hizmet.Ad}",
            Mesaj = "Bu randevu kalıcı olarak silinecek. Bu işlem geri alınamaz."
        });
    }

    [HttpPost, ActionName("Sil")]
    [Authorize(Roles = Roller.Admin)]
    public async Task<IActionResult> SilOnayla([FromRoute] int id) =>
        SonucYonlendir(await _randevular.AdminSilAsync(id, (await _baglam.GetirAsync())!), nameof(Index));

    private async Task ListeleriYukleAsync(RandevuFormVM vm)
    {
        var ctx = (await _baglam.GetirAsync())!;
        vm.Klinikler = (await _klinikler.ListeleAsync())
            .Where(k => k.IsActive)
            .Select(k => new SelectListItem(k.Ad, k.Id.ToString(), k.Id == vm.KlinikId))
            .ToList();
        // Admin tüm aktif hayvanları görür; sahibinin adı listede yazar.
        vm.Hayvanlar = (await _hayvanlar.ListeleAsync(ctx))
            .Where(h => h.IsActive)
            .Select(h => new SelectListItem($"{h.Ad} ({h.TurAd}) – {h.SahipAdSoyad}", h.Id.ToString(), h.Id == vm.EvcilHayvanId))
            .ToList();
    }

    // Servis sonucunu mesaja çevirir: başarılıysa verilen metin, değilse servisin Türkçe nedeni.
    private static async Task<IslemSonucu> Ozet<T>(Task<IslemSonucu<T>> islem, string basariMesaji)
    {
        var sonuc = await islem;
        return sonuc.Basarili ? IslemSonucu.Basari(basariMesaji) : IslemSonucu.Hata(sonuc.HataTuru!.Value, sonuc.Mesaj);
    }

    // Başarı/hata mesajını TempData'ya koyar. Not found -> 404, yasak -> 403. Sadece yerel adrese yönlendirir (open redirect yok).
    private IActionResult Donus(IslemSonucu sonuc, string? donus)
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

        return !string.IsNullOrEmpty(donus) && Url.IsLocalUrl(donus) ? LocalRedirect(donus) : RedirectToAction(nameof(Index));
    }
}
