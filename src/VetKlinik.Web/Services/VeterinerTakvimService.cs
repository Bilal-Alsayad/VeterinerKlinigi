using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public interface IVeterinerTakvimService
{
    Task<IslemSonucu<List<VeterinerMusaitlik>>> MusaitlikListeleAsync(int veterinerId, KullaniciBaglami ctx);
    Task<IslemSonucu> MusaitlikEkleAsync(int veterinerId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis, KullaniciBaglami ctx);
    Task<IslemSonucu> MusaitlikGuncelleAsync(int veterinerId, int musaitlikId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis, KullaniciBaglami ctx);
    Task<IslemSonucu> MusaitlikSilAsync(int veterinerId, int musaitlikId, KullaniciBaglami ctx);
    Task<IslemSonucu<List<VeterinerIzin>>> IzinListeleAsync(int veterinerId, KullaniciBaglami ctx);
    Task<IslemSonucu> IzinEkleAsync(int veterinerId, DateOnly tarih, string? aciklama, KullaniciBaglami ctx);
    Task<IslemSonucu> IzinGuncelleAsync(int veterinerId, int izinId, DateOnly tarih, string? aciklama, KullaniciBaglami ctx);
    Task<IslemSonucu> IzinSilAsync(int veterinerId, int izinId, KullaniciBaglami ctx);
}

// Hekimin müsaitlik blokları ve izin günleri. Admin hepsini yönetir, hekim sadece kendisininkini.
// Başkasının kaydı için Bulunamadi döner (varlığını belli etmeyiz).
public class VeterinerTakvimService : IVeterinerTakvimService
{
    private readonly AppDbContext _db;

    public VeterinerTakvimService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<IslemSonucu<List<VeterinerMusaitlik>>> MusaitlikListeleAsync(int veterinerId, KullaniciBaglami ctx)
    {
        if (!await GorunurMuAsync(veterinerId, ctx))
        {
            return IslemSonucu<List<VeterinerMusaitlik>>.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var liste = await _db.VeterinerMusaitlikleri
            .AsNoTracking()
            .Where(m => m.VeterinerId == veterinerId)
            .ToListAsync();

        // TimeOnly sıralaması sağlayıcıya göre değişebildiği için bellekte sıralıyoruz.
        var sirali = liste
            .OrderBy(m => Array.IndexOf(ZamanKurallari.HaftaSirasi, m.Gun))
            .ThenBy(m => m.Baslangic)
            .ToList();
        return IslemSonucu<List<VeterinerMusaitlik>>.Basari(sirali);
    }

    public async Task<IslemSonucu> MusaitlikEkleAsync(int veterinerId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis, KullaniciBaglami ctx)
    {
        var veteriner = await GorunurHekimAsync(veterinerId, ctx);
        if (veteriner is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var hata = await BlokHatasiAsync(veteriner, gun, baslangic, bitis, haricBlokId: null);
        if (hata is not null)
        {
            return hata;
        }

        _db.VeterinerMusaitlikleri.Add(new VeterinerMusaitlik
        {
            VeterinerId = veterinerId,
            Gun = gun,
            Baslangic = baslangic,
            Bitis = bitis
        });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Müsaitlik eklendi.");
    }

    public async Task<IslemSonucu> MusaitlikGuncelleAsync(int veterinerId, int musaitlikId, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis, KullaniciBaglami ctx)
    {
        var veteriner = await GorunurHekimAsync(veterinerId, ctx);
        if (veteriner is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        // Blok bu hekime ait değilse 404.
        var blok = await _db.VeterinerMusaitlikleri.FirstOrDefaultAsync(m => m.Id == musaitlikId && m.VeterinerId == veterinerId);
        if (blok is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Müsaitlik kaydı bulunamadı.");
        }

        var hata = await BlokHatasiAsync(veteriner, gun, baslangic, bitis, haricBlokId: musaitlikId);
        if (hata is not null)
        {
            return hata;
        }

        blok.Gun = gun;
        blok.Baslangic = baslangic;
        blok.Bitis = bitis;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Müsaitlik güncellendi.");
    }

    // Ekleme ve güncelleme aynı kuralları kullanır. haricBlokId: güncellenen blok kendisiyle çakışmış sayılmaz.
    private async Task<IslemSonucu?> BlokHatasiAsync(Veteriner veteriner, DayOfWeek gun, TimeOnly baslangic, TimeOnly bitis, int? haricBlokId)
    {
        if (bitis <= baslangic)
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, "Bitiş saati başlangıç saatinden sonra olmalı.");
        }

        // Müsaitlik, klinik o günkü çalışma saatlerinin içinde kalmalı.
        var klinikSaati = await _db.KlinikCalismaSaatleri
            .FirstOrDefaultAsync(s => s.KlinikId == veteriner.KlinikId && s.Gun == gun);
        if (klinikSaati is null)
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz, $"Klinik {ZamanKurallari.GunAdi(gun)} günü kapalı.");
        }

