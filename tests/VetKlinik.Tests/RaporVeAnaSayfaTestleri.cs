using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// Hizmet raporundaki ödeme kayıtları ve ana sayfadaki "bugün yer var" bilgisi.
public class RaporVeAnaSayfaTestleri : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    private RaporService Raporlar => new(_o.Db);

    [Fact]
    public async Task OdemeKayitlari_SadeceUcretiAlinanlar_YenidenEskiye()
    {
        var erken = _o.RandevuEkle(9, 0, RandevuDurumu.Tamamlandi);
        var gec = _o.RandevuEkle(14, 0, RandevuDurumu.Tamamlandi, hayvan: _o.Kopek2);
        var ucretsiz = _o.RandevuEkle(15, 0, RandevuDurumu.Tamamlandi);
        ucretsiz.Ucret = 0m;
        _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);
        _o.RandevuEkle(11, 0, RandevuDurumu.Onaylandi);
        _o.RandevuEkle(13, 0, RandevuDurumu.Reddedildi);
        _o.RandevuEkle(16, 0, RandevuDurumu.Iptal);
        await _o.Db.SaveChangesAsync();

        var sonuc = await Raporlar.OdemeKayitlariAsync(null, null, null, _o.AdminCtx);

        Assert.Equal([gec.Id, erken.Id], sonuc.Veri!.Select(k => k.RandevuId).ToArray());
        var kayit = sonuc.Veri![0];
        Assert.Equal(gec.Baslangic, kayit.Tarih);
        Assert.Equal("Genel muayene", kayit.HizmetAdi);
        Assert.Equal("Karabaş", kayit.HayvanAdi);
        Assert.Equal("Murat Çelik", kayit.SahipAdSoyad);
        Assert.Equal("Ayşe Kaya", kayit.HekimAdSoyad);
        Assert.Equal("Pati Veteriner", kayit.KlinikAdi);
        Assert.Equal(500m, kayit.Tutar);
    }

    [Fact]
    public async Task OdemeKayitlari_TarihVeKlinikFiltresi_BitisGunuDahil()
    {
        _o.RandevuEkle(9, 0, RandevuDurumu.Tamamlandi);
        var gun = TestOrtami.Pazartesi;

        async Task<int> Say(DateOnly? bas, DateOnly? bit, int? klinik) =>
            (await Raporlar.OdemeKayitlariAsync(bas, bit, klinik, _o.AdminCtx)).Veri!.Count;

        Assert.Equal(1, await Say(gun, gun, _o.Klinik.Id));
        Assert.Equal(0, await Say(gun.AddDays(1), null, null));
        Assert.Equal(0, await Say(null, gun.AddDays(-1), null));
        Assert.Equal(0, await Say(null, null, 9999));
    }

    [Fact]
    public async Task OdemeKayitlari_YoneticiOlmayanaYasak_TersTarihGecersiz()
    {
        Assert.Equal(HataTuru.Yasak, (await Raporlar.OdemeKayitlariAsync(null, null, null, _o.Uye1Ctx)).HataTuru);
        Assert.Equal(HataTuru.Yasak, (await Raporlar.OdemeKayitlariAsync(null, null, null, _o.HekimCtx(_o.Hekim))).HataTuru);

        var ters = await Raporlar.OdemeKayitlariAsync(TestOrtami.Pazartesi, TestOrtami.Pazartesi.AddDays(-1), null, _o.AdminCtx);
        Assert.Equal(HataTuru.Gecersiz, ters.HataTuru);
    }

    [Fact]
    public async Task BugunYerVar_SadeceBugunBosSaatVarsaDogru()
    {
        var servis = new BosSaatPanosuService(_o.Db, _o.Servis, _o.Saat);

        // Cuma: hekim sadece Pazartesi çalışıyor.
        Assert.False(await servis.BugunYerVarMiAsync());

        _o.Saat.Simdi = TestOrtami.Pazartesi.ToDateTime(new TimeOnly(8, 0));
        Assert.True(await servis.BugunYerVarMiAsync());

        _o.Saat.Simdi = TestOrtami.Pazartesi.ToDateTime(new TimeOnly(17, 0)); // son blok bitti
        Assert.False(await servis.BugunYerVarMiAsync());
    }
}
