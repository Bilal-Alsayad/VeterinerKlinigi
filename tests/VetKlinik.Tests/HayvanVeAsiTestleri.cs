using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// M5: evcil hayvan kuralları, fotoğraf yükleme ve aşı kayıtları. SQLite in-memory + geçici klasör.
public class HayvanVeAsiTestleri : IDisposable
{
    // "Şimdi" 2030-01-04 12:00 (TestOrtami).
    private static readonly DateOnly Bugun = new(2030, 1, 4);

    private readonly TestOrtami _o = new();
    private readonly string _geciciKlasor = Path.Combine(Path.GetTempPath(), "vk-test-" + Guid.NewGuid().ToString("N"));
    private readonly FotografService _foto;
    private readonly AsiService _asi;
    private readonly EvcilHayvanService _hayvanlar;

    public HayvanVeAsiTestleri()
    {
        _foto = new FotografService(_geciciKlasor);
        _asi = new AsiService(_o.Db, _o.Saat);
        _hayvanlar = new EvcilHayvanService(_o.Db, _o.Saat, _foto, _asi);
    }

    public void Dispose()
    {
        _o.Dispose();
        if (Directory.Exists(_geciciKlasor))
        {
            Directory.Delete(_geciciKlasor, recursive: true);
        }
    }

    private static readonly byte[] PngBaslik = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0];

    private static FotoGirdisi Foto(string ad, string tip, byte[] icerik) =>
        new(ad, tip, icerik.Length, new MemoryStream(icerik));

    private HayvanGirdisi Girdi(string ad = "Boncuk", DateOnly? dogum = null, decimal kilo = 4.5m) =>
        new(ad, _o.Kopek.Id, "Tekir", dogum ?? new DateOnly(2024, 5, 10), kilo);

    // Hekimin Kopek1 ile bir randevusu olsun ki "hastası" sayılsın.
    private void HekimHastasiYap() => _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);

    // Pasife alınan hayvanı üye düzenleyerek geri açamaz; tekrar aktifleştirme sadece yöneticide.
    [Fact]
    public async Task Hayvan_UyeDuzenlemesi_PasifHayvaniAktiflestirmez()
    {
        await _hayvanlar.PasifeAlAsync(_o.Kopek1.Id, _o.Uye1Ctx);

        var sonuc = await _hayvanlar.GuncelleAsync(_o.Kopek1.Id, Girdi("Pamuk"), null, _o.Uye1Ctx);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.False((await _o.Db.EvcilHayvanlar.AsNoTracking().SingleAsync(h => h.Id == _o.Kopek1.Id)).IsActive);
    }

    [Fact]
    public async Task Hayvan_AdminPasifHayvaniAktiflestirebilir()
    {
        await _hayvanlar.PasifeAlAsync(_o.Kopek1.Id, _o.AdminCtx);

        await _hayvanlar.GuncelleAsync(_o.Kopek1.Id, Girdi("Pamuk"), null, _o.AdminCtx);

        Assert.True((await _o.Db.EvcilHayvanlar.AsNoTracking().SingleAsync(h => h.Id == _o.Kopek1.Id)).IsActive);
    }

    // ---------- Fotoğraf ----------

    [Fact]
    public async Task Foto_GecerliPng_KaydedilirVeGuidAdiylaYolDoner()
    {
        var sonuc = await _foto.KaydetAsync(Foto("kedi.PNG", "image/png", PngBaslik));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        Assert.StartsWith("uploads/pets/", sonuc.Veri);
        Assert.EndsWith(".png", sonuc.Veri);
        Assert.True(File.Exists(Path.Combine(_geciciKlasor, "uploads", "pets", Path.GetFileName(sonuc.Veri!))));
    }

    [Fact]
    public async Task Foto_ExeYiJpgYapmak_Reddedilir()
    {
        var exe = new byte[] { (byte)'M', (byte)'Z', 0x90, 0, 3, 0, 0, 0, 4, 0, 0, 0 };

        var sonuc = await _foto.KaydetAsync(Foto("zararsiz.jpg", "image/jpeg", exe));

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Contains("2 MB", sonuc.Mesaj);
    }

    [Fact]
    public async Task Foto_UcMegabayt_Reddedilir()
    {
        var buyuk = new byte[3 * 1024 * 1024];
        buyuk[0] = 0xFF; buyuk[1] = 0xD8; buyuk[2] = 0xFF;

        var sonuc = await _foto.KaydetAsync(Foto("buyuk.jpg", "image/jpeg", buyuk));

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
    }

    [Theory]
    [InlineData("kedi.gif", "image/gif")]
    [InlineData("kedi.png", "text/plain")]
    [InlineData("kedi", "image/png")]
    public async Task Foto_YanlisUzantiVeyaContentType_Reddedilir(string ad, string tip)
    {
        var sonuc = await _foto.KaydetAsync(Foto(ad, tip, PngBaslik));

        Assert.False(sonuc.Basarili);
    }

    [Fact]
    public async Task Foto_Sil_SadeceKendiKlasorundekiDosyayiSiler()
    {
        var yuklenen = (await _foto.KaydetAsync(Foto("a.png", "image/png", PngBaslik))).Veri!;
        var disarida = Path.Combine(_geciciKlasor, "disarida.txt");
        File.WriteAllText(disarida, "silinmemeli");

        _foto.Sil("../../disarida.txt");  // klasör dışına çıkma denemesi
        _foto.Sil(yuklenen);

        Assert.True(File.Exists(disarida));
        Assert.False(File.Exists(Path.Combine(_geciciKlasor, yuklenen)));
    }

    // ---------- Yaş ----------

    [Theory]
    [InlineData("2026-01-15", "2029-03-20", "3 yaş 2 ay")]
    [InlineData("2026-01-15", "2029-01-14", "2 yaş 11 ay")]
    [InlineData("2026-01-15", "2027-01-15", "1 yaş")]
    [InlineData("2026-01-15", "2026-06-20", "5 ay")]
    [InlineData("2026-01-15", "2026-02-01", "1 aydan küçük")]
    public void Yas_Metni(string dogum, string bugun, string beklenen)
    {
        Assert.Equal(beklenen, YasHesabi.Metin(DateOnly.Parse(dogum), DateOnly.Parse(bugun)));
    }

    // ---------- Evcil hayvan ----------

    [Fact]
    public async Task Uye_HayvanEkler_SahipKendisiOlur()
    {
        var sonuc = await _hayvanlar.OlusturAsync(Girdi(), null, _o.Uye1Ctx);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var hayvan = await _o.Db.EvcilHayvanlar.SingleAsync(h => h.Id == sonuc.Veri);
        Assert.Equal(_o.Uye1.Id, hayvan.SahipId);
        Assert.True(hayvan.IsActive);
    }

    [Fact]
    public async Task AdminVeHekim_HayvanEkleyemez_Yasak()
    {
        Assert.Equal(HataTuru.Yasak, (await _hayvanlar.OlusturAsync(Girdi(), null, _o.AdminCtx)).HataTuru);
        Assert.Equal(HataTuru.Yasak, (await _hayvanlar.OlusturAsync(Girdi(), null, _o.HekimCtx(_o.Hekim))).HataTuru);
    }

    [Fact]
    public async Task Hayvan_GelecekDogumTarihiVeGecersizKilo_Gecersiz()
    {
        var gelecek = await _hayvanlar.OlusturAsync(Girdi(dogum: Bugun.AddDays(1)), null, _o.Uye1Ctx);
        var sifirKilo = await _hayvanlar.OlusturAsync(Girdi(kilo: 0m), null, _o.Uye1Ctx);
        var cokKilo = await _hayvanlar.OlusturAsync(Girdi(kilo: 1000m), null, _o.Uye1Ctx);
        var bugunDogan = await _hayvanlar.OlusturAsync(Girdi(dogum: Bugun), null, _o.Uye1Ctx);

        Assert.Equal(HataTuru.Gecersiz, gelecek.HataTuru);
        Assert.Equal(HataTuru.Gecersiz, sifirKilo.HataTuru);
        Assert.Equal(HataTuru.Gecersiz, cokKilo.HataTuru);
        Assert.True(bugunDogan.Basarili, bugunDogan.Mesaj);   // bugün doğan hayvan geçerli
    }

    [Fact]
    public async Task Uye_BaskasininHayvaniniGoremezDuzenleyemezSilemez_Bulunamadi()
    {
        var detay = await _hayvanlar.DetayGetirAsync(_o.Kopek2.Id, _o.Uye1Ctx);
        var duzenleme = await _hayvanlar.DuzenlemeGetirAsync(_o.Kopek2.Id, _o.Uye1Ctx);
        var guncelle = await _hayvanlar.GuncelleAsync(_o.Kopek2.Id, Girdi("HACK"), null, _o.Uye1Ctx);
        var sil = await _hayvanlar.PasifeAlAsync(_o.Kopek2.Id, _o.Uye1Ctx);

        Assert.Equal(HataTuru.Bulunamadi, detay.HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, duzenleme.HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, guncelle.HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, sil.HataTuru);
        Assert.Equal("Karabaş", (await _o.Db.EvcilHayvanlar.FindAsync(_o.Kopek2.Id))!.Ad);
    }

    [Fact]
    public async Task Hekim_HastasiniGorurAmaDuzenleyemez_BaskasininHayvaniniGoremez()
    {
        HekimHastasiYap();   // Pamuk (Uye1) hekimin hastası; Karabaş değil
        var ctx = _o.HekimCtx(_o.Hekim);

        var liste = await _hayvanlar.ListeleAsync(ctx);
        Assert.Equal(["Pamuk"], liste.Select(h => h.Ad).ToArray());

        var detay = await _hayvanlar.DetayGetirAsync(_o.Kopek1.Id, ctx);
        Assert.True(detay.Basarili);
        Assert.False(detay.Veri!.Duzenleyebilir);
        Assert.True(detay.Veri.AsiYonetebilir);

        Assert.Equal(HataTuru.Yasak, (await _hayvanlar.GuncelleAsync(_o.Kopek1.Id, Girdi(), null, ctx)).HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, (await _hayvanlar.DetayGetirAsync(_o.Kopek2.Id, ctx)).HataTuru);
    }

    [Fact]
    public async Task PasifHayvan_UyeListesindeGorunmez_AdminListesindeGorunur()
    {
        await _hayvanlar.PasifeAlAsync(_o.Kopek1.Id, _o.Uye1Ctx);

        Assert.Empty(await _hayvanlar.ListeleAsync(_o.Uye1Ctx));
        Assert.Contains(await _hayvanlar.ListeleAsync(_o.AdminCtx), h => h.Id == _o.Kopek1.Id && !h.IsActive);
        Assert.True((await _hayvanlar.DetayGetirAsync(_o.Kopek1.Id, _o.Uye1Ctx)).Basarili);   // geçmiş kaydı hâlâ açılır
    }

    [Fact]
    public async Task FotoDegisince_EskiDosyaSilinir_GecersizFotoHayvaniDegistirmez()
    {
        var olustur = await _hayvanlar.OlusturAsync(Girdi(), Foto("a.png", "image/png", PngBaslik), _o.Uye1Ctx);
        var eskiYol = (await _o.Db.EvcilHayvanlar.FindAsync(olustur.Veri))!.FotoYolu!;
        var eskiDosya = Path.Combine(_geciciKlasor, eskiYol);
        Assert.True(File.Exists(eskiDosya));

        // Geçersiz dosya: hata döner, ad değişmez, eski foto kalır.
        var kotu = await _hayvanlar.GuncelleAsync(olustur.Veri, Girdi("YeniAd"),
            Foto("x.jpg", "image/jpeg", [(byte)'M', (byte)'Z', 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]), _o.Uye1Ctx);
        _o.Db.ChangeTracker.Clear();
        Assert.False(kotu.Basarili);
        Assert.Equal("Boncuk", (await _o.Db.EvcilHayvanlar.FindAsync(olustur.Veri))!.Ad);
        Assert.True(File.Exists(eskiDosya));

        // Geçerli yeni dosya: yeni yol kaydedilir, eski dosya silinir.
        var iyi = await _hayvanlar.GuncelleAsync(olustur.Veri, Girdi("YeniAd"), Foto("b.png", "image/png", PngBaslik), _o.Uye1Ctx);
        _o.Db.ChangeTracker.Clear();
        Assert.True(iyi.Basarili, iyi.Mesaj);
        var yeniYol = (await _o.Db.EvcilHayvanlar.FindAsync(olustur.Veri))!.FotoYolu!;
        Assert.NotEqual(eskiYol, yeniYol);
        Assert.False(File.Exists(eskiDosya));
        Assert.True(File.Exists(Path.Combine(_geciciKlasor, yeniYol)));
    }

    [Fact]
    public async Task MuayeneGecmisi_SadeceTamamlananlariNotlaGosterir()
    {
        var tamam = _o.RandevuEkle(10, 0, RandevuDurumu.Tamamlandi);
        tamam.MuayeneNotu = "Genel durum iyi.";
        _o.RandevuEkle(11, 0, RandevuDurumu.Bekliyor);
        _o.RandevuEkle(12, 0, RandevuDurumu.Iptal);
        _o.Db.SaveChanges();

        var detay = await _hayvanlar.DetayGetirAsync(_o.Kopek1.Id, _o.Uye1Ctx);

        var muayene = Assert.Single(detay.Veri!.Muayeneler);
        Assert.Equal("Genel durum iyi.", muayene.Not);
        Assert.Equal("Genel muayene", muayene.HizmetAd);
        Assert.Equal("Ayşe Kaya", muayene.HekimAdSoyad);
    }

    // ---------- Aşı kayıtları ----------

    private static AsiGirdisi Asi(string ad = "Karma", string yapildi = "2029-12-01", string? sonraki = "2030-12-01") =>
        new(ad, DateOnly.Parse(yapildi), sonraki is null ? null : DateOnly.Parse(sonraki));

    [Fact]
    public async Task Hekim_HastasiIcinAsiEkler_UyeEkleyemez_BaskaHekimGoremez()
    {
        HekimHastasiYap();
        var hekim2 = _o.YeniHekim("hekim2@test.com", "Mehmet", "Demir");
        _o.Db.Veterinerler.Add(hekim2);
        _o.Db.SaveChanges();

        var hekimEkler = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(), _o.HekimCtx(_o.Hekim));
        var uyeEkler = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(), _o.Uye1Ctx);
        var digerHekim = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(), _o.HekimCtx(hekim2));      // hastası değil
        var adminEkler = await _asi.OlusturAsync(_o.Kopek2.Id, Asi(), _o.AdminCtx);

        Assert.True(hekimEkler.Basarili, hekimEkler.Mesaj);
        Assert.Equal(HataTuru.Yasak, uyeEkler.HataTuru);          // kendi hayvanı: görür ama yazamaz
        Assert.Equal(HataTuru.Bulunamadi, digerHekim.HataTuru);   // görmediği hayvan: 404
        Assert.True(adminEkler.Basarili);
    }

    [Fact]
    public async Task Asi_TarihKurallari_Gecersiz()
    {
        HekimHastasiYap();
        var ctx = _o.HekimCtx(_o.Hekim);

        var gelecek = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(yapildi: "2030-01-05"), ctx);
        var oncekiDoz = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(yapildi: "2029-12-01", sonraki: "2029-11-01"), ctx);
        var ayniGun = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(yapildi: "2029-12-01", sonraki: "2029-12-01"), ctx);
        var bos = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(ad: "  "), ctx);
        var dozYok = await _asi.OlusturAsync(_o.Kopek1.Id, Asi(sonraki: null), ctx);

        Assert.Equal(HataTuru.Gecersiz, gelecek.HataTuru);
        Assert.Equal(HataTuru.Gecersiz, oncekiDoz.HataTuru);
        Assert.Equal(HataTuru.Gecersiz, ayniGun.HataTuru);
        Assert.Equal(HataTuru.Gecersiz, bos.HataTuru);
        Assert.True(dozYok.Basarili, dozYok.Mesaj);               // sonraki doz isteğe bağlı
    }

    [Fact]
    public async Task Asi_GuncelleVeSil_SadeceYetkiliVeGorenKisi()
    {
        HekimHastasiYap();
        await _asi.OlusturAsync(_o.Kopek1.Id, Asi(), _o.AdminCtx);
        var kayit = await _o.Db.AsiKayitlari.SingleAsync();
        var hekimCtx = _o.HekimCtx(_o.Hekim);

        Assert.Equal(HataTuru.Yasak, (await _asi.GuncelleAsync(kayit.Id, Asi("HACK"), _o.Uye1Ctx)).HataTuru);
        Assert.Equal(HataTuru.Yasak, (await _asi.SilAsync(kayit.Id, _o.Uye1Ctx)).HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, (await _asi.SilAsync(kayit.Id, new KullaniciBaglami(_o.Uye2.Id, false, null))).HataTuru);

        Assert.True((await _asi.GuncelleAsync(kayit.Id, Asi("Kuduz"), hekimCtx)).Basarili);
        Assert.Equal("Kuduz", (await _o.Db.AsiKayitlari.AsNoTracking().SingleAsync()).AsiAdi);

        var sil = await _asi.SilAsync(kayit.Id, hekimCtx);
        Assert.True(sil.Basarili);
        Assert.Equal(_o.Kopek1.Id, sil.Veri);
        Assert.Empty(await _o.Db.AsiKayitlari.ToListAsync());      // gerçekten silindi (hard delete)
    }

    [Fact]
    public async Task AsiUyarilari_YaklasanVeGeciken_SadeceUyeninKendiHayvanlari()
    {
        // Pamuk (Uye1): Kuduz 5 gün sonra (sarı), Karma gecikmiş (kırmızı), Parazit gecikmiş AMA sonra tekrar yapılmış (uyarı yok),
        // Lösemi 30 gün sonra (uyarı yok, 7 günden uzak).
        _o.Db.AsiKayitlari.AddRange(
            new AsiKaydi { EvcilHayvanId = _o.Kopek1.Id, AsiAdi = "Kuduz", YapildigiTarih = new(2029, 1, 9), SonrakiDozTarihi = new(2030, 1, 9) },
            new AsiKaydi { EvcilHayvanId = _o.Kopek1.Id, AsiAdi = "Karma", YapildigiTarih = new(2028, 12, 1), SonrakiDozTarihi = new(2029, 12, 1) },
            new AsiKaydi { EvcilHayvanId = _o.Kopek1.Id, AsiAdi = "Parazit", YapildigiTarih = new(2029, 6, 1), SonrakiDozTarihi = new(2029, 9, 1) },
            new AsiKaydi { EvcilHayvanId = _o.Kopek1.Id, AsiAdi = "parazit", YapildigiTarih = new(2029, 9, 5), SonrakiDozTarihi = null },
            new AsiKaydi { EvcilHayvanId = _o.Kopek1.Id, AsiAdi = "Lösemi", YapildigiTarih = new(2029, 2, 1), SonrakiDozTarihi = new(2030, 2, 3) },
            // Uye2'nin köpeği için gecikmiş aşı: Uye1'in uyarılarında görünmemeli.
            new AsiKaydi { EvcilHayvanId = _o.Kopek2.Id, AsiAdi = "Kuduz", YapildigiTarih = new(2028, 1, 1), SonrakiDozTarihi = new(2029, 1, 1) });
        _o.Db.SaveChanges();

        var uyarilar = await _asi.UyarilariGetirAsync(_o.Uye1Ctx);

        Assert.Equal(2, uyarilar.Count);
        Assert.Contains(uyarilar, u => u.AsiAdi == "Karma" && u.Gecikmis);
        Assert.Contains(uyarilar, u => u.AsiAdi == "Kuduz" && !u.Gecikmis && u.Tarih == new DateOnly(2030, 1, 9));
        Assert.All(uyarilar, u => Assert.Equal("Pamuk", u.HayvanAd));

        // Hekim ve admin için uyarı listesi boş (rozet sadece üyeye gösterilir).
        Assert.Empty(await _asi.UyarilariGetirAsync(_o.AdminCtx));
        Assert.Empty(await _asi.UyarilariGetirAsync(_o.HekimCtx(_o.Hekim)));
    }

    [Fact]
    public async Task AsiTakvimi_BugunkuDozGecikmisSayilmaz_YaklasanSayilir()
    {
        // Sonraki doz tarihi tam bugün: "geciken" değil, "yaklaşan" (>= bugün).
        _o.Db.AsiKayitlari.Add(new AsiKaydi
        {
            EvcilHayvanId = _o.Kopek1.Id, AsiAdi = "Kuduz", YapildigiTarih = new(2029, 1, 4), SonrakiDozTarihi = Bugun
        });
        _o.Db.SaveChanges();

        var takvim = (await _asi.TakvimGetirAsync(_o.Kopek1.Id, _o.Uye1Ctx)).Veri!;

        Assert.Empty(takvim.Geciken);
        Assert.True(Assert.Single(takvim.Yaklasan).YediGunIcinde);
    }

    // ---------- Hayvan kartlarındaki aşı uyarısı ----------

    [Fact]
    public void AsiUyarisi_HayvanBasina_GecikenYaklasandanOnemli()
    {
        var uyarilar = new[]
        {
            new AsiUyarisi(1, "Karabaş", "Karma aşı", new DateOnly(2030, 1, 5), Gecikmis: false),
            new AsiUyarisi(1, "Karabaş", "Kuduz aşısı", new DateOnly(2029, 11, 1), Gecikmis: true),
            new AsiUyarisi(2, "Pamuk", "Parazit", new DateOnly(2030, 1, 8), Gecikmis: false),
            new AsiUyarisi(2, "Pamuk", "Karma aşı", new DateOnly(2030, 1, 6), Gecikmis: false)
        };

        var ozet = AsiUyariOzeti.HayvanBasina(uyarilar);

        Assert.Equal(2, ozet.Count);
        Assert.Equal("Kuduz aşısı", ozet[1].EnOnemli.AsiAdi);
        Assert.Equal(2, ozet[1].Sayi);
        Assert.Equal("Karma aşı", ozet[2].EnOnemli.AsiAdi);   // ikisi de yaklaşıyor: tarihi en yakın olan
        Assert.False(ozet.ContainsKey(3));
    }
}
