using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

// Hangi kullanıcı hangi kaydı görebilir? (plane.md bölüm 5.2)
// Filtre sorgunun içinde uygulanır; görünmeyen kayıt "yok" gibi davranır (404).
//   Uye:       sadece kendi hayvanları ve randevuları
//   Veteriner: reddedilmemiş ve iptal edilmemiş en az bir randevusu olan hayvanlar, kendi randevuları
//   Admin:     hepsi
internal static class Gorunurluk
{
    // Hekim yetkisi sadece hekim ve kliniği aktifken geçerlidir. Giriş, oturum ve yetki kontrolü bunu kullanır.
    public static IQueryable<Veteriner> CalisanHekimler(this AppDbContext db) =>
        db.Veterinerler.Where(v => v.IsActive && v.Klinik.IsActive);

    public static IQueryable<EvcilHayvan> GorunurHayvanlar(this AppDbContext db, KullaniciBaglami ctx)
    {
        IQueryable<EvcilHayvan> sorgu = db.EvcilHayvanlar;

        if (ctx.IsAdmin)
        {
            return sorgu;
        }

        if (ctx.VeterinerId is int veterinerId)
        {
            return sorgu.Where(h => h.Randevular.Any(r => r.VeterinerId == veterinerId
                && r.Durum != RandevuDurumu.Reddedildi && r.Durum != RandevuDurumu.Iptal));
        }

        return sorgu.Where(h => h.SahipId == ctx.UserId);
    }

    public static IQueryable<Randevu> GorunurRandevular(this AppDbContext db, KullaniciBaglami ctx)
    {
        IQueryable<Randevu> sorgu = db.Randevular;

        if (ctx.IsAdmin)
        {
            return sorgu;
        }

        if (ctx.VeterinerId is int veterinerId)
        {
            return sorgu.Where(r => r.VeterinerId == veterinerId);
        }

        return sorgu.Where(r => r.EvcilHayvan.SahipId == ctx.UserId);
    }
}
