using System.Data;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

// Randevuyla ilgili TÜM iş kuralları burada. MVC, API ve MCP sadece bu servisi çağırır.
public class RandevuService : IRandevuService
{
    private const string AyniAndaMesaji = "Aynı anda başka bir randevu alındı, lütfen tekrar deneyin.";

    private readonly AppDbContext _db;
    private readonly ISaat _saat;

    public RandevuService(AppDbContext db, ISaat saat)
    {
        _db = db;
        _saat = saat;
    }

    // Kontrol sırasında yüklenen kayıtlar; tekrar sorgulamamak için döndürülür.
    private record KontrolBilgisi(EvcilHayvan Hayvan, Hizmet Hizmet, Veteriner Veteriner, int SureDakika);

    // ------------------------------------------------------------------
    // 5.3 Rezervasyon kontrolü
    // ------------------------------------------------------------------

    public async Task<IslemSonucu> KontrolEtAsync(RandevuTalebi talep, KullaniciBaglami ctx, int? haricRandevuId = null)
    {
        var sonuc = await KontrolAsync(talep, ctx, haricRandevuId, null);
        return sonuc.Basarili
            ? IslemSonucu.Basari()
            : IslemSonucu.Hata(sonuc.HataTuru ?? HataTuru.Gecersiz, sonuc.Mesaj);
    }

