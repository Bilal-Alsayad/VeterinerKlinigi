using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// Yöneticinin üye düzenleme ve silme işlemleri. Gerçek Identity kurulumu ile çalışır.
public class UyeYonetimTestleri : IDisposable
{
    private readonly KimlikOrtami _o = new();
    private readonly SahteSaat _saat = new(TestOrtami.SimdiVarsayilan);
    private readonly SahteFotograf _foto = new();

    public void Dispose() => _o.Dispose();

    private UyeService Uyeler => new(_o.Db, _saat, _o.Kullanicilar, _foto);

    private async Task<bool> GirebilirMiAsync(string eposta)
    {
        var kullanici = await _o.Kullanicilar.FindByEmailAsync(eposta);
        return kullanici is not null && (await _o.Girisler.CheckPasswordSignInAsync(kullanici, "uye123", false)).Succeeded;
    }

    private async Task<EvcilHayvan> HayvanEkleAsync(ApplicationUser sahip, string? foto = null)
    {
        var hayvan = new EvcilHayvan
        {
            SahipId = sahip.Id, Ad = "Pamuk", Tur = new Tur { Ad = "Kedi " + sahip.Email }, Irk = "Tekir",
            DogumTarihi = new DateOnly(2028, 1, 1), Kilo = 4m, FotoYolu = foto
        };
        hayvan.AsiKayitlari.Add(new AsiKaydi { AsiAdi = "Kuduz", YapildigiTarih = new DateOnly(2029, 1, 1) });
        _o.Db.EvcilHayvanlar.Add(hayvan);
        await _o.Db.SaveChangesAsync();
        return hayvan;
    }

    private async Task RandevuEkleAsync(EvcilHayvan hayvan, RandevuDurumu durum, DateTime baslangic)
    {
        var hekim = await _o.Db.Veterinerler.FirstOrDefaultAsync() ?? await _o.HekimEkleAsync("hekim@test.com", "vet123");
        _o.Db.Randevular.Add(new Randevu
        {
            EvcilHayvanId = hayvan.Id, VeterinerId = hekim.Id,
            Hizmet = new Hizmet { KlinikId = hekim.KlinikId, Ad = "Muayene", SureDakika = 30, Ucret = 500m },
            Baslangic = baslangic, Bitis = baslangic.AddMinutes(30), SureDakika = 30, Ucret = 500m, Durum = durum
        });
        await _o.Db.SaveChangesAsync();
    }

    [Fact]
    public async Task Guncelle_AdVeEpostaDegisir_UyeYeniEpostaylaGirer()
    {
        var uye = await _o.KullaniciEkleAsync("eski@test.com", "uye123", Roller.Uye);

        var sonuc = await Uyeler.GuncelleAsync(uye.Id, new UyeGirdisi(" Elif ", "Yılmaz", " yeni@test.com ", true));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal("Elif Yılmaz", (await Uyeler.GetirAsync(uye.Id))!.AdSoyad);
        Assert.True(await GirebilirMiAsync("yeni@test.com"));
        Assert.False(await GirebilirMiAsync("eski@test.com"));
    }

    [Fact]
    public async Task Guncelle_BaskasininEpostasiKabulEdilmez()
    {
        await _o.KullaniciEkleAsync("dolu@test.com", "uye123", Roller.Uye);
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye123", Roller.Uye);

        var sonuc = await Uyeler.GuncelleAsync(uye.Id, new UyeGirdisi("Elif", "Yılmaz", "dolu@test.com", true));

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Equal("Bu e-posta adresiyle zaten bir hesap var.", sonuc.Mesaj);
        Assert.Equal("uye@test.com", await _o.Db.Users.AsNoTracking().Where(u => u.Id == uye.Id).Select(u => u.Email).SingleAsync());
    }

    [Fact]
    public async Task PasifUye_GiremezOturumuVeTokeniDuser_AktifEdilinceGeriGelir()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye123", Roller.Uye);
        var oturum = await _o.Girisler.CreateUserPrincipalAsync(uye);
        var tokenler = new McpTokenService(_o.Db, _saat);
        var token = (await tokenler.OlusturAsync(uye.Id, "Test")).Veri!.Token;

        await Uyeler.GuncelleAsync(uye.Id, new UyeGirdisi("Elif", "Yılmaz", "uye@test.com", false));

        Assert.False(await GirebilirMiAsync("uye@test.com"));
        Assert.Null(await _o.Girisler.ValidateSecurityStampAsync(oturum));
        Assert.Null(await tokenler.DogrulaAsync(token));

        await Uyeler.GuncelleAsync(uye.Id, new UyeGirdisi("Elif", "Yılmaz", "uye@test.com", true));

