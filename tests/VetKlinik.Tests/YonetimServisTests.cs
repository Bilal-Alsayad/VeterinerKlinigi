using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// M4: yönetim servisleri (müsaitlik, izin, klinik saatleri, tanımlar, hekim oluşturma). SQLite in-memory.
public class YonetimServisTests : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    private VeterinerTakvimService Takvim => new(_o.Db);

    // İkinci hekim: aynı klinik, kendi müsaitlik blokları var (Pazartesi 09-12 ve 13-17).
    private Veteriner IkinciHekim()
    {
        var hekim = _o.YeniHekim("hekim2@test.com", "Mehmet", "Demir");
        _o.Db.Veterinerler.Add(hekim);
        _o.Db.SaveChanges();
        return hekim;
    }

    [Fact]
    public async Task Musaitlik_KlinikSaatlerininDisinda_Gecersiz()
    {
        // Klinik 09:00-18:00 açık; 08:00-10:00 sığmaz.
        var sonuc = await Takvim.MusaitlikEkleAsync(_o.Hekim.Id, DayOfWeek.Tuesday, new TimeOnly(8, 0), new TimeOnly(10, 0), _o.AdminCtx);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Contains("çalışma saatleri", sonuc.Mesaj);
    }

    [Fact]
    public async Task Musaitlik_KapaliGunde_Gecersiz()
    {
        var sonuc = await Takvim.MusaitlikEkleAsync(_o.Hekim.Id, DayOfWeek.Sunday, new TimeOnly(10, 0), new TimeOnly(12, 0), _o.AdminCtx);

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
        Assert.Contains("kapalı", sonuc.Mesaj);
    }

    [Fact]
    public async Task Musaitlik_AyniGundekiBlokluCakisirsa_Cakisma_BitisikOlursaKabul()
    {
        // Hekimin Pazartesi blokları: 09-12 ve 13-17.
        var cakisan = await Takvim.MusaitlikEkleAsync(_o.Hekim.Id, DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(14, 0), _o.AdminCtx);
        Assert.Equal(HataTuru.Cakisma, cakisan.HataTuru);

        // 12:00-13:00 iki bloğun arasına tam oturur, çakışmaz.
        var bitisik = await Takvim.MusaitlikEkleAsync(_o.Hekim.Id, DayOfWeek.Monday, new TimeOnly(12, 0), new TimeOnly(13, 0), _o.AdminCtx);
        Assert.True(bitisik.Basarili, bitisik.Mesaj);
    }

    [Fact]
    public async Task Musaitlik_BitisBaslangictanOnce_Gecersiz()
    {
        var sonuc = await Takvim.MusaitlikEkleAsync(_o.Hekim.Id, DayOfWeek.Tuesday, new TimeOnly(15, 0), new TimeOnly(14, 0), _o.AdminCtx);

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
    }

    private VeterinerMusaitlik SabahBlogu() => _o.Hekim.Musaitlikler.Single(m => m.Baslangic == new TimeOnly(9, 0));

    [Fact]
    public async Task Musaitlik_Guncelle_KendisiyleCakismaSayilmaz()
    {
        var blok = SabahBlogu();

        var sonuc = await Takvim.MusaitlikGuncelleAsync(_o.Hekim.Id, blok.Id, DayOfWeek.Monday, new TimeOnly(9, 0), new TimeOnly(11, 30), _o.HekimCtx(_o.Hekim));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var kayit = await _o.Db.VeterinerMusaitlikleri.AsNoTracking().SingleAsync(m => m.Id == blok.Id);
        Assert.Equal(new TimeOnly(11, 30), kayit.Bitis);
    }

    [Fact]
    public async Task Musaitlik_Guncelle_EklemeKurallariAynenUygulanir()
    {
        var blok = SabahBlogu();

        // Öğleden sonraki 13-17 bloğuyla çakışır.
        var cakisan = await Takvim.MusaitlikGuncelleAsync(_o.Hekim.Id, blok.Id, DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(14, 0), _o.AdminCtx);
        Assert.Equal(HataTuru.Cakisma, cakisan.HataTuru);

        var disinda = await Takvim.MusaitlikGuncelleAsync(_o.Hekim.Id, blok.Id, DayOfWeek.Monday, new TimeOnly(8, 0), new TimeOnly(10, 0), _o.AdminCtx);
        Assert.Equal(HataTuru.Gecersiz, disinda.HataTuru);

        var ters = await Takvim.MusaitlikGuncelleAsync(_o.Hekim.Id, blok.Id, DayOfWeek.Monday, new TimeOnly(11, 0), new TimeOnly(10, 0), _o.AdminCtx);
        Assert.Equal(HataTuru.Gecersiz, ters.HataTuru);

        var kayit = await _o.Db.VeterinerMusaitlikleri.AsNoTracking().SingleAsync(m => m.Id == blok.Id);
        Assert.Equal(new TimeOnly(12, 0), kayit.Bitis);
    }

    [Fact]
    public async Task Musaitlik_Guncelle_BaskaHekiminBlogu_Bulunamadi()
    {
        var hekim2 = IkinciHekim();
        var digerBlok = hekim2.Musaitlikler.First();

        var kendiAdiyla = await Takvim.MusaitlikGuncelleAsync(_o.Hekim.Id, digerBlok.Id, DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(10, 0), _o.HekimCtx(_o.Hekim));
        var onunAdiyla = await Takvim.MusaitlikGuncelleAsync(hekim2.Id, digerBlok.Id, DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(10, 0), _o.HekimCtx(_o.Hekim));

        Assert.Equal(HataTuru.Bulunamadi, kendiAdiyla.HataTuru);
        Assert.Equal(HataTuru.Bulunamadi, onunAdiyla.HataTuru);
        Assert.Equal(DayOfWeek.Monday, (await _o.Db.VeterinerMusaitlikleri.AsNoTracking().SingleAsync(m => m.Id == digerBlok.Id)).Gun);
    }

    [Fact]
    public async Task Izin_Guncelle_TarihDegisir_AyniTarihKorunabilir_BaskaIzinleCakisamaz()
    {
        await Takvim.IzinEkleAsync(_o.Hekim.Id, new DateOnly(2030, 2, 1), "a", _o.AdminCtx);
        await Takvim.IzinEkleAsync(_o.Hekim.Id, new DateOnly(2030, 2, 2), "b", _o.AdminCtx);
        var ilk = await _o.Db.VeterinerIzinleri.AsNoTracking().SingleAsync(i => i.Aciklama == "a");

        var sadeceAciklama = await Takvim.IzinGuncelleAsync(_o.Hekim.Id, ilk.Id, ilk.Tarih, "yeni", _o.HekimCtx(_o.Hekim));
        Assert.True(sadeceAciklama.Basarili, sadeceAciklama.Mesaj);

        var cakisan = await Takvim.IzinGuncelleAsync(_o.Hekim.Id, ilk.Id, new DateOnly(2030, 2, 2), null, _o.AdminCtx);
        Assert.Equal(HataTuru.Cakisma, cakisan.HataTuru);

        var tasindi = await Takvim.IzinGuncelleAsync(_o.Hekim.Id, ilk.Id, new DateOnly(2030, 2, 3), null, _o.AdminCtx);
        Assert.True(tasindi.Basarili, tasindi.Mesaj);
        var kayit = await _o.Db.VeterinerIzinleri.AsNoTracking().SingleAsync(i => i.Id == ilk.Id);
        Assert.Equal(new DateOnly(2030, 2, 3), kayit.Tarih);
        Assert.Null(kayit.Aciklama);
    }

    [Fact]
    public async Task Izin_Guncelle_BaskaHekiminIzni_Bulunamadi()
    {
        var hekim2 = IkinciHekim();
        await Takvim.IzinEkleAsync(hekim2.Id, new DateOnly(2030, 3, 1), "x", _o.AdminCtx);
        var izin = await _o.Db.VeterinerIzinleri.AsNoTracking().SingleAsync();

        var sonuc = await Takvim.IzinGuncelleAsync(_o.Hekim.Id, izin.Id, new DateOnly(2030, 3, 2), null, _o.HekimCtx(_o.Hekim));

        Assert.Equal(HataTuru.Bulunamadi, sonuc.HataTuru);
        Assert.Equal(new DateOnly(2030, 3, 1), (await _o.Db.VeterinerIzinleri.AsNoTracking().SingleAsync()).Tarih);
    }

    [Fact]
    public async Task Hekim_BaskaHekiminTakvimineDokunamaz_Bulunamadi()
    {
        var hekim2 = IkinciHekim();
        var hekim2Blogu = hekim2.Musaitlikler.First();

        // Hekim 1, hekim 2'ye blok eklemeye çalışıyor.
        var ekle = await Takvim.MusaitlikEkleAsync(hekim2.Id, DayOfWeek.Tuesday, new TimeOnly(9, 0), new TimeOnly(10, 0), _o.HekimCtx(_o.Hekim));
        Assert.Equal(HataTuru.Bulunamadi, ekle.HataTuru);

        // Kendi kimliğiyle, başka hekimin blok numarasını silmeye çalışıyor.
        var sil = await Takvim.MusaitlikSilAsync(_o.Hekim.Id, hekim2Blogu.Id, _o.HekimCtx(_o.Hekim));
        Assert.Equal(HataTuru.Bulunamadi, sil.HataTuru);
        Assert.True(await _o.Db.VeterinerMusaitlikleri.AnyAsync(m => m.Id == hekim2Blogu.Id));

        // Üye hiçbir hekimin takvimine erişemez; admin erişir.
        var uye = await Takvim.MusaitlikListeleAsync(_o.Hekim.Id, _o.Uye1Ctx);
        Assert.Equal(HataTuru.Bulunamadi, uye.HataTuru);
        var admin = await Takvim.MusaitlikListeleAsync(hekim2.Id, _o.AdminCtx);
        Assert.True(admin.Basarili);
    }

    [Fact]
    public async Task Izin_AyniTarihIkiKez_Cakisma_KendiIzniniSilebilir()
    {
        var tarih = new DateOnly(2030, 3, 4);
        var ctx = _o.HekimCtx(_o.Hekim);

        Assert.True((await Takvim.IzinEkleAsync(_o.Hekim.Id, tarih, "  Kongre ", ctx)).Basarili);
        var tekrar = await Takvim.IzinEkleAsync(_o.Hekim.Id, tarih, null, ctx);
        Assert.Equal(HataTuru.Cakisma, tekrar.HataTuru);

        var izin = await _o.Db.VeterinerIzinleri.SingleAsync();
        Assert.Equal("Kongre", izin.Aciklama);
        Assert.True((await Takvim.IzinSilAsync(_o.Hekim.Id, izin.Id, ctx)).Basarili);
    }

    [Fact]
    public async Task KlinikSaatleri_KapanisAcilistanOnce_Gecersiz()
    {
        var klinikler = new KlinikService(_o.Db);
        var gunler = new List<CalismaSaatiGirdisi> { new(DayOfWeek.Monday, false, new TimeOnly(10, 0), new TimeOnly(9, 0)) };

        var sonuc = await klinikler.CalismaSaatleriKaydetAsync(_o.Klinik.Id, gunler);

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
    }

    [Fact]
    public async Task KlinikSaatleri_VarOlanSatirGuncellenir_KapaliGunSatiriSilinir()
    {
        var klinikler = new KlinikService(_o.Db);
        var gunler = new List<CalismaSaatiGirdisi>
        {
            new(DayOfWeek.Monday, false, new TimeOnly(10, 0), new TimeOnly(16, 0)),   // var olan satır güncellenir
            new(DayOfWeek.Friday, true, default, default),                             // kapalı: satır silinir
            new(DayOfWeek.Saturday, false, new TimeOnly(9, 0), new TimeOnly(13, 0))   // yeni satır
        };

        var sonuc = await klinikler.CalismaSaatleriKaydetAsync(_o.Klinik.Id, gunler);

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var satirlar = await _o.Db.KlinikCalismaSaatleri.Where(s => s.KlinikId == _o.Klinik.Id).ToListAsync();
        Assert.Equal(new TimeOnly(16, 0), satirlar.Single(s => s.Gun == DayOfWeek.Monday).Kapanis);
        Assert.DoesNotContain(satirlar, s => s.Gun == DayOfWeek.Friday);
        Assert.Contains(satirlar, s => s.Gun == DayOfWeek.Saturday);
        Assert.Equal(5, satirlar.Count); // Pzt, Sal, Çar, Per (4) + Cmt (1)
    }

    [Fact]
    public async Task Tatil_BaskaKlinigeAitIdIleSilinemez_Bulunamadi()
    {
        var klinikler = new KlinikService(_o.Db);
        var digerKlinik = new Klinik { Ad = "Can Dostlar", Adres = "Adapazarı", Telefon = "0264 111 11 11" };
        _o.Db.Klinikler.Add(digerKlinik);
        await _o.Db.SaveChangesAsync();
        await klinikler.TatilEkleAsync(_o.Klinik.Id, new DateOnly(2030, 12, 31), "Yılbaşı");
        var tatil = await _o.Db.KlinikTatilleri.SingleAsync();

        var sonuc = await klinikler.TatilSilAsync(digerKlinik.Id, tatil.Id);

        Assert.Equal(HataTuru.Bulunamadi, sonuc.HataTuru);
        Assert.True(await _o.Db.KlinikTatilleri.AnyAsync());
    }

    [Fact]
    public async Task Uzmanlik_KullanimdaysaSilinemez_AdiAyniysaEklenemez()
    {
        var servis = new UzmanlikService(_o.Db);
        var egzotik = (await servis.OlusturAsync("Egzotik hayvan")).Veri;
        var kullanilmayan = (await servis.OlusturAsync("Dermatoloji")).Veri;

        // Aynı ad (büyük/küçük harf farkı olsa da) ikinci kez eklenemez.
        var kopya = await servis.OlusturAsync("egzotik hayvan");
        Assert.Equal(HataTuru.Cakisma, kopya.HataTuru);

        _o.Db.Turler.Add(new Tur { Ad = "Kuş", GerekliUzmanlikId = egzotik });
        await _o.Db.SaveChangesAsync();

        var kullanimda = await servis.SilAsync(egzotik);
        Assert.Equal(HataTuru.Cakisma, kullanimda.HataTuru);
        Assert.Contains("kullanımda", kullanimda.Mesaj);

        Assert.True((await servis.SilAsync(kullanilmayan)).Basarili);
    }

    [Fact]
    public async Task Tur_HayvaniVarsaSilinemez()
    {
        var servis = new TurService(_o.Db);

        var sonuc = await servis.SilAsync(_o.Kopek.Id); // iki köpek kayıtlı

        Assert.Equal(HataTuru.Cakisma, sonuc.HataTuru);
    }

    [Fact]
    public async Task Hekim_BaskaKlinigininHizmetiniSecemez_Gecersiz()
    {
        var digerKlinik = new Klinik { Ad = "Can Dostlar", Adres = "Adapazarı", Telefon = "0264 111 11 11" };
        var digerHizmet = new Hizmet { Klinik = digerKlinik, Ad = "Aşı", SureDakika = 15, Ucret = 200m };
        _o.Db.AddRange(digerKlinik, digerHizmet);
        await _o.Db.SaveChangesAsync();

        var servis = new VeterinerService(_o.Db, userManager: null!);
        var girdi = new VeterinerGuncelleGirdisi("Ayşe", "Kaya", null, true, [], [digerHizmet.Id]);

        var sonuc = await servis.GuncelleAsync(_o.Hekim.Id, girdi);

        Assert.Equal(HataTuru.Gecersiz, sonuc.HataTuru);
    }

    [Fact]
    public async Task HekimOlustur_EpostaVarsaHicbirSeyKaydedilmez()
    {
        using var saglayici = IdentityKur();
        var servis = new VeterinerService(_o.Db, saglayici.GetRequiredService<UserManager<ApplicationUser>>());

        // İlk hekim UserManager ile oluşur (test verisindeki kullanıcıların normalize e-postası yok, o yüzden onları kullanmıyoruz).
        var ilk = await servis.OlusturAsync(
            new VeterinerOlusturGirdisi("Ilk", "Hekim", "ayni@test.com", "vet123", _o.Klinik.Id, null, []));
        Assert.True(ilk.Basarili, ilk.Mesaj);
        var kullaniciSayisi = await _o.Db.Users.CountAsync();
        var hekimSayisi = await _o.Db.Veterinerler.CountAsync();

        var tekrar = await servis.OlusturAsync(
            new VeterinerOlusturGirdisi("Yeni", "Hekim", "ayni@test.com", "vet123", _o.Klinik.Id, null, []));

        Assert.False(tekrar.Basarili);
        Assert.Equal(kullaniciSayisi, await _o.Db.Users.CountAsync());
        Assert.Equal(hekimSayisi, await _o.Db.Veterinerler.CountAsync());
    }

    [Fact]
    public async Task HekimOlustur_KullaniciRolVeHekimKaydiBirlikteOlusur()
    {
        using var saglayici = IdentityKur();
        var userManager = saglayici.GetRequiredService<UserManager<ApplicationUser>>();
        var servis = new VeterinerService(_o.Db, userManager);

        var sonuc = await servis.OlusturAsync(
            new VeterinerOlusturGirdisi("Yeni", "Hekim", "yeni@test.com", "vet123", _o.Klinik.Id, "Vet. Hek.", []));

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var kullanici = await userManager.FindByEmailAsync("yeni@test.com");
        Assert.NotNull(kullanici);
        Assert.True(await userManager.IsInRoleAsync(kullanici, Roller.Veteriner));
        Assert.True(await _o.Db.Veterinerler.AnyAsync(v => v.UserId == kullanici.Id && v.KlinikId == _o.Klinik.Id));
    }

    // Gerçek UserManager'ı test veritabanı üzerinde kurar (uygulamadaki ayarlarla aynı şifre kuralı).
    private ServiceProvider IdentityKur()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(_o.Db);
        services.AddIdentityCore<ApplicationUser>(o =>
            {
                o.Password.RequiredLength = 3;
                o.Password.RequireDigit = false;
                o.Password.RequireUppercase = false;
                o.Password.RequireLowercase = false;
                o.Password.RequireNonAlphanumeric = false;
                o.User.RequireUniqueEmail = true;
                o.Stores.MaxLengthForKeys = 128;
            })
            .AddRoles<IdentityRole>()
            .AddEntityFrameworkStores<VetKlinik.Web.Data.AppDbContext>();

        var saglayici = services.BuildServiceProvider();
        if (!_o.Db.Roles.Any(r => r.Name == Roller.Veteriner))
        {
            _o.Db.Roles.Add(new IdentityRole(Roller.Veteriner) { NormalizedName = Roller.Veteriner.ToUpperInvariant() });
            _o.Db.SaveChanges();
        }

        return saglayici;
    }
}
