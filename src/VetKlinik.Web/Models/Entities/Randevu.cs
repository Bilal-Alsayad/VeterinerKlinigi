namespace VetKlinik.Web.Models.Entities;

public class Randevu
{
    public int Id { get; set; }
    public int EvcilHayvanId { get; set; }
    public EvcilHayvan EvcilHayvan { get; set; } = null!;
    public int HizmetId { get; set; }
    public Hizmet Hizmet { get; set; } = null!;
    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;

    // Klinikteki yerel saat (saat dilimi dönüşümü yok).
    public DateTime Baslangic { get; set; }
    public DateTime Bitis { get; set; }

    // Randevu alındığı andaki süre ve ücret kopyası: hizmet sonradan değişse de bu randevu değişmez.
    public int SureDakika { get; set; }
    public decimal Ucret { get; set; }

    public RandevuDurumu Durum { get; set; } = RandevuDurumu.Bekliyor;
    public string? MuayeneNotu { get; set; }
    public string? RedNedeni { get; set; }

    // Durumu değiştiren kullanıcı ve zamanı (UTC).
    public string? IslemYapanKullaniciId { get; set; }
    public DateTime? IslemTarihi { get; set; }
    public DateTime OlusturmaTarihi { get; set; }
}
