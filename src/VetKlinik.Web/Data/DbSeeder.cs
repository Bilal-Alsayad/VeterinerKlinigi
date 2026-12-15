using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data;

// Uygulama açılırken Migrate() sonrası çalışır. Tekrar çalıştırılınca aynı kayıtları ikinci kez eklemez.
public static class DbSeeder
{
    // Ödevde istenen yönetici şifresi. Sadece ilk şifredir; sonradan Data/Sql/admin-sifresi.sql ile değiştirilir.
    private const string YoneticiIlkSifresi = "sau";
    private const string VeterinerSifresi = "vet123";
    private const string UyeSifresi = "uye123";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, IHostEnvironment ortam)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();

        await RolleriOlusturAsync(roleManager);

        var adminEposta = config["Seed:AdminEmail"];
        if (string.IsNullOrWhiteSpace(adminEposta))
        {
            throw new InvalidOperationException("appsettings.json içinde Seed:AdminEmail tanımlanmalı.");
        }

        // Kaynak kodda yazan şifreler (yönetici ilk şifresi ve demo hesaplar) sadece Development'ta veya Seed:Demo=true ise kullanılır.
        var demoOrtami = ortam.IsDevelopment() || config.GetValue<bool>("Seed:Demo");

        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(DbSeeder));
        await YoneticiyiHazirlaAsync(db, userManager, adminEposta, demoOrtami, logger);

        if (!demoOrtami)
        {
            return;
        }

        // Demo veri sadece veritabanı boşken yüklenir ve tek işlem içinde kaydedilir.
        if (await db.Klinikler.AnyAsync())
        {
            return;
        }

        await using var islem = await db.Database.BeginTransactionAsync();
        await DemoVeriyiYukleAsync(db, userManager);
        await islem.CommitAsync();
    }

    private static async Task RolleriOlusturAsync(RoleManager<IdentityRole> roleManager)
    {
        foreach (var rol in Roller.Hepsi)
        {
            if (await roleManager.RoleExistsAsync(rol))
            {
                continue;
            }

            HataKontrolu(await roleManager.CreateAsync(new IdentityRole(rol)), $"'{rol}' rolü oluşturulamadı");
        }
    }

    // Yönetici hesabı şifresiz oluşturulur, demo ortamında ilk şifresi verilir.
    // Veritabanında şifre varsa dokunulmaz; değiştirmek için: Data/Sql/admin-sifresi.sql
    private static async Task YoneticiyiHazirlaAsync(
        AppDbContext db, UserManager<ApplicationUser> userManager, string eposta, bool ilkSifreyiVer, ILogger logger)
    {
        var admin = await userManager.FindByEmailAsync(eposta);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = eposta,
                Email = eposta,
                EmailConfirmed = true,
                Ad = "Sistem",
                Soyad = "Yöneticisi"
            };

            await using var islem = await db.Database.BeginTransactionAsync();
            HataKontrolu(await userManager.CreateAsync(admin), $"'{eposta}' kullanıcısı oluşturulamadı");
            HataKontrolu(await userManager.AddToRoleAsync(admin, Roller.Admin), $"'{eposta}' kullanıcısına '{Roller.Admin}' rolü verilemedi");
            await islem.CommitAsync();
        }
        else if (!await userManager.IsInRoleAsync(admin, Roller.Admin))
        {
            // Bu adresle başkası kayıt olmuş olabilir; var olan hesaba yönetici yetkisi verilmez.
            throw new InvalidOperationException(
                $"Seed:AdminEmail ('{eposta}') yönetici olmayan bir hesaba ait. Başka bir adres yazın veya o hesabı veritabanından düzeltin.");
        }

        if (admin.PasswordHash is null && ilkSifreyiVer)
        {
            // "sau" 6 karakter kuralına uymadığı için CreateAsync(kullanıcı, şifre) yerine özeti doğrudan yazılır.
            admin.PasswordHash = userManager.PasswordHasher.HashPassword(admin, YoneticiIlkSifresi);
            HataKontrolu(await userManager.UpdateAsync(admin), $"'{eposta}' kullanıcısına ilk şifre verilemedi");
        }

        if (admin.PasswordHash is null)
        {
            logger.LogWarning("Yönetici hesabının ({Eposta}) şifresi yok, giriş yapılamaz. " +
                              "Şifreyi veritabanında Data/Sql/admin-sifresi.sql ile belirleyin.", eposta);
        }
    }

    private static async Task<ApplicationUser> KullaniciOlusturAsync(
        UserManager<ApplicationUser> userManager, string eposta, string ad, string soyad, string sifre, string rol)
    {
        var kullanici = await userManager.FindByEmailAsync(eposta);
        if (kullanici == null)
        {
            kullanici = new ApplicationUser
            {
                UserName = eposta,
                Email = eposta,
                EmailConfirmed = true,
                Ad = ad,
                Soyad = soyad
            };
            HataKontrolu(await userManager.CreateAsync(kullanici, sifre), $"'{eposta}' kullanıcısı oluşturulamadı");
        }

        if (!await userManager.IsInRoleAsync(kullanici, rol))
        {
            HataKontrolu(await userManager.AddToRoleAsync(kullanici, rol), $"'{eposta}' kullanıcısına '{rol}' rolü verilemedi");
        }

        return kullanici;
    }

    // Identity hatası sessizce geçilmez; neden olduğu yazılarak uygulama durdurulur.
    private static void HataKontrolu(IdentityResult sonuc, string mesaj)
    {
        if (!sonuc.Succeeded)
        {
            var nedenler = string.Join("; ", sonuc.Errors.Select(e => $"{e.Code}: {e.Description}"));
            throw new InvalidOperationException($"{mesaj}. {nedenler}");
        }
    }

    private static async Task DemoVeriyiYukleAsync(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        var bugun = DateOnly.FromDateTime(DateTime.Today);

        // --- Klinikler, çalışma saatleri, tatil ---
        var pati = new Klinik
        {
            Ad = "Pati Veteriner Kliniği",
            Adres = "Kemalpaşa Mah. Atatürk Bulvarı No: 24, Serdivan / Sakarya",
            Telefon = "0264 555 01 01"
        };
        var canDostlar = new Klinik
        {
            Ad = "Can Dostlar Hayvan Hastanesi",
            Adres = "Cumhuriyet Mah. Ordu Caddesi No: 12, Adapazarı / Sakarya",
            Telefon = "0264 555 02 02"
        };

        foreach (var klinik in new[] { pati, canDostlar })
        {
            // Pazartesi-Cuma 09:00-18:00, Cumartesi 09:00-13:00, Pazar kapalı (satır yok).
            for (var gun = DayOfWeek.Monday; gun <= DayOfWeek.Friday; gun++)
            {
                klinik.CalismaSaatleri.Add(new KlinikCalismaSaati { Gun = gun, Acilis = new(9, 0), Kapanis = new(18, 0) });
            }

            klinik.CalismaSaatleri.Add(new KlinikCalismaSaati { Gun = DayOfWeek.Saturday, Acilis = new(9, 0), Kapanis = new(13, 0) });
        }

        pati.Tatiller.Add(new KlinikTatil { Tarih = new DateOnly(2026, 12, 31), Aciklama = "Yılbaşı öncesi kapalı" });
        db.Klinikler.AddRange(pati, canDostlar);

        // --- Uzmanlık ve türler ---
        var kucukHayvan = new Uzmanlik { Ad = "Küçük hayvan" };
        var egzotik = new Uzmanlik { Ad = "Egzotik hayvan" };
        var cerrahi = new Uzmanlik { Ad = "Cerrahi" };
        var dermatoloji = new Uzmanlik { Ad = "Dermatoloji" };
        db.Uzmanliklar.AddRange(kucukHayvan, egzotik, cerrahi, dermatoloji);

        var kedi = new Tur { Ad = "Kedi" };
        var kopek = new Tur { Ad = "Köpek" };
        var kus = new Tur { Ad = "Kuş", GerekliUzmanlik = egzotik };
        var kaplumbaga = new Tur { Ad = "Kaplumbağa", GerekliUzmanlik = egzotik };
        var tavsan = new Tur { Ad = "Tavşan", GerekliUzmanlik = egzotik };
        db.Turler.AddRange(kedi, kopek, kus, kaplumbaga, tavsan);

        // --- Hizmetler (her klinikte farklı fiyat) ---
        Hizmet[] HizmetleriOlustur(Klinik k, decimal[] fiyatlar) =>
        [
            new() { Klinik = k, Ad = "Muayene", Aciklama = "Genel sağlık muayenesi.", SureDakika = 30, Ucret = fiyatlar[0] },
            new() { Klinik = k, Ad = "Aşı", Aciklama = "Karma ve kuduz aşısı uygulaması.", SureDakika = 15, Ucret = fiyatlar[1] },
            new() { Klinik = k, Ad = "Kısırlaştırma", Aciklama = "Ameliyat ve kontrol dahil.", SureDakika = 120, Ucret = fiyatlar[2] },
            new() { Klinik = k, Ad = "Diş temizliği", Aciklama = "Plak ve diş taşı temizliği.", SureDakika = 60, Ucret = fiyatlar[3] },
            new() { Klinik = k, Ad = "Tıraş ve bakım", Aciklama = "Tüy kesimi, yıkama ve bakım.", SureDakika = 45, Ucret = fiyatlar[4] }
        ];

        var patiHizmetleri = HizmetleriOlustur(pati, [500m, 350m, 3500m, 1200m, 600m]);
        var canHizmetleri = HizmetleriOlustur(canDostlar, [450m, 300m, 3200m, 1100m, 550m]);
        db.Hizmetler.AddRange(patiHizmetleri);
        db.Hizmetler.AddRange(canHizmetleri);

        Hizmet Bul(Hizmet[] liste, string ad) => liste.Single(h => h.Ad == ad);

        // --- Veterinerler (her biri Identity kullanıcısı + Veteriner rolü) ---
        async Task<Veteriner> VeterinerOlusturAsync(string eposta, string ad, string soyad, Klinik klinik,
            Uzmanlik[] uzmanliklar, Hizmet[] hizmetler)
        {
            var kullanici = await KullaniciOlusturAsync(userManager, eposta, ad, soyad, VeterinerSifresi, Roller.Veteriner);
            var vet = new Veteriner { User = kullanici, Klinik = klinik, Unvan = "Vet. Hek." };
            foreach (var u in uzmanliklar) vet.Uzmanliklar.Add(u);
            foreach (var h in hizmetler) vet.Hizmetler.Add(h);
            db.Veterinerler.Add(vet);
            return vet;
        }

        var ayse = await VeterinerOlusturAsync("ayse.kaya@vetklinik.com", "Ayşe", "Kaya", pati,
            [kucukHayvan, egzotik],
            [Bul(patiHizmetleri, "Muayene"), Bul(patiHizmetleri, "Aşı"), Bul(patiHizmetleri, "Diş temizliği"), Bul(patiHizmetleri, "Tıraş ve bakım")]);
        var mehmet = await VeterinerOlusturAsync("mehmet.demir@vetklinik.com", "Mehmet", "Demir", pati,
            [kucukHayvan, cerrahi],
            [Bul(patiHizmetleri, "Muayene"), Bul(patiHizmetleri, "Aşı"), Bul(patiHizmetleri, "Kısırlaştırma")]);
        var zeynep = await VeterinerOlusturAsync("zeynep.arslan@vetklinik.com", "Zeynep", "Arslan", canDostlar,
            [kucukHayvan, dermatoloji],
            [Bul(canHizmetleri, "Muayene"), Bul(canHizmetleri, "Aşı"), Bul(canHizmetleri, "Diş temizliği"), Bul(canHizmetleri, "Tıraş ve bakım")]);
        var can = await VeterinerOlusturAsync("can.yildiz@vetklinik.com", "Can", "Yıldız", canDostlar,
            [egzotik, cerrahi],
            [Bul(canHizmetleri, "Muayene"), Bul(canHizmetleri, "Aşı"), Bul(canHizmetleri, "Kısırlaştırma")]);

        // --- Müsaitlik: hepsi klinik saatlerinin içinde ---
        void Musaitlik(Veteriner v, DayOfWeek gun, int bsSaat, int bsDk, int btSaat, int btDk) =>
            v.Musaitlikler.Add(new VeterinerMusaitlik { Gun = gun, Baslangic = new(bsSaat, bsDk), Bitis = new(btSaat, btDk) });

        for (var gun = DayOfWeek.Monday; gun <= DayOfWeek.Friday; gun++)
        {
            if (gun == DayOfWeek.Wednesday)
            {
                // Bölünmüş gün: 09:00-12:00 ve 13:00-17:00
                Musaitlik(ayse, gun, 9, 0, 12, 0);
                Musaitlik(ayse, gun, 13, 0, 17, 0);
            }
            else
            {
                Musaitlik(ayse, gun, 9, 0, 17, 0);
            }

            Musaitlik(zeynep, gun, 9, 0, 17, 0);
        }

        foreach (var gun in new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday })
        {
            Musaitlik(mehmet, gun, 10, 0, 18, 0);
        }

        Musaitlik(mehmet, DayOfWeek.Saturday, 9, 0, 13, 0);

        for (var gun = DayOfWeek.Tuesday; gun <= DayOfWeek.Friday; gun++)
        {
            Musaitlik(can, gun, 10, 0, 18, 0);
        }

        Musaitlik(can, DayOfWeek.Saturday, 9, 0, 13, 0);

        mehmet.Izinler.Add(new VeterinerIzin { Tarih = new DateOnly(2026, 12, 7), Aciklama = "Yıllık izin" });

        // --- Üyeler ve evcil hayvanlar (iki üyenin de "Pamuk" adlı hayvanı var) ---
        var elif = await KullaniciOlusturAsync(userManager, "elif.yilmaz@ornek.com", "Elif", "Yılmaz", UyeSifresi, Roller.Uye);
        var murat = await KullaniciOlusturAsync(userManager, "murat.celik@ornek.com", "Murat", "Çelik", UyeSifresi, Roller.Uye);

        EvcilHayvan Hayvan(ApplicationUser sahip, string ad, Tur tur, string irk, DateOnly dogum, decimal kilo) =>
            new() { Sahip = sahip, Ad = ad, Tur = tur, Irk = irk, DogumTarihi = dogum, Kilo = kilo };

        var elifPamuk = Hayvan(elif, "Pamuk", kedi, "British Shorthair", new DateOnly(2022, 3, 15), 4.2m);
        var karabas = Hayvan(elif, "Karabaş", kopek, "Golden Retriever", new DateOnly(2020, 6, 10), 28.5m);
        var mavi = Hayvan(elif, "Mavi", kus, "Muhabbet kuşu", new DateOnly(2024, 1, 20), 0.04m);
        var muratPamuk = Hayvan(murat, "Pamuk", kopek, "Maltese Terrier", new DateOnly(2021, 9, 5), 5.8m);
        var tarcin = Hayvan(murat, "Tarçın", kedi, "Tekir", new DateOnly(2023, 4, 12), 3.9m);
        var badem = Hayvan(murat, "Badem", tavsan, "Hollanda Lop", new DateOnly(2024, 5, 30), 1.6m);
        db.EvcilHayvanlar.AddRange(elifPamuk, karabas, mavi, muratPamuk, tarcin, badem);

        // --- Aşı kayıtları (tarihler bugüne göre hesaplanır, uyarılar her zaman görünür) ---
        AsiKaydi Asi(EvcilHayvan h, string ad, int yapildiGunOnce, int? sonrakiGunSonra) => new()
        {
            EvcilHayvan = h,
            AsiAdi = ad,
            YapildigiTarih = bugun.AddDays(-yapildiGunOnce),
            SonrakiDozTarihi = sonrakiGunSonra == null ? null : bugun.AddDays(sonrakiGunSonra.Value)
        };

        db.AsiKayitlari.AddRange(
            Asi(elifPamuk, "Karma aşı", 360, 5),          // 7 gün içinde: sarı uyarı
            Asi(karabas, "Kuduz aşısı", 400, -35),        // süresi geçmiş: kırmızı uyarı
            Asi(karabas, "İç/dış parazit", 60, 30),       // yaklaşan ama 7 günden uzak
            Asi(muratPamuk, "Kuduz aşısı", 200, null),    // sonraki doz yok
            Asi(tarcin, "İç parazit", 200, -100),         // eski kayıt; aynı aşı sonra yapıldığı için gecikmiş sayılmaz
            Asi(tarcin, "İç parazit", 95, 85),
            Asi(badem, "Myxomatosis aşısı", 120, 245));

        // --- Randevular: beş durumun hepsi ---
        DateOnly SonrakiGun(DayOfWeek g)
        {
            var fark = ((int)g - (int)bugun.DayOfWeek + 7) % 7;
            return bugun.AddDays(fark == 0 ? 7 : fark);
        }

        DateOnly OncekiGun(DayOfWeek g)
        {
            var fark = ((int)bugun.DayOfWeek - (int)g + 7) % 7;
            return bugun.AddDays(-(fark == 0 ? 7 : fark));
        }

        Randevu RandevuOlustur(EvcilHayvan hayvan, Hizmet hizmet, Veteriner vet, DateOnly gun, int saat, int dakika,
            RandevuDurumu durum, string? not = null, string? redNedeni = null, ApplicationUser? islemYapan = null)
        {
            var baslangic = gun.ToDateTime(new TimeOnly(saat, dakika)); // Kind = Unspecified (yerel klinik saati)
            var islemTarihi = durum == RandevuDurumu.Bekliyor
                ? (DateTime?)null
                : DateTime.SpecifyKind(baslangic.AddMinutes(hizmet.SureDakika + 10), DateTimeKind.Utc);
            return new Randevu
            {
                EvcilHayvan = hayvan,
                Hizmet = hizmet,
                Veteriner = vet,
                Baslangic = baslangic,
                Bitis = baslangic.AddMinutes(hizmet.SureDakika),
                SureDakika = hizmet.SureDakika,
                Ucret = hizmet.Ucret,
                Durum = durum,
                MuayeneNotu = not,
                RedNedeni = redNedeni,
                IslemYapanKullaniciId = durum == RandevuDurumu.Bekliyor ? null : (islemYapan ?? vet.User).Id,
                IslemTarihi = islemTarihi,
                OlusturmaTarihi = DateTime.SpecifyKind(baslangic.AddDays(-3), DateTimeKind.Utc)
            };
        }

        db.Randevular.AddRange(
            // Geçmiş, tamamlanmış (ciro raporu için)
            RandevuOlustur(elifPamuk, Bul(patiHizmetleri, "Muayene"), ayse, OncekiGun(DayOfWeek.Tuesday), 10, 0,
                RandevuDurumu.Tamamlandi, "Genel durum iyi. Kilo ve ateş normal. Bir ay sonra kontrol önerildi."),
            RandevuOlustur(karabas, Bul(patiHizmetleri, "Aşı"), mehmet, OncekiGun(DayOfWeek.Friday), 11, 0,
                RandevuDurumu.Tamamlandi, "Karma aşı yapıldı. Bir yıl sonra tekrar edilecek."),
            RandevuOlustur(muratPamuk, Bul(canHizmetleri, "Tıraş ve bakım"), zeynep, OncekiGun(DayOfWeek.Thursday), 14, 0,
                RandevuDurumu.Tamamlandi, "Tüy bakımı yapıldı, ciltte sorun görülmedi."),
            RandevuOlustur(badem, Bul(canHizmetleri, "Muayene"), can, OncekiGun(DayOfWeek.Wednesday), 11, 0,
                RandevuDurumu.Tamamlandi, "Dişleri normal. Taze ot ve saman ağırlıklı beslenme önerildi."),
            // Gelecek
            RandevuOlustur(elifPamuk, Bul(patiHizmetleri, "Aşı"), ayse, SonrakiGun(DayOfWeek.Tuesday), 14, 0, RandevuDurumu.Onaylandi),
            RandevuOlustur(karabas, Bul(patiHizmetleri, "Diş temizliği"), ayse, SonrakiGun(DayOfWeek.Thursday), 10, 0, RandevuDurumu.Bekliyor),
            RandevuOlustur(mavi, Bul(patiHizmetleri, "Muayene"), ayse, SonrakiGun(DayOfWeek.Wednesday), 13, 30, RandevuDurumu.Bekliyor),
            RandevuOlustur(tarcin, Bul(canHizmetleri, "Kısırlaştırma"), can, SonrakiGun(DayOfWeek.Friday), 10, 0,
                RandevuDurumu.Reddedildi, redNedeni: "Hekim o gün ameliyatta olduğu için randevu uygun değil."),
            RandevuOlustur(muratPamuk, Bul(canHizmetleri, "Aşı"), zeynep, SonrakiGun(DayOfWeek.Monday), 15, 0, RandevuDurumu.Reddedildi),
            RandevuOlustur(karabas, Bul(patiHizmetleri, "Tıraş ve bakım"), ayse, SonrakiGun(DayOfWeek.Friday), 15, 0,
                RandevuDurumu.Iptal, islemYapan: elif));

        await db.SaveChangesAsync();
    }
}