        Assert.True(await GirebilirMiAsync("uye@test.com"));
        Assert.NotNull(await tokenler.DogrulaAsync(token));
    }

    [Fact]
    public async Task Sil_RandevusuOlmayanUyeHayvanlariylaTamamenSilinir()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye123", Roller.Uye);
        var diger = await _o.KullaniciEkleAsync("diger@test.com", "uye123", Roller.Uye);
        await HayvanEkleAsync(uye, "uploads/pets/a.jpg");
        await HayvanEkleAsync(diger, "uploads/pets/b.jpg");
        await new McpTokenService(_o.Db, _saat).OlusturAsync(uye.Id, "Test");

        var sonuc = await Uyeler.SilAsync(uye.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Null(await _o.Kullanicilar.FindByIdAsync(uye.Id));
        Assert.Empty(_o.Db.McpTokenleri);
        Assert.Equal(["uploads/pets/a.jpg"], _foto.Silinenler);

        // Diğer üyeye dokunulmaz.
        Assert.Equal(diger.Id, (await _o.Db.EvcilHayvanlar.AsNoTracking().SingleAsync()).SahipId);
        Assert.Equal(1, await _o.Db.AsiKayitlari.CountAsync());
    }

    [Fact]
    public async Task Sil_RandevusuOlanUyePasifOlur_GecmisKalir()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye123", Roller.Uye);
        var hayvan = await HayvanEkleAsync(uye, "uploads/pets/a.jpg");
        await RandevuEkleAsync(hayvan, RandevuDurumu.Tamamlandi, _saat.Simdi.AddDays(-5));
        await RandevuEkleAsync(hayvan, RandevuDurumu.Iptal, _saat.Simdi.AddDays(5));
        await RandevuEkleAsync(hayvan, RandevuDurumu.Onaylandi, _saat.Simdi.AddDays(6));

        var sonuc = await Uyeler.SilAsync(uye.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Contains("pasife alındı", sonuc.Mesaj);
        var bilgi = (await Uyeler.GetirAsync(uye.Id))!;
        Assert.False(bilgi.IsActive);
        Assert.Equal(3, bilgi.RandevuSayisi);
        Assert.Equal(1, bilgi.GelecekRandevuSayisi); // iptal edilen sayılmaz
        Assert.Equal(3, await _o.Db.Randevular.CountAsync());
        Assert.Empty(_foto.Silinenler);
    }

    [Fact]
    public async Task AktifEt_PasifUyeTekrarGirebilir()
    {
        var uye = await _o.KullaniciEkleAsync("uye@test.com", "uye123", Roller.Uye);
        await RandevuEkleAsync(await HayvanEkleAsync(uye), RandevuDurumu.Tamamlandi, _saat.Simdi.AddDays(-5));
        await Uyeler.SilAsync(uye.Id);
        Assert.False(await GirebilirMiAsync("uye@test.com"));

        var sonuc = await Uyeler.AktifEtAsync(uye.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.True(await GirebilirMiAsync("uye@test.com"));
    }

    [Fact]
    public async Task AktifEt_PasifHekimTekrarGirebilir_KlinigiPasifseMesajdaYazar()
    {
        var hekim = await _o.HekimEkleAsync("hekim@test.com", "uye123");
        var hekimler = new VeterinerService(_o.Db, _o.Kullanicilar);
        await hekimler.PasifeAlAsync(hekim.Id);
        Assert.False(await GirebilirMiAsync("hekim@test.com"));

        Assert.Equal("Hekim aktif edildi.", (await hekimler.AktifEtAsync(hekim.Id)).Mesaj);
        Assert.True(await GirebilirMiAsync("hekim@test.com"));

        hekim.Klinik.IsActive = false;
        await _o.Db.SaveChangesAsync();
        Assert.Contains("kliniği pasif", (await hekimler.AktifEtAsync(hekim.Id)).Mesaj);
        Assert.Equal(HataTuru.Bulunamadi, (await hekimler.AktifEtAsync(9999)).HataTuru);
    }

    [Fact]
    public async Task UyeOlmayanHesapDuzenlenemezVeSilinemez()
    {
        var yonetici = await _o.KullaniciEkleAsync("admin@test.com", "admin123", Roller.Admin);
        var hekim = await _o.HekimEkleAsync("hekim@test.com", "vet123");

        foreach (var id in new[] { yonetici.Id, hekim.UserId, "yok" })
        {
            Assert.Equal(HataTuru.Bulunamadi, (await Uyeler.SilAsync(id)).HataTuru);
            Assert.Equal(HataTuru.Bulunamadi, (await Uyeler.AktifEtAsync(id)).HataTuru);
            Assert.Equal(HataTuru.Bulunamadi,
                (await Uyeler.GuncelleAsync(id, new UyeGirdisi("A", "B", "x@test.com", false))).HataTuru);
        }

        Assert.Equal(2, await _o.Db.Users.CountAsync());
    }

    private sealed class SahteFotograf : IFotografService
    {
        public List<string?> Silinenler { get; } = [];
        public Task<IslemSonucu<string>> KaydetAsync(FotoGirdisi foto) => throw new NotSupportedException();
        public void Sil(string? goreceliYol) => Silinenler.Add(goreceliYol);
    }
}
