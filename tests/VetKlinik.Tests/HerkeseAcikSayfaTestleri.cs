using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// M9: herkese açık sayfalar (plane.md 7.1): ana sayfa ve klinik detayı. "Şu an açık" rozeti (0.5).
public class HerkeseAcikSayfaTestleri : IDisposable
{
    // "Şimdi" 2030-01-04 Cuma 12:00; klinik Pzt-Cum 09-18 açık (TestOrtami).
    private static readonly DateOnly Bugun = new(2030, 1, 4);

    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    private HerkeseAcikService Servis => new(_o.Db, _o.Saat);

    [Theory]
    [InlineData(8, 59, false)]
    [InlineData(9, 0, true)]
    [InlineData(17, 59, true)]
    [InlineData(18, 0, false)]
    public async Task SuAnAcik_AcilisDahil_KapanisHaric(int saat, int dakika, bool beklenen)
    {
        _o.Saat.Simdi = Bugun.ToDateTime(new TimeOnly(saat, dakika));

        var klinik = Assert.Single((await Servis.AnaSayfaAsync()).Klinikler);

        Assert.Equal(beklenen, klinik.SuAnAcik);
        Assert.Equal("09:00–18:00", klinik.BugunMetni);
    }

    [Fact]
    public async Task TatilGununde_Kapali_VeTatilYazar()
    {
        _o.Db.KlinikTatilleri.Add(new KlinikTatil { KlinikId = _o.Klinik.Id, Tarih = Bugun, Aciklama = "Bakım" });
        _o.Db.SaveChanges();

        var klinik = Assert.Single((await Servis.AnaSayfaAsync()).Klinikler);

        Assert.False(klinik.SuAnAcik);
        Assert.Equal("Tatil", klinik.BugunMetni);
    }

    [Fact]
    public async Task CalismaSatiriOlmayanGunde_Kapali()
    {
        _o.Saat.Simdi = new DateTime(2030, 1, 5, 12, 0, 0); // Cumartesi

        var klinik = Assert.Single((await Servis.AnaSayfaAsync()).Klinikler);

        Assert.False(klinik.SuAnAcik);
        Assert.Equal("Kapalı", klinik.BugunMetni);
    }

    [Fact]
    public async Task AnaSayfa_SadeceAktifKlinikHizmetVeHekim()
    {
        var pasifKlinik = new Klinik { Ad = "Kapanan", Adres = "x", Telefon = "1", IsActive = false };
        var pasifKliniktekiHekim = _o.YeniHekim("hekim3@test.com", "Can", "Yıldız");
        pasifKliniktekiHekim.Klinik = pasifKlinik;
        pasifKliniktekiHekim.Hizmetler.Clear();
        var pasifHekim = _o.YeniHekim("hekim4@test.com", "Zeynep", "Arslan");
        pasifHekim.IsActive = false;
        _o.Db.AddRange(pasifKlinik, pasifKliniktekiHekim, pasifHekim,
            new Hizmet { Klinik = _o.Klinik, Ad = "Eski hizmet", SureDakika = 10, Ucret = 1m, IsActive = false });
        _o.Db.SaveChanges();

        var veri = await Servis.AnaSayfaAsync();

        var klinik = Assert.Single(veri.Klinikler);
        Assert.Equal(_o.Klinik.Id, klinik.Id);
        Assert.Equal(["Genel muayene"], klinik.Hizmetler);
        Assert.Equal(1, veri.AktifKlinikSayisi);
        Assert.Equal(1, veri.AktifHekimSayisi);
    }

    [Fact]
    public async Task KlinikSayfasi_SaatlerHizmetlerHekimler_VeSadeceGelecekTatiller()
    {
        var uzmanlik = new Uzmanlik { Ad = "Cerrahi" };
        _o.Hekim.Uzmanliklar.Add(uzmanlik);
        var pasifHekim = _o.YeniHekim("hekim4@test.com", "Zeynep", "Arslan");
        pasifHekim.IsActive = false;
        _o.Db.AddRange(pasifHekim,
            new Hizmet { Klinik = _o.Klinik, Ad = "Eski hizmet", SureDakika = 10, Ucret = 1m, IsActive = false },
            new KlinikTatil { Klinik = _o.Klinik, Tarih = Bugun.AddDays(-1), Aciklama = "geçmiş" },
            new KlinikTatil { Klinik = _o.Klinik, Tarih = Bugun.AddDays(30), Aciklama = "sonra" },
            new KlinikTatil { Klinik = _o.Klinik, Tarih = Bugun.AddDays(10), Aciklama = "yakın" });
        _o.Db.SaveChanges();

        var sonuc = await Servis.KlinikGetirAsync(_o.Klinik.Id);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var k = sonuc.Veri!;
        Assert.Equal(7, k.Saatler.Count);
        Assert.Equal(DayOfWeek.Monday, k.Saatler[0].Gun);
        Assert.Equal("09:00–18:00", k.Saatler[0].Metin);
        Assert.Equal("Kapalı", k.Saatler[6].Metin);
        Assert.Equal(DayOfWeek.Friday, Assert.Single(k.Saatler, s => s.Bugun).Gun);
        Assert.Equal(["yakın", "sonra"], k.Tatiller.Select(t => t.Aciklama));
        var hizmet = Assert.Single(k.Hizmetler);
        Assert.Equal((30, 500m), (hizmet.SureDakika, hizmet.Ucret));
        var hekim = Assert.Single(k.Hekimler);
        Assert.Equal("Ayşe Kaya", hekim.AdSoyad);
        Assert.Equal(["Cerrahi"], hekim.Uzmanliklar);
        Assert.Equal(1, hekim.HizmetSayisi);
    }

    [Fact]
    public async Task KlinikSayfasi_PasifVeyaOlmayanKlinik_Bulunamadi()
    {
        _o.Klinik.IsActive = false;
        _o.Db.SaveChanges();

        Assert.Equal(HataTuru.Bulunamadi, (await Servis.KlinikGetirAsync(_o.Klinik.Id)).HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, (await Servis.KlinikGetirAsync(9999)).HataTuru);
    }
}
