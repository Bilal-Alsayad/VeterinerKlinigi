using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record HayvanGirdisi(string Ad, int TurId, string Irk, DateOnly DogumTarihi, decimal Kilo, bool IsActive = true);

// Düzenleme formunu doldurmak için: mevcut değerler ve mevcut fotoğraf.
public record HayvanDuzenleme(int Id, HayvanGirdisi Girdi, string? FotoYolu);

public record HayvanListeOgesi(int Id, string Ad, string TurAd, string Irk, string Yas, string? FotoYolu,
    string SahipAdSoyad, bool IsActive);

public record MuayeneOzeti(int RandevuId, DateTime Tarih, string HizmetAd, string HekimAdSoyad, string? Not);

// Hayvan sayfasının tüm verisi. Duzenleyebilir / AsiYonetebilir butonların görünmesini belirler.
public record HayvanDetayi(
    int Id, string Ad, string TurAd, string Irk, DateOnly DogumTarihi, string Yas, decimal Kilo, string? FotoYolu,
    bool IsActive, string SahipAdSoyad, bool Duzenleyebilir, bool AsiYonetebilir,
    AsiTakvimi Takvim, IReadOnlyList<MuayeneOzeti> Muayeneler);

public interface IEvcilHayvanService
{
    Task<List<HayvanListeOgesi>> ListeleAsync(KullaniciBaglami ctx);
    Task<IslemSonucu<HayvanDetayi>> DetayGetirAsync(int id, KullaniciBaglami ctx);
    Task<IslemSonucu<HayvanDuzenleme>> DuzenlemeGetirAsync(int id, KullaniciBaglami ctx);
    Task<IslemSonucu<int>> OlusturAsync(HayvanGirdisi girdi, FotoGirdisi? foto, KullaniciBaglami ctx);
    Task<IslemSonucu> GuncelleAsync(int id, HayvanGirdisi girdi, FotoGirdisi? foto, KullaniciBaglami ctx);
    Task<IslemSonucu> PasifeAlAsync(int id, KullaniciBaglami ctx);
}

public class EvcilHayvanService : IEvcilHayvanService
{
    private const int EnFazlaAktifHayvan = 20;
    private const int EnFazlaToplamHayvan = 50;

    private readonly AppDbContext _db;
    private readonly ISaat _saat;
    private readonly IFotografService _fotograf;
    private readonly IAsiService _asi;

    public EvcilHayvanService(AppDbContext db, ISaat saat, IFotografService fotograf, IAsiService asi)
    {
        _db = db;
        _saat = saat;
        _fotograf = fotograf;
        _asi = asi;
    }

    // Pasif hayvanlar sadece admin listesinde görünür (soft delete: E1).
    public async Task<List<HayvanListeOgesi>> ListeleAsync(KullaniciBaglami ctx)
    {
        var sorgu = _db.GorunurHayvanlar(ctx);
        if (!ctx.IsAdmin)
        {
            sorgu = sorgu.Where(h => h.IsActive);
        }

        var satirlar = await sorgu
            .AsNoTracking()
            .OrderBy(h => h.Ad)
            .Select(h => new
            {
                h.Id, h.Ad, TurAd = h.Tur.Ad, h.Irk, h.DogumTarihi, h.FotoYolu,
                SahipAd = h.Sahip.Ad, SahipSoyad = h.Sahip.Soyad, h.IsActive
            })
            .ToListAsync();

        var bugun = Bugun();
        return satirlar
            .Select(h => new HayvanListeOgesi(h.Id, h.Ad, h.TurAd, h.Irk, YasHesabi.Metin(h.DogumTarihi, bugun),
                h.FotoYolu, $"{h.SahipAd} {h.SahipSoyad}", h.IsActive))
            .ToList();
    }

