namespace VetKlinik.Web.Models.Entities;

public class EvcilHayvan
{
    public int Id { get; set; }
    public string SahipId { get; set; } = "";
    public ApplicationUser Sahip { get; set; } = null!;
    public string Ad { get; set; } = "";
    public int TurId { get; set; }
    public Tur Tur { get; set; } = null!;
    public string Irk { get; set; } = "";
    public DateOnly DogumTarihi { get; set; }
    public decimal Kilo { get; set; }
    public string? FotoYolu { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<AsiKaydi> AsiKayitlari { get; set; } = new List<AsiKaydi>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