    // sureDakika doluysa hizmetin güncel süresi yerine o süre kullanılır (admin düzenlemede, hizmet değişmediyse
    // randevunun kendi kopyalanmış süresi geçerlidir).
    private async Task<IslemSonucu<KontrolBilgisi>> KontrolAsync(
        RandevuTalebi talep, KullaniciBaglami ctx, int? haricRandevuId, int? sureDakika)
    {
        var baslangic = YerelSaat(talep.Baslangic);

        // 1. Hayvan var, aktif ve kullanıcıya görünür mü? (Üye sadece kendi hayvanını seçebilir.)
        var hayvan = await _db.GorunurHayvanlar(ctx)
            .Include(h => h.Tur).ThenInclude(t => t.GerekliUzmanlik)
            .FirstOrDefaultAsync(h => h.Id == talep.EvcilHayvanId && h.IsActive);
        if (hayvan == null)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Bulunamadi, "Evcil hayvan bulunamadı.");
        }

        // 2. Hizmet ve hekim var ve aktif mi?
        var hizmet = await _db.Hizmetler
            .FirstOrDefaultAsync(h => h.Id == talep.HizmetId && h.IsActive && h.Klinik.IsActive);
        if (hizmet == null)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Bulunamadi, "Hizmet bulunamadı.");
        }

        var veteriner = await _db.Veterinerler
            .Include(v => v.Hizmetler)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Musaitlikler)
            .AsSplitQuery()
            .FirstOrDefaultAsync(v => v.Id == talep.VeterinerId && v.IsActive && v.Klinik.IsActive);
        if (veteriner == null)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        // 3. Hekim bu hizmeti veriyor mu?
        if (veteriner.Hizmetler.All(h => h.Id != hizmet.Id))
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, "Seçilen hekim bu hizmeti vermiyor.");
        }

        // 4. Hizmet ve hekim aynı klinikte mi?
        if (hizmet.KlinikId != veteriner.KlinikId)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, "Seçilen hekim ve hizmet aynı klinikte değil.");
        }

        // 5. Tür belirli bir uzmanlık istiyorsa hekimde o uzmanlık olmalı.
        if (hayvan.Tur.GerekliUzmanlikId is int gerekliUzmanlikId &&
            veteriner.Uzmanliklar.All(u => u.Id != gerekliUzmanlikId))
        {
            var uzmanlikAdi = hayvan.Tur.GerekliUzmanlik?.Ad ?? "gerekli";
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, $"Bu tür için ‘{uzmanlikAdi}’ uzmanlığı gerekir.");
        }

        // 6. Başlangıç gelecekte olmalı.
        if (baslangic <= _saat.Simdi)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, "Randevu zamanı gelecekte olmalıdır.");
        }

        // Üye çok ileri bir tarihi ve çok sayıda saati tutamaz; yönetici için sınır yok.
        if (!ctx.IsAdmin)
        {
            if (RandevuKurallari.CokIleriMi(DateOnly.FromDateTime(baslangic), _saat.Simdi))
            {
                return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, RandevuKurallari.CokIleriMesaji);
            }

            if (haricRandevuId == null && await AcikRandevuSayisiAsync(hayvan.SahipId) >= RandevuKurallari.EnFazlaAcikRandevu)
            {
                return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz,
                    $"Aynı anda en fazla {RandevuKurallari.EnFazlaAcikRandevu} açık randevunuz olabilir. " +
                    "Yeni randevu için mevcut bir randevunun tamamlanmasını bekleyin veya birini iptal edin.");
            }
        }

        var sure = sureDakika ?? hizmet.SureDakika;
        var bitis = baslangic.AddMinutes(sure);
        var tarih = DateOnly.FromDateTime(baslangic);

        // 7. Klinik o gün ve saatte açık mı? Bitiş saati de kapanıştan önce olmalı.
        var gunSaatleri = await _db.KlinikCalismaSaatleri
            .Where(s => s.KlinikId == hizmet.KlinikId && s.Gun == baslangic.DayOfWeek)
            .ToListAsync();
        var saatHatasi = RandevuKurallari.KlinikSaatHatasi(gunSaatleri, baslangic, bitis);
        if (saatHatasi != null)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, saatHatasi);
        }

        // 8. Klinik tatili ve hekim izni
        if (await _db.KlinikTatilleri.AnyAsync(t => t.KlinikId == hizmet.KlinikId && t.Tarih == tarih))
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, "Klinik bu tarihte tatil.");
        }

        if (await _db.VeterinerIzinleri.AnyAsync(i => i.VeterinerId == veteriner.Id && i.Tarih == tarih))
        {
            return IslemSonucu<KontrolBilgisi>.Hata(HataTuru.Gecersiz, "Hekim bu tarihte izinli.");
        }

        // 9, 10, 11. Hekim müsaitliği, hekim çakışması, hayvan çakışması
        var zaman = await ZamanVeCakismaKontroluAsync(veteriner, hayvan.Id, baslangic, bitis, haricRandevuId);
        if (!zaman.Basarili)
        {
            return IslemSonucu<KontrolBilgisi>.Hata(zaman);
        }

        return IslemSonucu<KontrolBilgisi>.Basari(new KontrolBilgisi(hayvan, hizmet, veteriner, sure));
    }

    // Üyenin henüz başlamamış Bekliyor/Onaylandi randevuları.
    private Task<int> AcikRandevuSayisiAsync(string sahipId)
    {
        var simdi = YerelSaat(_saat.Simdi);
        return _db.Randevular.CountAsync(r => r.EvcilHayvan.SahipId == sahipId
            && (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)
            && r.Baslangic > simdi);
    }

    // Adım 9-11: onaylama sırasında da aynen tekrar çalıştırılır.
    // veteriner.Musaitlikler yüklenmiş olmalı.
    // sadeceOnaylilar: onaylama sırasında true. Bekleyen başka talepler henüz kesinleşmediği için onayı engellemez;
    // yeni randevu alırken ise Bekliyor ve Onaylandi ikisi de saati kapatır.
    private async Task<IslemSonucu> ZamanVeCakismaKontroluAsync(
        Veteriner veteriner, int hayvanId, DateTime baslangic, DateTime bitis, int? haricRandevuId,
        bool sadeceOnaylilar = false)
    {
        // 9. Hekimin o günkü müsaitlik bloklarından biri randevuyu tamamen içermeli.
        var musaitlikHatasi = RandevuKurallari.MusaitlikHatasi(veteriner.Musaitlikler, baslangic, bitis);
        if (musaitlikHatasi != null)
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, musaitlikHatasi);
        }

        // 10 ve 11. Sadece Bekliyor ve Onaylandi randevular saati bloklar; Reddedildi ve Iptal bloklamaz.
        var gunRandevulari = await EngelleyenRandevulariGetirAsync(
            veteriner.Id, hayvanId, baslangic.Date, haricRandevuId, sadeceOnaylilar);

        var hekimCakisan = RandevuKurallari.CakisaniBul(gunRandevulari.Where(r => r.VeterinerId == veteriner.Id), baslangic, bitis);
        if (hekimCakisan != null)
        {
            return IslemSonucu.Hata(HataTuru.Cakisma,
                $"Hekimin {RandevuKurallari.Aralik(hekimCakisan)} arasında başka bir randevusu var.");
        }

        var hayvanCakisan = RandevuKurallari.CakisaniBul(gunRandevulari.Where(r => r.EvcilHayvanId == hayvanId), baslangic, bitis);
        if (hayvanCakisan != null)
        {
            return IslemSonucu.Hata(HataTuru.Cakisma,
                $"Evcil hayvanın {RandevuKurallari.Aralik(hayvanCakisan)} arasında başka bir randevusu var.");
        }

        return IslemSonucu.Basari();
    }

    // O gün hekimin veya hayvanın Bekliyor/Onaylandi randevuları (haricRandevuId hariç).
    private Task<List<Randevu>> EngelleyenRandevulariGetirAsync(
        int veterinerId, int hayvanId, DateTime gun, int? haricRandevuId, bool sadeceOnaylilar)
    {
        var gunBasi = gun.Date;
        var ertesiGun = gunBasi.AddDays(1);

        return _db.Randevular
            .AsNoTracking()
            .Where(r => (r.Durum == RandevuDurumu.Onaylandi || (!sadeceOnaylilar && r.Durum == RandevuDurumu.Bekliyor))
                        && (r.VeterinerId == veterinerId || r.EvcilHayvanId == hayvanId)
                        && r.Baslangic >= gunBasi && r.Baslangic < ertesiGun
                        && (haricRandevuId == null || r.Id != haricRandevuId))
            .ToListAsync();
    }

    // ------------------------------------------------------------------
    // 5.4 Oluşturma ve durum değişiklikleri
    // ------------------------------------------------------------------

    public Task<IslemSonucu<Randevu>> OlusturAsync(RandevuTalebi talep, KullaniciBaglami ctx) =>
        SerializableCalistirAsync(async () =>
        {
            var kontrol = await KontrolAsync(talep, ctx, null, null);
            if (!kontrol.Basarili)
            {
                return IslemSonucu<Randevu>.Hata(kontrol);
            }

            var bilgi = kontrol.Veri!;
            var baslangic = YerelSaat(talep.Baslangic);
            var randevu = new Randevu
            {
                EvcilHayvanId = bilgi.Hayvan.Id,
                HizmetId = bilgi.Hizmet.Id,
                VeterinerId = bilgi.Veteriner.Id,
                Baslangic = baslangic,
                Bitis = baslangic.AddMinutes(bilgi.SureDakika),
                // Süre ve ücret randevu anında kopyalanır (snapshot).
                SureDakika = bilgi.SureDakika,
                Ucret = bilgi.Hizmet.Ucret,
                // Her giriş noktasından yeni randevu her zaman Bekliyor başlar.
                Durum = RandevuDurumu.Bekliyor,
                OlusturmaTarihi = _saat.UtcSimdi
            };

            _db.Randevular.Add(randevu);
            await _db.SaveChangesAsync();
            return IslemSonucu<Randevu>.Basari(randevu);
        });

    public Task<IslemSonucu<Randevu>> OnaylaAsync(int randevuId, KullaniciBaglami ctx) =>
        SerializableCalistirAsync(async () =>
        {
            var randevu = await GorunurRandevuBulAsync(randevuId, ctx);
            if (randevu == null)
            {
                return RandevuBulunamadi();
            }

            if (!AdminVeyaKendiHekim(randevu, ctx))
            {
                return IslemSonucu<Randevu>.Hata(HataTuru.Yasak, "Bu randevuyu onaylama yetkiniz yok.");
            }

            if (randevu.Durum != RandevuDurumu.Bekliyor)
            {
                return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Sadece bekleyen randevular onaylanabilir.");
            }

            // Saati geçen talep onaylanamaz; reddedilerek veya iptal edilerek kapatılır.
            if (!OnaylanabilirMi(randevu))
            {
                return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Saati geçmiş randevu onaylanamaz.");
            }

            // Onaydan önce 9-11. kontroller kendisi hariç tekrar yapılır.
            var veteriner = await _db.Veterinerler.Include(v => v.Musaitlikler).FirstAsync(v => v.Id == randevu.VeterinerId);
            var zaman = await ZamanVeCakismaKontroluAsync(
                veteriner, randevu.EvcilHayvanId, randevu.Baslangic, randevu.Bitis, randevu.Id, sadeceOnaylilar: true);
            if (!zaman.Basarili)
            {
                return IslemSonucu<Randevu>.Hata(zaman);
            }

            DurumuDegistir(randevu, RandevuDurumu.Onaylandi, ctx);
            await _db.SaveChangesAsync();
            return IslemSonucu<Randevu>.Basari(randevu);
        });

    public async Task<IslemSonucu<Randevu>> ReddetAsync(int randevuId, string? neden, KullaniciBaglami ctx)
    {
        var randevu = await GorunurRandevuBulAsync(randevuId, ctx);
        if (randevu == null)
        {
            return RandevuBulunamadi();
        }

        if (!AdminVeyaKendiHekim(randevu, ctx))
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Yasak, "Bu randevuyu reddetme yetkiniz yok.");
        }

        if (randevu.Durum != RandevuDurumu.Bekliyor)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Sadece bekleyen randevular reddedilebilir.");
        }

        // Red nedeni isteğe bağlıdır: boşsa null saklanır.
        var temizNeden = Temizle(neden);
        if (temizNeden?.Length > 500)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Red nedeni en fazla 500 karakter olabilir.");
        }

        randevu.RedNedeni = temizNeden;
        DurumuDegistir(randevu, RandevuDurumu.Reddedildi, ctx);
        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Basari(randevu);
    }

    public async Task<IslemSonucu<Randevu>> TamamlaAsync(int randevuId, string? not, KullaniciBaglami ctx)
    {
        var randevu = await GorunurRandevuBulAsync(randevuId, ctx);
        if (randevu == null)
        {
            return RandevuBulunamadi();
        }

        if (!AdminVeyaKendiHekim(randevu, ctx))
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Yasak, "Bu randevuyu tamamlama yetkiniz yok.");
        }

        if (randevu.Durum != RandevuDurumu.Onaylandi)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Sadece onaylanmış randevular tamamlanabilir.");
        }

        if (_saat.Simdi < randevu.Baslangic)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Randevu saati gelmeden tamamlanamaz.");
        }

        var temizNot = Temizle(not);
        if (temizNot?.Length > 2000)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Muayene notu en fazla 2000 karakter olabilir.");
        }

        randevu.MuayeneNotu = temizNot;
        DurumuDegistir(randevu, RandevuDurumu.Tamamlandi, ctx);
        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Basari(randevu);
    }

    public async Task<IslemSonucu<Randevu>> MuayeneNotuKaydetAsync(int randevuId, string? not, KullaniciBaglami ctx)
    {
        var randevu = await GorunurRandevuBulAsync(randevuId, ctx);
        if (randevu == null)
        {
            return RandevuBulunamadi();
        }

        if (!AdminVeyaKendiHekim(randevu, ctx))
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Yasak, "Muayene notunu sadece ilgili hekim veya yönetici düzenleyebilir.");
        }

        if (randevu.Durum != RandevuDurumu.Tamamlandi)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Muayene notu sadece tamamlanmış randevulara eklenebilir.");
        }

        var temizNot = Temizle(not);
        if (temizNot?.Length > 2000)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Muayene notu en fazla 2000 karakter olabilir.");
        }

        randevu.MuayeneNotu = temizNot;
        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Basari(randevu);
    }

    public async Task<IslemSonucu<Randevu>> IptalAsync(int randevuId, KullaniciBaglami ctx)
    {
        var randevu = await GorunurRandevuBulAsync(randevuId, ctx);
        if (randevu == null)
        {
            return RandevuBulunamadi();
        }

        // Sadece randevunun sahibi veya yönetici iptal edebilir; hekim edemez.
        var sahibi = randevu.EvcilHayvan.SahipId == ctx.UserId;
        if (!ctx.IsAdmin && !sahibi)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Yasak, "Bu randevuyu iptal etme yetkiniz yok.");
        }

        if (randevu.Durum != RandevuDurumu.Bekliyor && randevu.Durum != RandevuDurumu.Onaylandi)
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Bu durumdaki randevu iptal edilemez.");
        }

        // E11: üye için 24 saat kuralı; yönetici için sınır yok.
        if (!ctx.IsAdmin && !RandevuKurallari.IptalSuresiYeterli(randevu.Baslangic, _saat.Simdi))
        {
            return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Randevuya 24 saatten az kaldığı için iptal edilemez.");
        }

        DurumuDegistir(randevu, RandevuDurumu.Iptal, ctx);
        await _db.SaveChangesAsync();
        return IslemSonucu<Randevu>.Basari(randevu);
    }

    // ------------------------------------------------------------------
    // Admin CRUD
    // ------------------------------------------------------------------

    public Task<IslemSonucu<Randevu>> AdminGuncelleAsync(int randevuId, RandevuTalebi talep, KullaniciBaglami ctx) =>
        SerializableCalistirAsync(async () =>
        {
            if (!ctx.IsAdmin)
            {
                return IslemSonucu<Randevu>.Hata(HataTuru.Yasak, "Bu işlem için yönetici olmalısınız.");
            }

            var randevu = await _db.Randevular.FirstOrDefaultAsync(r => r.Id == randevuId);
            if (randevu == null)
            {
                return RandevuBulunamadi();
            }

            // Reddedildi, Iptal ve Tamamlandi son durumdur; düzenlenemez.
            if (randevu.Durum != RandevuDurumu.Bekliyor && randevu.Durum != RandevuDurumu.Onaylandi)
            {
                return IslemSonucu<Randevu>.Hata(HataTuru.Gecersiz, "Bu durumdaki randevu düzenlenemez.");
            }

            // Hizmet değişmediyse randevunun kendi süresi ve ücreti korunur.
            var hizmetDegisti = talep.HizmetId != randevu.HizmetId;
            var kontrol = await KontrolAsync(talep, ctx, randevu.Id, hizmetDegisti ? null : randevu.SureDakika);
            if (!kontrol.Basarili)
            {
                return IslemSonucu<Randevu>.Hata(kontrol);
            }

            var bilgi = kontrol.Veri!;
            if (hizmetDegisti)
            {
                randevu.SureDakika = bilgi.Hizmet.SureDakika;
                randevu.Ucret = bilgi.Hizmet.Ucret;
            }

            randevu.EvcilHayvanId = bilgi.Hayvan.Id;
            randevu.HizmetId = bilgi.Hizmet.Id;
            randevu.VeterinerId = bilgi.Veteriner.Id;
            randevu.Baslangic = YerelSaat(talep.Baslangic);
            randevu.Bitis = randevu.Baslangic.AddMinutes(randevu.SureDakika);

            await _db.SaveChangesAsync();
            return IslemSonucu<Randevu>.Basari(randevu);
        });

    public async Task<IslemSonucu> AdminSilAsync(int randevuId, KullaniciBaglami ctx)
    {
        if (!ctx.IsAdmin)
        {
            return IslemSonucu.Hata(HataTuru.Yasak, "Bu işlem için yönetici olmalısınız.");
        }

        var randevu = await _db.Randevular.FirstOrDefaultAsync(r => r.Id == randevuId);
        if (randevu == null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Randevu bulunamadı.");
        }

        _db.Randevular.Remove(randevu);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari();
    }

    // ------------------------------------------------------------------
    // Okuma
    // ------------------------------------------------------------------

    public bool IptalEdilebilirMi(Randevu randevu, KullaniciBaglami ctx)
    {
        if (randevu.Durum != RandevuDurumu.Bekliyor && randevu.Durum != RandevuDurumu.Onaylandi)
        {
            return false;
        }

        if (ctx.IsAdmin)
        {
            return true;
        }

        return randevu.EvcilHayvan.SahipId == ctx.UserId && RandevuKurallari.IptalSuresiYeterli(randevu.Baslangic, _saat.Simdi);
    }

    public bool OnaylanabilirMi(Randevu randevu) =>
        randevu.Durum == RandevuDurumu.Bekliyor && randevu.Baslangic > _saat.Simdi;

    public bool TamamlanabilirMi(Randevu randevu) =>
        randevu.Durum == RandevuDurumu.Onaylandi && _saat.Simdi >= randevu.Baslangic;

    public async Task<IslemSonucu<Randevu>> GetirAsync(int randevuId, KullaniciBaglami ctx)
    {
        var randevu = await RandevuSorgusu(ctx).AsNoTracking().FirstOrDefaultAsync(r => r.Id == randevuId);
        return randevu == null ? RandevuBulunamadi() : IslemSonucu<Randevu>.Basari(randevu);
    }

    public async Task<IslemSonucu<IReadOnlyList<Randevu>>> ListeleAsync(RandevuFiltresi filtre, KullaniciBaglami ctx)
    {
        var sorgu = RandevuSorgusu(ctx).AsNoTracking();

        if (filtre.Durum is RandevuDurumu durum)
        {
            sorgu = sorgu.Where(r => r.Durum == durum);
        }

        if (filtre.BaslangicTarihi is DateOnly bas)
        {
            var basZamani = bas.ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic >= basZamani);
        }

        if (filtre.BitisTarihi is DateOnly bit)
        {
            var bitZamani = bit.AddDays(1).ToDateTime(TimeOnly.MinValue);
            sorgu = sorgu.Where(r => r.Baslangic < bitZamani);
        }

        if (filtre.KlinikId is int klinikId)
        {
            sorgu = sorgu.Where(r => r.Hizmet.KlinikId == klinikId);
        }

        if (filtre.VeterinerId is int veterinerId)
        {
            sorgu = sorgu.Where(r => r.VeterinerId == veterinerId);
        }

        if (filtre.EvcilHayvanId is int hayvanId)
        {
            sorgu = sorgu.Where(r => r.EvcilHayvanId == hayvanId);
        }

        var liste = await sorgu.OrderBy(r => r.Baslangic).ToListAsync();
        return IslemSonucu<IReadOnlyList<Randevu>>.Basari(liste);
    }

    // ------------------------------------------------------------------
    // 5.5 Uygun saatler
    // ------------------------------------------------------------------

    public async Task<IslemSonucu<UygunSaatSonucu>> UygunSaatleriGetirAsync(
        int hizmetId, DateOnly tarih, KullaniciBaglami? ctx = null, int? evcilHayvanId = null)
    {
        // 1. Hizmet aktif mi, tarih geçmiş mi?
        var hizmet = await _db.Hizmetler.AsNoTracking()
            .FirstOrDefaultAsync(h => h.Id == hizmetId && h.IsActive && h.Klinik.IsActive);
        if (hizmet == null)
        {
            return IslemSonucu<UygunSaatSonucu>.Hata(HataTuru.Bulunamadi, "Hizmet bulunamadı.");
        }

        if (tarih < DateOnly.FromDateTime(_saat.Simdi))
        {
            return IslemSonucu<UygunSaatSonucu>.Hata(HataTuru.Gecersiz, "Geçmiş bir tarih için randevu alınamaz.");
        }

        if (ctx?.IsAdmin != true && RandevuKurallari.CokIleriMi(tarih, _saat.Simdi))
        {
            return IslemSonucu<UygunSaatSonucu>.Hata(HataTuru.Gecersiz, RandevuKurallari.CokIleriMesaji);
        }

        // 2. Hayvan seçildiyse sahiplik ve tür-uzmanlık kuralı
        int? gerekliUzmanlikId = null;
        if (evcilHayvanId is int hayvanId)
        {
            if (ctx == null)
            {
                return IslemSonucu<UygunSaatSonucu>.Hata(HataTuru.Yasak, "Evcil hayvan seçmek için giriş yapmalısınız.");
            }

            var hayvan = await _db.GorunurHayvanlar(ctx).AsNoTracking()
                .Where(h => h.Id == hayvanId && h.IsActive)
                .Select(h => new { h.Tur.GerekliUzmanlikId })
                .FirstOrDefaultAsync();
            if (hayvan == null)
            {
                return IslemSonucu<UygunSaatSonucu>.Hata(HataTuru.Bulunamadi, "Evcil hayvan bulunamadı.");
            }

            gerekliUzmanlikId = hayvan.GerekliUzmanlikId;
        }

        // 3. Klinik kapalıysa veya tatildeyse boş liste ve açıklama
        var gunSaatleri = await _db.KlinikCalismaSaatleri.AsNoTracking()
            .Where(s => s.KlinikId == hizmet.KlinikId && s.Gun == tarih.DayOfWeek)
            .ToListAsync();
        if (gunSaatleri.Count == 0)
        {
            return Bos("Klinik bu tarihte kapalı.");
        }

        if (await _db.KlinikTatilleri.AnyAsync(t => t.KlinikId == hizmet.KlinikId && t.Tarih == tarih))
        {
            return Bos("Klinik bu tarihte tatil.");
        }

        // Aday hekimler: aktif, aynı klinik, bu hizmeti veriyor, gerekli uzmanlığı var, o gün izinli değil.
        var hekimler = await _db.Veterinerler.AsNoTracking()
            .Where(v => v.IsActive
                        && v.KlinikId == hizmet.KlinikId
                        && v.Hizmetler.Any(h => h.Id == hizmet.Id)
                        && (gerekliUzmanlikId == null || v.Uzmanliklar.Any(u => u.Id == gerekliUzmanlikId))
                        && !v.Izinler.Any(i => i.Tarih == tarih))
            .Include(v => v.User)
            .Include(v => v.Uzmanliklar)
            .Include(v => v.Musaitlikler)
            .AsSplitQuery()
            .ToListAsync();

        // O günün engelleyen randevuları (hekimler ve seçilen hayvan için), tek sorguda.
        var gunBasi = tarih.ToDateTime(TimeOnly.MinValue);
        var ertesiGun = gunBasi.AddDays(1);
        var hekimIdleri = hekimler.Select(v => v.Id).ToList();
        var randevular = await _db.Randevular.AsNoTracking()
            .Where(r => (r.Durum == RandevuDurumu.Bekliyor || r.Durum == RandevuDurumu.Onaylandi)
                        && r.Baslangic >= gunBasi && r.Baslangic < ertesiGun
                        && (hekimIdleri.Contains(r.VeterinerId) || (evcilHayvanId != null && r.EvcilHayvanId == evcilHayvanId)))
            .ToListAsync();
        var hayvanRandevulari = randevular.Where(r => r.EvcilHayvanId == evcilHayvanId).ToList();

        var sonuc = new List<UygunHekim>();
        foreach (var hekim in hekimler)
        {
            var hekimRandevulari = randevular.Where(r => r.VeterinerId == hekim.Id).ToList();
            var saatler = new SortedSet<TimeOnly>();
            var doluSaatler = new SortedSet<TimeOnly>();

            foreach (var blok in hekim.Musaitlikler.Where(m => m.Gun == tarih.DayOfWeek))
            {
                foreach (var slot in ZamanKurallari.SlotlariUret(blok.Baslangic, blok.Bitis, hizmet.SureDakika))
                {
                    var baslangic = tarih.ToDateTime(slot);
                    var bitis = baslangic.AddMinutes(hizmet.SureDakika);

                    // KontrolAsync ile aynı kural metotları kullanılır; dönen her boş saat kontrolden geçer.
                    // Geçmiş saatler ve hekimin/kliniğin çalışmadığı saatler hiç listelenmez.
                    var calismaSaatinde = baslangic > _saat.Simdi
                                          && RandevuKurallari.KlinikSaatHatasi(gunSaatleri, baslangic, bitis) == null
                                          && RandevuKurallari.MusaitlikHatasi(hekim.Musaitlikler, baslangic, bitis) == null;
                    if (!calismaSaatinde)
                    {
                        continue;
                    }

                    // Çalışma saatinde ama hekimin veya hayvanın başka randevusuyla çakışıyorsa "dolu" listesine girer.
                    var dolu = RandevuKurallari.CakisaniBul(hekimRandevulari, baslangic, bitis) != null
                               || RandevuKurallari.CakisaniBul(hayvanRandevulari, baslangic, bitis) != null;
                    (dolu ? doluSaatler : saatler).Add(slot);
                }
            }

            if (saatler.Count > 0 || doluSaatler.Count > 0)
            {
                sonuc.Add(new UygunHekim(
                    hekim.Id,
                    $"{hekim.User.Ad} {hekim.User.Soyad}",
                    hekim.Unvan,
                    hekim.Uzmanliklar.Select(u => u.Ad).OrderBy(ad => ad).ToList(),
                    SaatMetinleri(saatler),
                    SaatMetinleri(doluSaatler)));
            }
        }

        if (sonuc.Count == 0)
        {
            return Bos("Bu tarihte uygun hekim yok.");
        }

        var tumuDolu = sonuc.All(h => h.Saatler.Count == 0);
        var mesaj = tumuDolu ? "Bu tarihte boş saat kalmadı." : null;
        return IslemSonucu<UygunSaatSonucu>.Basari(new UygunSaatSonucu(mesaj, sonuc.OrderBy(h => h.AdSoyad).ToList()), mesaj);

        static IslemSonucu<UygunSaatSonucu> Bos(string mesaj) =>
            IslemSonucu<UygunSaatSonucu>.Basari(new UygunSaatSonucu(mesaj, []), mesaj);

        static List<string> SaatMetinleri(SortedSet<TimeOnly> saatler) =>
            saatler.Select(s => s.ToString("HH:mm", CultureInfo.InvariantCulture)).ToList();
    }

    // ------------------------------------------------------------------
    // Yardımcılar
    // ------------------------------------------------------------------

    // Randevu oluşturma, onaylama ve admin düzenleme "kontrol + yazma" adımlarını tek serializable transaction'da yapar (E9).
    // PostgreSQL aynı anda gelen iki işlemden birini 40001 hatasıyla reddederse bu bir çakışma sayılır.
    private async Task<IslemSonucu<Randevu>> SerializableCalistirAsync(Func<Task<IslemSonucu<Randevu>>> islem)
    {
        try
        {
            await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var sonuc = await islem();
            if (sonuc.Basarili)
            {
                await transaction.CommitAsync();
            }

            return sonuc;
        }
        catch (Exception ex) when (SerilestirmeHatasiMi(ex))
        {
            _db.ChangeTracker.Clear();
            return IslemSonucu<Randevu>.Hata(HataTuru.Cakisma, AyniAndaMesaji);
        }
    }

    private static bool SerilestirmeHatasiMi(Exception? ex)
    {
        for (; ex != null; ex = ex.InnerException)
        {
            if (ex is PostgresException { SqlState: PostgresErrorCodes.SerializationFailure })
            {
                return true;
            }
        }

        return false;
    }

    // Randevu, kullanıcıya görünüyorsa gelir; görünmüyorsa null (yani 404).
    private Task<Randevu?> GorunurRandevuBulAsync(int randevuId, KullaniciBaglami ctx) =>
        _db.GorunurRandevular(ctx).Include(r => r.EvcilHayvan).FirstOrDefaultAsync(r => r.Id == randevuId);

    private IQueryable<Randevu> RandevuSorgusu(KullaniciBaglami ctx) =>
        _db.GorunurRandevular(ctx)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h.Tur)
            .Include(r => r.EvcilHayvan).ThenInclude(h => h.Sahip)
            .Include(r => r.Hizmet).ThenInclude(h => h.Klinik)
            .Include(r => r.Veteriner).ThenInclude(v => v.User);

    private static bool AdminVeyaKendiHekim(Randevu randevu, KullaniciBaglami ctx) =>
        ctx.IsAdmin || (ctx.VeterinerId != null && ctx.VeterinerId == randevu.VeterinerId);

    // E10: her durum değişikliğinde kim ve ne zaman yaptı kaydedilir.
    private void DurumuDegistir(Randevu randevu, RandevuDurumu yeniDurum, KullaniciBaglami ctx)
    {
        randevu.Durum = yeniDurum;
        randevu.IslemYapanKullaniciId = ctx.UserId;
        randevu.IslemTarihi = _saat.UtcSimdi;
    }

    private static IslemSonucu<Randevu> RandevuBulunamadi() =>
        IslemSonucu<Randevu>.Hata(HataTuru.Bulunamadi, "Randevu bulunamadı.");

    private static string? Temizle(string? metin)
    {
        var temiz = metin?.Trim();
        return string.IsNullOrEmpty(temiz) ? null : temiz;
    }

    // Randevu saatleri klinikteki yerel saattir; Npgsql "timestamp without time zone" için Unspecified ister.
    private static DateTime YerelSaat(DateTime zaman) => DateTime.SpecifyKind(zaman, DateTimeKind.Unspecified);
}