    public async Task<IslemSonucu<HayvanDetayi>> DetayGetirAsync(int id, KullaniciBaglami ctx)
    {
        var h = await _db.GorunurHayvanlar(ctx)
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id, x.Ad, TurAd = x.Tur.Ad, x.Irk, x.DogumTarihi, x.Kilo, x.FotoYolu, x.IsActive, x.SahipId,
                SahipAd = x.Sahip.Ad, SahipSoyad = x.Sahip.Soyad
            })
            .FirstOrDefaultAsync();
        if (h is null)
        {
            return IslemSonucu<HayvanDetayi>.Hata(HataTuru.Bulunamadi, "Evcil hayvan bulunamadı.");
        }

        var takvim = await _asi.TakvimGetirAsync(id, ctx);
        if (!takvim.Basarili)
        {
            return IslemSonucu<HayvanDetayi>.Hata(takvim);
        }

        // Muayene geçmişi: hayvanın tamamlanmış randevuları, en yeniden eskiye.
        var muayeneSatirlari = await _db.Randevular
            .AsNoTracking()
            .Where(r => r.EvcilHayvanId == id && r.Durum == RandevuDurumu.Tamamlandi)
            .OrderByDescending(r => r.Baslangic)
            .Select(r => new
            {
                r.Id, r.Baslangic, HizmetAd = r.Hizmet.Ad, r.MuayeneNotu,
                HekimAd = r.Veteriner.User.Ad, HekimSoyad = r.Veteriner.User.Soyad
            })
            .ToListAsync();
        var muayeneler = muayeneSatirlari
            .Select(r => new MuayeneOzeti(r.Id, r.Baslangic, r.HizmetAd, $"{r.HekimAd} {r.HekimSoyad}", r.MuayeneNotu))
            .ToList();

        var detay = new HayvanDetayi(
            h.Id, h.Ad, h.TurAd, h.Irk, h.DogumTarihi, YasHesabi.Metin(h.DogumTarihi, Bugun()), h.Kilo, h.FotoYolu,
            h.IsActive, $"{h.SahipAd} {h.SahipSoyad}",
            Duzenleyebilir: ctx.IsAdmin || h.SahipId == ctx.UserId,
            AsiYonetebilir: ctx.IsAdmin || ctx.VeterinerId is not null,
            takvim.Veri!, muayeneler);
        return IslemSonucu<HayvanDetayi>.Basari(detay);
    }

    public async Task<IslemSonucu<HayvanDuzenleme>> DuzenlemeGetirAsync(int id, KullaniciBaglami ctx)
    {
        var sonuc = await DuzenlenebilirHayvanAsync(id, ctx);
        if (sonuc.hata is not null)
        {
            return IslemSonucu<HayvanDuzenleme>.Hata(sonuc.hata);
        }

        var h = sonuc.hayvan!;
        var girdi = new HayvanGirdisi(h.Ad, h.TurId, h.Irk, h.DogumTarihi, h.Kilo, h.IsActive);
        return IslemSonucu<HayvanDuzenleme>.Basari(new HayvanDuzenleme(h.Id, girdi, h.FotoYolu));
    }

    // Hayvanı sadece üye ekler ve sahibi kendisi olur. SahipId hiçbir zaman formdan gelmez.
    public async Task<IslemSonucu<int>> OlusturAsync(HayvanGirdisi girdi, FotoGirdisi? foto, KullaniciBaglami ctx)
    {
        if (ctx.IsAdmin || ctx.VeterinerId is not null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Yasak, "Evcil hayvanı sadece üyeler ekleyebilir.");
        }

        // Pasif kayıtlar da sayılır: fotoğrafları diskte kaldığı için ekle-sil ile disk doldurulamasın.
        var hayvanlari = _db.EvcilHayvanlar.Where(h => h.SahipId == ctx.UserId);
        if (await hayvanlari.CountAsync(h => h.IsActive) >= EnFazlaAktifHayvan)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, $"Hesabınıza en fazla {EnFazlaAktifHayvan} evcil hayvan ekleyebilirsiniz.");
        }

        if (await hayvanlari.CountAsync() >= EnFazlaToplamHayvan)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz,
                $"Pasif kayıtlarla birlikte en fazla {EnFazlaToplamHayvan} evcil hayvan kaydınız olabilir.");
        }

        var hata = await DogrulaAsync(girdi);
        if (hata is not null)
        {
            return IslemSonucu<int>.Hata(HataTuru.Gecersiz, hata);
        }

        var yeniFoto = await FotoKaydetAsync(foto);
        if (yeniFoto.Basarili is false)
        {
            return IslemSonucu<int>.Hata(yeniFoto);
        }

        var hayvan = new EvcilHayvan { SahipId = ctx.UserId, IsActive = true, FotoYolu = yeniFoto.Veri };
        Doldur(hayvan, girdi);
        try
        {
            _db.EvcilHayvanlar.Add(hayvan);
            await _db.SaveChangesAsync();
        }
        catch
        {
            _fotograf.Sil(yeniFoto.Veri); // kayıt başarısızsa yüklenen dosya yetim kalmasın
            throw;
        }

        return IslemSonucu<int>.Basari(hayvan.Id, "Evcil hayvan eklendi.");
    }

    public async Task<IslemSonucu> GuncelleAsync(int id, HayvanGirdisi girdi, FotoGirdisi? foto, KullaniciBaglami ctx)
    {
        var sonuc = await DuzenlenebilirHayvanAsync(id, ctx);
        if (sonuc.hata is not null)
        {
            return sonuc.hata;
        }

        var hata = await DogrulaAsync(girdi);
        if (hata is not null)
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, hata);
        }

        var yeniFoto = await FotoKaydetAsync(foto);
        if (yeniFoto.Basarili is false)
        {
            return IslemSonucu.Hata(yeniFoto.HataTuru ?? HataTuru.Gecersiz, yeniFoto.Mesaj);
        }

        var hayvan = sonuc.hayvan!;
        var eskiFoto = hayvan.FotoYolu;
        Doldur(hayvan, girdi);
        // Aktiflik sadece yönetici formunda var; üye düzenleme yaparak pasif hayvanı geri açamaz.
        if (ctx.IsAdmin)
        {
            hayvan.IsActive = girdi.IsActive;
        }

        if (yeniFoto.Veri is not null)
        {
            hayvan.FotoYolu = yeniFoto.Veri;
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch
        {
            _fotograf.Sil(yeniFoto.Veri);
            throw;
        }

        // Fotoğraf değiştiyse eskisi diskten silinir.
        if (yeniFoto.Veri is not null)
        {
            _fotograf.Sil(eskiFoto);
        }

        return IslemSonucu.Basari("Evcil hayvan güncellendi.");
    }

    // Hayvan silinmez, pasife alınır (geçmiş randevu ve aşı kayıtları kalsın).
    public async Task<IslemSonucu> PasifeAlAsync(int id, KullaniciBaglami ctx)
    {
        var sonuc = await DuzenlenebilirHayvanAsync(id, ctx);
        if (sonuc.hata is not null)
        {
            return sonuc.hata;
        }

        sonuc.hayvan!.IsActive = false;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Evcil hayvan pasife alındı.");
    }

    private DateOnly Bugun() => DateOnly.FromDateTime(_saat.Simdi);

    // Görünür değilse Bulunamadi (404); görünür ama sahibi/admin değilse (örn. hekim) Yasak (403).
    private async Task<(EvcilHayvan? hayvan, IslemSonucu? hata)> DuzenlenebilirHayvanAsync(int id, KullaniciBaglami ctx)
    {
        var hayvan = await _db.GorunurHayvanlar(ctx).FirstOrDefaultAsync(h => h.Id == id);
        if (hayvan is null)
        {
            return (null, IslemSonucu.Hata(HataTuru.Bulunamadi, "Evcil hayvan bulunamadı."));
        }

        if (!ctx.IsAdmin && hayvan.SahipId != ctx.UserId)
        {
            return (null, IslemSonucu.Hata(HataTuru.Yasak, "Bu evcil hayvanı düzenleme yetkiniz yok."));
        }

        return (hayvan, null);
    }

    private async Task<IslemSonucu<string?>> FotoKaydetAsync(FotoGirdisi? foto)
    {
        if (foto is null)
        {
            return IslemSonucu<string?>.Basari(null);
        }

        var sonuc = await _fotograf.KaydetAsync(foto);
        return sonuc.Basarili
            ? IslemSonucu<string?>.Basari(sonuc.Veri)
            : IslemSonucu<string?>.Hata(sonuc.HataTuru ?? HataTuru.Gecersiz, sonuc.Mesaj);
    }

    private async Task<string?> DogrulaAsync(HayvanGirdisi girdi)
    {
        if (string.IsNullOrWhiteSpace(girdi.Ad) || girdi.Ad.Trim().Length > 50)
        {
            return "Ad zorunludur ve en fazla 50 karakter olabilir.";
        }

        if (string.IsNullOrWhiteSpace(girdi.Irk) || girdi.Irk.Trim().Length > 50)
        {
            return "Irk zorunludur ve en fazla 50 karakter olabilir.";
        }

        if (girdi.DogumTarihi > Bugun())
        {
            return "Doğum tarihi bugünden sonra olamaz.";
        }

        if (girdi.Kilo is < 0.01m or > 999.99m)
        {
            return "Kilo 0,01 ile 999,99 arasında olmalı.";
        }

        if (!await _db.Turler.AnyAsync(t => t.Id == girdi.TurId))
        {
            return "Seçilen tür bulunamadı.";
        }

        return null;
    }

    private static void Doldur(EvcilHayvan hayvan, HayvanGirdisi girdi)
    {
        hayvan.Ad = girdi.Ad.Trim();
        hayvan.TurId = girdi.TurId;
        hayvan.Irk = girdi.Irk.Trim();
        hayvan.DogumTarihi = girdi.DogumTarihi;
        hayvan.Kilo = girdi.Kilo;
    }
}

// "3 yaş 2 ay" gibi yaş yazısı.
public static class YasHesabi
{
    public static string Metin(DateOnly dogum, DateOnly bugun)
    {
        var ay = (bugun.Year - dogum.Year) * 12 + bugun.Month - dogum.Month;
        if (bugun.Day < dogum.Day)
        {
            ay--;
        }

        ay = Math.Max(ay, 0);
        var yil = ay / 12;
        var kalanAy = ay % 12;

        if (yil > 0 && kalanAy > 0)
        {
            return $"{yil} yaş {kalanAy} ay";
        }

        if (yil > 0)
        {
            return $"{yil} yaş";
        }

        return kalanAy > 0 ? $"{kalanAy} ay" : "1 aydan küçük";
    }
}