        if (!ZamanKurallari.AraliktaMi(baslangic, bitis, klinikSaati.Acilis, klinikSaati.Kapanis))
        {
            return IslemSonucu.Hata(HataTuru.Gecersiz,
                $"Müsaitlik klinik çalışma saatleri içinde olmalı ({klinikSaati.Acilis:HH\\:mm}–{klinikSaati.Kapanis:HH\\:mm}).");
        }

        // Aynı hekimin aynı gündeki blokları çakışmamalı.
        var gununBloklari = await _db.VeterinerMusaitlikleri
            .Where(m => m.VeterinerId == veteriner.Id && m.Gun == gun && m.Id != haricBlokId)
            .ToListAsync();
        var cakisan = gununBloklari.FirstOrDefault(m => baslangic < m.Bitis && m.Baslangic < bitis);
        return cakisan is null
            ? null
            : IslemSonucu.Hata(HataTuru.Cakisma,
                $"Bu aralık mevcut {cakisan.Baslangic:HH\\:mm}–{cakisan.Bitis:HH\\:mm} bloğu ile çakışıyor.");
    }

    public async Task<IslemSonucu> MusaitlikSilAsync(int veterinerId, int musaitlikId, KullaniciBaglami ctx)
    {
        if (!await GorunurMuAsync(veterinerId, ctx))
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var blok = await _db.VeterinerMusaitlikleri.FirstOrDefaultAsync(m => m.Id == musaitlikId && m.VeterinerId == veterinerId);
        if (blok is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Müsaitlik kaydı bulunamadı.");
        }

        _db.VeterinerMusaitlikleri.Remove(blok);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Müsaitlik silindi.");
    }

    public async Task<IslemSonucu<List<VeterinerIzin>>> IzinListeleAsync(int veterinerId, KullaniciBaglami ctx)
    {
        if (!await GorunurMuAsync(veterinerId, ctx))
        {
            return IslemSonucu<List<VeterinerIzin>>.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var liste = await _db.VeterinerIzinleri
            .AsNoTracking()
            .Where(i => i.VeterinerId == veterinerId)
            .OrderByDescending(i => i.Tarih)
            .ToListAsync();
        return IslemSonucu<List<VeterinerIzin>>.Basari(liste);
    }

    public async Task<IslemSonucu> IzinEkleAsync(int veterinerId, DateOnly tarih, string? aciklama, KullaniciBaglami ctx)
    {
        if (!await GorunurMuAsync(veterinerId, ctx))
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        if (await _db.VeterinerIzinleri.AnyAsync(i => i.VeterinerId == veterinerId && i.Tarih == tarih))
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu tarih için zaten izin tanımlı.");
        }

        _db.VeterinerIzinleri.Add(new VeterinerIzin
        {
            VeterinerId = veterinerId,
            Tarih = tarih,
            Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim()
        });
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("İzin günü eklendi.");
    }

    public async Task<IslemSonucu> IzinGuncelleAsync(int veterinerId, int izinId, DateOnly tarih, string? aciklama, KullaniciBaglami ctx)
    {
        if (!await GorunurMuAsync(veterinerId, ctx))
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var izin = await _db.VeterinerIzinleri.FirstOrDefaultAsync(i => i.Id == izinId && i.VeterinerId == veterinerId);
        if (izin is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "İzin kaydı bulunamadı.");
        }

        if (await _db.VeterinerIzinleri.AnyAsync(i => i.VeterinerId == veterinerId && i.Tarih == tarih && i.Id != izinId))
        {
            return IslemSonucu.Hata(HataTuru.Cakisma, "Bu tarih için zaten izin tanımlı.");
        }

        izin.Tarih = tarih;
        izin.Aciklama = string.IsNullOrWhiteSpace(aciklama) ? null : aciklama.Trim();
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("İzin günü güncellendi.");
    }

    public async Task<IslemSonucu> IzinSilAsync(int veterinerId, int izinId, KullaniciBaglami ctx)
    {
        if (!await GorunurMuAsync(veterinerId, ctx))
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Hekim bulunamadı.");
        }

        var izin = await _db.VeterinerIzinleri.FirstOrDefaultAsync(i => i.Id == izinId && i.VeterinerId == veterinerId);
        if (izin is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "İzin kaydı bulunamadı.");
        }

        _db.VeterinerIzinleri.Remove(izin);
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("İzin günü silindi.");
    }

    // Admin her hekimi, hekim sadece kendisini görür; üye hiçbirini.
    private async Task<Veteriner?> GorunurHekimAsync(int veterinerId, KullaniciBaglami ctx)
    {
        if (!ctx.IsAdmin && ctx.VeterinerId != veterinerId)
        {
            return null;
        }

        return await _db.Veterinerler.FirstOrDefaultAsync(v => v.Id == veterinerId);
    }

    private async Task<bool> GorunurMuAsync(int veterinerId, KullaniciBaglami ctx) =>
        await GorunurHekimAsync(veterinerId, ctx) is not null;
}