// Veritabanına dokunmayan kural metotları. Hem KontrolEtAsync hem uygun saat listesi aynı metotları kullanır.
internal static class RandevuKurallari
{
    // Üye için sınırlar: en fazla 60 gün sonrası ve aynı anda 5 açık randevu.
    public const int EnFazlaGun = 60;
    public const int EnFazlaAcikRandevu = 5;

    public static readonly string CokIleriMesaji = $"Randevu en fazla {EnFazlaGun} gün sonrası için alınabilir.";

    public static bool CokIleriMi(DateOnly tarih, DateTime simdi) =>
        tarih > DateOnly.FromDateTime(simdi).AddDays(EnFazlaGun);

    // E11: iptal için randevuya 24 saatten FAZLA kalmış olmalı (tam 24 saat kalmışsa iptal edilemez).
    public static bool IptalSuresiYeterli(DateTime baslangic, DateTime simdi) =>
        baslangic - simdi > TimeSpan.FromHours(24);

    // Klinik o gün ve saatte açık değilse hata metni, uygunsa null.
    public static string? KlinikSaatHatasi(IEnumerable<KlinikCalismaSaati> gunSaatleri, DateTime baslangic, DateTime bitis)
    {
        const string mesaj = "Klinik bu saatte kapalı.";

        // Gece yarısını aşan randevu hiçbir çalışma saatine sığmaz.
        if (bitis.Date != baslangic.Date)
        {
            return mesaj;
        }

        var bas = TimeOnly.FromDateTime(baslangic);
        var bit = TimeOnly.FromDateTime(bitis);
        return gunSaatleri.Any(s => ZamanKurallari.AraliktaMi(bas, bit, s.Acilis, s.Kapanis)) ? null : mesaj;
    }

