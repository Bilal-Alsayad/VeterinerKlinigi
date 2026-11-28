using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// Elle ayarlanan sahte saat. Testler bugünün tarihine bağlı olmasın diye kullanılır.
public class SahteSaat : ISaat
{
    public SahteSaat(DateTime simdi) => Simdi = simdi;

    public DateTime Simdi { get; set; }

    public DateTime UtcSimdi => Simdi;
}

// Her test kendi SQLite in-memory veritabanını kurar. Bağlantı açık kaldığı sürece veritabanı yaşar.
// Not: EnsureCreated sadece testlerde kullanılır, uygulamada migration var.
public class TestOrtami : IDisposable
{
    // Sabit tarihler: 2030-01-07 Pazartesi. "Şimdi" 2030-01-04 Cuma 12:00.
    public static readonly DateTime SimdiVarsayilan = new(2030, 1, 4, 12, 0, 0);
    public static readonly DateOnly Pazartesi = new(2030, 1, 7);

    private readonly SqliteConnection _baglanti;

    public AppDbContext Db { get; }
    public SahteSaat Saat { get; } = new(SimdiVarsayilan);
    public RandevuService Servis { get; }

    // Varsayılan veri: tek klinik, Pzt-Cum 09-18 açık, bir hizmet (30 dk, 500 TL),
    // bir hekim (Pzt 09-12 ve 13-17 müsait), iki üye ve her birinin bir köpeği.
    public Klinik Klinik { get; private set; } = null!;
    public Hizmet Hizmet { get; private set; } = null!;
    public Veteriner Hekim { get; private set; } = null!;
    public ApplicationUser Uye1 { get; private set; } = null!;
    public ApplicationUser Uye2 { get; private set; } = null!;
    public EvcilHayvan Kopek1 { get; private set; } = null!;
    public EvcilHayvan Kopek2 { get; private set; } = null!;
    public Tur Kopek { get; private set; } = null!;

    public KullaniciBaglami Uye1Ctx => new(Uye1.Id, false, null);
    public KullaniciBaglami AdminCtx => new("admin-id", true, null);
    public KullaniciBaglami HekimCtx(Veteriner hekim) => new(hekim.UserId, false, hekim.Id);

    public TestOrtami()
    {
        _baglanti = new SqliteConnection("DataSource=:memory:");
        _baglanti.Open();

        var secenekler = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_baglanti).Options;
        Db = new AppDbContext(secenekler);
        Db.Database.EnsureCreated();

        Servis = new RandevuService(Db, Saat);
        VarsayilanVeriyiKur();
    }

    private void VarsayilanVeriyiKur()
    {
        Klinik = new Klinik { Ad = "Pati Veteriner", Adres = "Sakarya", Telefon = "0264 000 00 00" };
        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            Klinik.CalismaSaatleri.Add(new KlinikCalismaSaati { Gun = gun, Acilis = new TimeOnly(9, 0), Kapanis = new TimeOnly(18, 0) });
        }

        Hizmet = new Hizmet { Klinik = Klinik, Ad = "Genel muayene", SureDakika = 30, Ucret = 500m };
        Kopek = new Tur { Ad = "Köpek" };

        Uye1 = YeniKullanici("uye1@test.com", "Elif", "Yılmaz");
        Uye2 = YeniKullanici("uye2@test.com", "Murat", "Çelik");
        Kopek1 = new EvcilHayvan { Sahip = Uye1, Ad = "Pamuk", Tur = Kopek, Irk = "Golden", DogumTarihi = new DateOnly(2022, 1, 1), Kilo = 20m };
        Kopek2 = new EvcilHayvan { Sahip = Uye2, Ad = "Karabaş", Tur = Kopek, Irk = "Kangal", DogumTarihi = new DateOnly(2021, 1, 1), Kilo = 40m };

        Hekim = YeniHekim("hekim1@test.com", "Ayşe", "Kaya");
        Db.AddRange(Klinik, Hizmet, Kopek, Uye1, Uye2, Kopek1, Kopek2, Hekim);
        Db.SaveChanges();
    }

    public ApplicationUser YeniKullanici(string eposta, string ad, string soyad) =>
        new() { UserName = eposta, Email = eposta, Ad = ad, Soyad = soyad };

    // Hekim: varsayılan klinikte, varsayılan hizmeti veriyor, Pazartesi 09-12 ve 13-17 müsait.
    public Veteriner YeniHekim(string eposta, string ad, string soyad)
    {
        var hekim = new Veteriner { User = YeniKullanici(eposta, ad, soyad), Klinik = Klinik, Unvan = "Vet. Hek." };
        hekim.Hizmetler.Add(Hizmet);
        hekim.Musaitlikler.Add(new VeterinerMusaitlik { Gun = DayOfWeek.Monday, Baslangic = new TimeOnly(9, 0), Bitis = new TimeOnly(12, 0) });
        hekim.Musaitlikler.Add(new VeterinerMusaitlik { Gun = DayOfWeek.Monday, Baslangic = new TimeOnly(13, 0), Bitis = new TimeOnly(17, 0) });
        return hekim;
    }

    // Pazartesi günü verilen saatte randevu talebi (varsayılan: Pamuk, varsayılan hizmet ve hekim).
    public RandevuTalebi Talep(int saat, int dakika, EvcilHayvan? hayvan = null, Hizmet? hizmet = null, Veteriner? hekim = null) =>
        new((hayvan ?? Kopek1).Id, (hizmet ?? Hizmet).Id, (hekim ?? Hekim).Id, Pazartesi.ToDateTime(new TimeOnly(saat, dakika)));

    // Kontrolleri atlayıp doğrudan veritabanına randevu yazar (önceden var olan randevu için).
    public Randevu RandevuEkle(int saat, int dakika, RandevuDurumu durum, int sureDakika = 30,
        EvcilHayvan? hayvan = null, Veteriner? hekim = null)
    {
        var baslangic = Pazartesi.ToDateTime(new TimeOnly(saat, dakika));
        var randevu = new Randevu
        {
            EvcilHayvanId = (hayvan ?? Kopek1).Id,
            HizmetId = Hizmet.Id,
            VeterinerId = (hekim ?? Hekim).Id,
            Baslangic = baslangic,
            Bitis = baslangic.AddMinutes(sureDakika),
            SureDakika = sureDakika,
            Ucret = Hizmet.Ucret,
            Durum = durum,
            OlusturmaTarihi = SimdiVarsayilan
        };
        Db.Randevular.Add(randevu);
        Db.SaveChanges();
        return randevu;
    }

    public void Dispose()
    {
        Db.Dispose();
        _baglanti.Dispose();
    }
}
