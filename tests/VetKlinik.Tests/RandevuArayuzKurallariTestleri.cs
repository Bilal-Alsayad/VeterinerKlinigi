using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// M6: arayüzdeki butonların görünme kuralları (servisle aynı kural) ve rezervasyon sayfasının hizmet listesi.
public class RandevuArayuzKurallariTestleri : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    // Randevuyu Include'larla (hayvan sahibi dahil) yükler; butonlar bu alanlara bakar.
    private async Task<Randevu> YukleAsync(Randevu r) =>
        (await _o.Servis.GetirAsync(r.Id, _o.AdminCtx)).Veri!;

    [Fact]
    public async Task IptalButonu_24SaatinUstundeGorunur_TamOlarak24SaatteGorunmez()
    {
        // "Şimdi" 2030-01-04 12:00. Pazartesi 2030-01-07 12:00 randevusu: tam 72 saat sonra.
        var uzak = await YukleAsync(_o.RandevuEkle(12, 0, RandevuDurumu.Onaylandi));
        Assert.True(_o.Servis.IptalEdilebilirMi(uzak, _o.Uye1Ctx));

        // Şimdiyi tam 24 saat öncesine al: "24 saatten FAZLA" gerektiği için iptal edilemez.
        _o.Saat.Simdi = uzak.Baslangic.AddHours(-24);
        Assert.False(_o.Servis.IptalEdilebilirMi(uzak, _o.Uye1Ctx));
        var tamSinir = await _o.Servis.IptalAsync(uzak.Id, _o.Uye1Ctx);
        Assert.Equal(HataTuru.Gecersiz, tamSinir.HataTuru);       // sunucu da aynı kararı verir

        // Bir dakika fazlası yeter.
        _o.Saat.Simdi = uzak.Baslangic.AddHours(-24).AddMinutes(-1);
        Assert.True(_o.Servis.IptalEdilebilirMi(uzak, _o.Uye1Ctx));
        Assert.True((await _o.Servis.IptalAsync(uzak.Id, _o.Uye1Ctx)).Basarili);
    }

    [Fact]
    public async Task IptalButonu_AdminHerZamanGorur_BaskasininRandevusunuVeSonDurumlariGormez()
    {
        var yakin = await YukleAsync(_o.RandevuEkle(12, 0, RandevuDurumu.Bekliyor));
        _o.Saat.Simdi = yakin.Baslangic.AddHours(-1);

        Assert.True(_o.Servis.IptalEdilebilirMi(yakin, _o.AdminCtx));            // admin için 24 saat sınırı yok
        Assert.False(_o.Servis.IptalEdilebilirMi(yakin, _o.Uye1Ctx));            // üye: 24 saatten az
        Assert.False(_o.Servis.IptalEdilebilirMi(yakin, _o.HekimCtx(_o.Hekim))); // hekim iptal edemez

        _o.Saat.Simdi = TestOrtami.SimdiVarsayilan;
        Assert.False(_o.Servis.IptalEdilebilirMi(yakin, new KullaniciBaglami(_o.Uye2.Id, false, null))); // başkasının randevusu
        yakin.Durum = RandevuDurumu.Reddedildi;
        Assert.False(_o.Servis.IptalEdilebilirMi(yakin, _o.AdminCtx));           // son durum
    }

    [Fact]
    public async Task TamamlaButonu_SadeceSaatiGelmisOnaylanmisRandevudaGorunur()
    {
        var onayli = await YukleAsync(_o.RandevuEkle(10, 0, RandevuDurumu.Onaylandi));
        var bekleyen = await YukleAsync(_o.RandevuEkle(11, 0, RandevuDurumu.Bekliyor));

        Assert.False(_o.Servis.TamamlanabilirMi(onayli));         // henüz başlamadı

        _o.Saat.Simdi = onayli.Baslangic;                         // tam başlangıç anı: izin var (servis "<" ile reddeder)
        Assert.True(_o.Servis.TamamlanabilirMi(onayli));
        Assert.False(_o.Servis.TamamlanabilirMi(bekleyen));       // onaylanmadı
    }

    [Fact]
    public async Task OnaylaButonu_SaatiGecinceGizlenir_ReddetVeIptalKalir()
    {
        var bekleyen = await YukleAsync(_o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor));

        var once = RandevuSatiri.Olustur(bekleyen, _o.AdminCtx, _o.Servis);
        Assert.True(once.Onaylanabilir);
        Assert.True(once.Reddedilebilir);

        _o.Saat.Simdi = bekleyen.Baslangic;                       // tam başlangıç anı: artık onaylanamaz
        var sonra = RandevuSatiri.Olustur(bekleyen, _o.AdminCtx, _o.Servis);
        Assert.False(sonra.Onaylanabilir);
        Assert.True(sonra.Reddedilebilir);
        Assert.True(sonra.Iptalable);

        var hekim = RandevuSatiri.Olustur(bekleyen, _o.HekimCtx(_o.Hekim), _o.Servis);
        Assert.False(hekim.Onaylanabilir);
        Assert.True(hekim.Reddedilebilir);
    }

    [Fact]
    public async Task KlinikHizmetleri_SadeceAktifOlanlar_PasifVeyaYokKlinikBulunamadi()
    {
        var hizmetler = new HizmetService(_o.Db);
        _o.Db.Hizmetler.Add(new Hizmet { Klinik = _o.Klinik, Ad = "Pasif hizmet", SureDakika = 30, Ucret = 100m, IsActive = false });
        await _o.Db.SaveChangesAsync();

        var sonuc = await hizmetler.KlinikHizmetleriAsync(_o.Klinik.Id);
        Assert.True(sonuc.Basarili);
        Assert.Equal(["Genel muayene"], sonuc.Veri!.Select(h => h.Ad).ToArray());
        Assert.Equal(500m, sonuc.Veri![0].Ucret);

        Assert.Equal(HataTuru.Bulunamadi, (await hizmetler.KlinikHizmetleriAsync(9999)).HataTuru);

        _o.Klinik.IsActive = false;
        await _o.Db.SaveChangesAsync();
        Assert.Equal(HataTuru.Bulunamadi, (await hizmetler.KlinikHizmetleriAsync(_o.Klinik.Id)).HataTuru);
    }
}