    // Hekimin müsaitlik bloklarından hiçbiri randevuyu tamamen içermiyorsa hata metni, uygunsa null.
    public static string? MusaitlikHatasi(IEnumerable<VeterinerMusaitlik> musaitlikler, DateTime baslangic, DateTime bitis)
    {
        var bloklar = musaitlikler.Where(m => m.Gun == baslangic.DayOfWeek).OrderBy(m => m.Baslangic).ToList();

        if (bitis.Date == baslangic.Date)
        {
            var bas = TimeOnly.FromDateTime(baslangic);
            var bit = TimeOnly.FromDateTime(bitis);
            if (bloklar.Any(m => ZamanKurallari.AraliktaMi(bas, bit, m.Baslangic, m.Bitis)))
            {
                return null;
            }
        }

        var aralik = bloklar.Count == 0
            ? "bu gün için tanımlı değil"
            : string.Join(", ", bloklar.Select(m => $"{m.Baslangic:HH:mm}–{m.Bitis:HH:mm}"));
        return $"Hekim bu saat aralığında müsait değil (müsaitlik: {aralik}).";
    }

    public static Randevu? CakisaniBul(IEnumerable<Randevu> randevular, DateTime baslangic, DateTime bitis) =>
        randevular.FirstOrDefault(r => ZamanKurallari.Cakisiyor(baslangic, bitis, r.Baslangic, r.Bitis));

    public static string Aralik(Randevu randevu) =>
        $"{randevu.Baslangic.ToString("HH:mm", CultureInfo.InvariantCulture)}–{randevu.Bitis.ToString("HH:mm", CultureInfo.InvariantCulture)}";
}
