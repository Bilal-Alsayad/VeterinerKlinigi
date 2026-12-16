using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// T12 - T22: RandevuService kuralları, SQLite in-memory üzerinde.
public class RandevuServisTests : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    [Fact]
    public async Task BekleyenRandevu_YeniCakisanRandevuyuEngeller()
    {
        _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);

        // Aynı hekim, 10:15: Pamuk değil Karabaş'ın randevusu olsun ki hayvan çakışması karışmasın.
        var sonuc = await _o.Servis.OlusturAsync(
            _o.Talep(10, 15, hayvan: _o.Kopek2), new KullaniciBaglami(_o.Uye2.Id, false, null));

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Cakisma, sonuc.HataTuru);
        Assert.Contains("başka bir randevusu var", sonuc.Mesaj);
    }

    [Theory]
    [InlineData(RandevuDurumu.Reddedildi)]
    [InlineData(RandevuDurumu.Iptal)]
    public async Task ReddedilenVeIptalRandevu_Engellemez(RandevuDurumu durum)
    {
        _o.RandevuEkle(10, 0, durum);

        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0), _o.Uye1Ctx);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
    }

    [Fact]
    public async Task BaskaKullanicininHayvani_Bulunamadi()
    {
        // Uye1, Uye2'nin köpeği Karabaş için randevu almaya çalışıyor.
        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0, hayvan: _o.Kopek2), _o.Uye1Ctx);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Bulunamadi, sonuc.HataTuru);
    }

    [Fact]
    public async Task HekimHizmetiVermiyor_Gecersiz()
    {
        var verilmeyenHizmet = new Hizmet { Klinik = _o.Klinik, Ad = "Ameliyat", SureDakika = 60, Ucret = 2000m };
        _o.Db.Hizmetler.Add(verilmeyenHizmet);
        _o.Db.SaveChanges();

        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0, hizmet: verilmeyenHizmet), _o.Uye1Ctx);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Equal("Seçilen hekim bu hizmeti vermiyor.", sonuc.Mesaj);
    }

    [Fact]
    public async Task EgzotikHayvan_UzmanligiOlmayanHekimle_Gecersiz()
    {
        var egzotik = new Uzmanlik { Ad = "Egzotik hayvan" };
        var kus = new Tur { Ad = "Kuş", GerekliUzmanlik = egzotik };
        var papagan = new EvcilHayvan
        {
            Sahip = _o.Uye1, Ad = "Cıvıl", Tur = kus, Irk = "Muhabbet", DogumTarihi = new DateOnly(2024, 1, 1), Kilo = 0.1m
        };
        _o.Db.AddRange(egzotik, kus, papagan);
        _o.Db.SaveChanges();

        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0, hayvan: papagan), _o.Uye1Ctx);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Contains("Egzotik hayvan", sonuc.Mesaj);

        // Hekime uzmanlık eklenince aynı randevu alınabilir.
        _o.Hekim.Uzmanliklar.Add(egzotik);
        _o.Db.SaveChanges();
        var tekrar = await _o.Servis.OlusturAsync(_o.Talep(10, 0, hayvan: papagan), _o.Uye1Ctx);
        Assert.True(tekrar.Basarili, tekrar.Mesaj);
    }

    [Fact]
    public async Task KlinikTatili_Gecersiz()
    {
        _o.Db.KlinikTatilleri.Add(new KlinikTatil { KlinikId = _o.Klinik.Id, Tarih = TestOrtami.Pazartesi });
        _o.Db.SaveChanges();

        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0), _o.Uye1Ctx);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Equal("Klinik bu tarihte tatil.", sonuc.Mesaj);
    }

    [Fact]
    public async Task HekimIzni_Gecersiz()
    {
        _o.Db.VeterinerIzinleri.Add(new VeterinerIzin { VeterinerId = _o.Hekim.Id, Tarih = TestOrtami.Pazartesi });
        _o.Db.SaveChanges();

        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0), _o.Uye1Ctx);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Equal("Hekim bu tarihte izinli.", sonuc.Mesaj);
    }

    [Fact]
    public async Task HizmetUcretiDegisince_RandevuUcretiDegismez()
    {
        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0), _o.Uye1Ctx);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);

        _o.Hizmet.Ucret = 900m;
        _o.Hizmet.SureDakika = 45;
        _o.Db.SaveChanges();

        var kayitli = await _o.Db.Randevular.AsNoTracking().SingleAsync();
        Assert.Equal(500m, kayitli.Ucret);
        Assert.Equal(30, kayitli.SureDakika);
    }

    [Fact]
    public async Task Uye_24SaatKuraliylaIptal()
    {
        var randevu = _o.RandevuEkle(10, 0, RandevuDurumu.Onaylandi);

        // 23 saat kala: üye iptal edemez.
        _o.Saat.Simdi = randevu.Baslangic.AddHours(-23);
        var reddedilen = await _o.Servis.IptalAsync(randevu.Id, _o.Uye1Ctx);
        Assert.False(reddedilen.Basarili);
        Assert.Equal(HataTuru.Gecersiz, reddedilen.HataTuru);
        Assert.Equal("Randevuya 24 saatten az kaldığı için iptal edilemez.", reddedilen.Mesaj);

        // Aynı anda yönetici iptal edebilir (24 saat sınırı yok).
        var adminSonuc = await _o.Servis.IptalAsync(randevu.Id, _o.AdminCtx);
        Assert.True(adminSonuc.Basarili, adminSonuc.Mesaj);
        Assert.Equal(RandevuDurumu.Iptal, adminSonuc.Veri!.Durum);
    }

    [Fact]
    public async Task Uye_25SaatKalaIptalEdebilir()
    {
        var randevu = _o.RandevuEkle(10, 0, RandevuDurumu.Onaylandi);

        _o.Saat.Simdi = randevu.Baslangic.AddHours(-25);
        var sonuc = await _o.Servis.IptalAsync(randevu.Id, _o.Uye1Ctx);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(RandevuDurumu.Iptal, sonuc.Veri!.Durum);
    }

    [Fact]
    public async Task UygunSaatlerinHepsi_KontrolEtAsyncdenGecer()
    {
        // Engelleyen randevular: hekimin 10:00'daki bekleyen ve 14:00'daki onaylı randevusu.
        _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor, hayvan: _o.Kopek2);
        _o.RandevuEkle(14, 0, RandevuDurumu.Onaylandi, sureDakika: 45, hayvan: _o.Kopek2);

        var sonuc = await _o.Servis.UygunSaatleriGetirAsync(_o.Hizmet.Id, TestOrtami.Pazartesi, _o.Uye1Ctx, _o.Kopek1.Id);
        Assert.True(sonuc.Basarili, sonuc.Mesaj);

        var hekim = Assert.Single(sonuc.Veri!.Hekimler);
        Assert.NotEmpty(hekim.Saatler);
        Assert.DoesNotContain("10:00", hekim.Saatler);
        Assert.DoesNotContain("14:15", hekim.Saatler);
        Assert.DoesNotContain("12:00", hekim.Saatler); // öğle arası: hekim 12-13 müsait değil
        Assert.Contains("09:00", hekim.Saatler);
        Assert.Contains("10:30", hekim.Saatler);       // bitişik olduğu için serbest

        foreach (var saat in hekim.Saatler)
        {
            var baslangic = TestOrtami.Pazartesi.ToDateTime(TimeOnly.Parse(saat));
            var kontrol = await _o.Servis.KontrolEtAsync(
                new RandevuTalebi(_o.Kopek1.Id, _o.Hizmet.Id, hekim.VeterinerId, baslangic), _o.Uye1Ctx);
            Assert.True(kontrol.Basarili, $"{saat} listede ama KontrolEtAsync reddetti: {kontrol.Mesaj}");
        }
    }

    [Fact]
    public async Task DoluSaatler_ListedeAyriGelir_SecilemezVeNedeniRandevuCakismasi()
    {
        // Hizmet 30 dk, saatler 15 dk arayla. Hekimin 10:00-10:30 ve 14:00-14:45 randevuları var, 16:00'daki iptal edilmiş.
        _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor, hayvan: _o.Kopek2);
        _o.RandevuEkle(14, 0, RandevuDurumu.Onaylandi, sureDakika: 45, hayvan: _o.Kopek2);
        _o.RandevuEkle(16, 0, RandevuDurumu.Iptal, hayvan: _o.Kopek2);

        var sonuc = await _o.Servis.UygunSaatleriGetirAsync(_o.Hizmet.Id, TestOrtami.Pazartesi, _o.Uye1Ctx, _o.Kopek1.Id);
        var hekim = Assert.Single(sonuc.Veri!.Hekimler);

        Assert.Equal(["09:45", "10:00", "10:15", "13:45", "14:00", "14:15", "14:30"], hekim.DoluSaatler);
        Assert.Empty(hekim.Saatler.Intersect(hekim.DoluSaatler));
        Assert.DoesNotContain("12:00", hekim.DoluSaatler); // öğle arası randevu değil, hiç gösterilmez
        Assert.Contains("16:00", hekim.Saatler);            // iptal edilen randevu saati doldurmaz

        foreach (var saat in hekim.DoluSaatler)
        {
            var baslangic = TestOrtami.Pazartesi.ToDateTime(TimeOnly.Parse(saat));
            var kontrol = await _o.Servis.KontrolEtAsync(
                new RandevuTalebi(_o.Kopek1.Id, _o.Hizmet.Id, hekim.VeterinerId, baslangic), _o.Uye1Ctx);
            Assert.False(kontrol.Basarili, $"{saat} dolu görünüyor ama alınabiliyor");
            Assert.Contains("randevusu var", kontrol.Mesaj);
        }
    }

    [Fact]
    public async Task DoluSaatler_HayvaninBaskaRandevusuDaSaatiDoldurur_GecmisSaatlerGosterilmez()
    {
        // Seçilen hayvanın (Kopek1) 11:00'de başka bir hekimle randevusu var: o saat iki hekimde de dolu görünür.
        var hekim2 = _o.YeniHekim("hekim2@test.com", "Mehmet", "Demir");
        _o.Db.Veterinerler.Add(hekim2);
        _o.Db.SaveChanges();
        _o.RandevuEkle(11, 0, RandevuDurumu.Bekliyor, hekim: hekim2);
        _o.Saat.Simdi = TestOrtami.Pazartesi.ToDateTime(new TimeOnly(9, 50));

        var sonuc = await _o.Servis.UygunSaatleriGetirAsync(_o.Hizmet.Id, TestOrtami.Pazartesi, _o.Uye1Ctx, _o.Kopek1.Id);
        Assert.Equal(2, sonuc.Veri!.Hekimler.Count);

        foreach (var hekim in sonuc.Veri.Hekimler)
        {
            Assert.Contains("11:00", hekim.DoluSaatler);
            Assert.DoesNotContain("09:45", hekim.Saatler.Concat(hekim.DoluSaatler)); // geçmiş saat ne boş ne dolu
            Assert.Equal("10:00", hekim.Saatler[0]);
        }
    }

    [Fact]
    public async Task Onayla_CakismayiTekrarKontrolEder()
    {
        // İki bekleyen randevu birbiriyle çakışıyor (veritabanına doğrudan yazıldı).
        var ilk = _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);
        var ikinci = _o.RandevuEkle(10, 15, RandevuDurumu.Bekliyor, hayvan: _o.Kopek2);

        var ilkOnay = await _o.Servis.OnaylaAsync(ilk.Id, _o.AdminCtx);
        Assert.True(ilkOnay.Basarili, ilkOnay.Mesaj);

        var ikinciOnay = await _o.Servis.OnaylaAsync(ikinci.Id, _o.AdminCtx);
        Assert.False(ikinciOnay.Basarili);
        Assert.Equal(HataTuru.Cakisma, ikinciOnay.HataTuru);

        // İkinci randevu hâlâ Bekliyor.
        var kayitli = await _o.Db.Randevular.AsNoTracking().SingleAsync(r => r.Id == ikinci.Id);
        Assert.Equal(RandevuDurumu.Bekliyor, kayitli.Durum);
    }

    [Fact]
    public async Task Onayla_SaatiGecmisRandevuyuOnaylamaz_AmaReddetVeIptalCalisir()
    {
        var reddedilecek = _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);
        var iptalEdilecek = _o.RandevuEkle(11, 0, RandevuDurumu.Bekliyor);
        _o.Saat.Simdi = iptalEdilecek.Baslangic; // biri geçmişte, diğeri tam başlangıç anında

        foreach (var id in new[] { reddedilecek.Id, iptalEdilecek.Id })
        {
            var onay = await _o.Servis.OnaylaAsync(id, _o.AdminCtx);
            Assert.Equal(HataTuru.Gecersiz, onay.HataTuru);
            Assert.Equal("Saati geçmiş randevu onaylanamaz.", onay.Mesaj);
            Assert.Equal(RandevuDurumu.Bekliyor, (await _o.Db.Randevular.AsNoTracking().SingleAsync(r => r.Id == id)).Durum);
        }

        // Cevapsız kalan eski talep yine de kapatılabilir.
        Assert.True((await _o.Servis.ReddetAsync(reddedilecek.Id, null, _o.HekimCtx(_o.Hekim))).Basarili);
        Assert.True((await _o.Servis.IptalAsync(iptalEdilecek.Id, _o.AdminCtx)).Basarili);
    }

    [Fact]
    public async Task YeniRandevu_BekliyorBaslar()
    {
        var sonuc = await _o.Servis.OlusturAsync(_o.Talep(10, 0), _o.Uye1Ctx);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.Equal(RandevuDurumu.Bekliyor, sonuc.Veri!.Durum);
        Assert.Equal(500m, sonuc.Veri.Ucret);
        Assert.Equal(TestOrtami.Pazartesi.ToDateTime(new TimeOnly(10, 30)), sonuc.Veri.Bitis);
    }
}
