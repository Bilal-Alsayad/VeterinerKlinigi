namespace VetKlinik.Web.Models.Entities;

public class Hizmet
{
    public int Id { get; set; }
    public int KlinikId { get; set; }
    public Klinik Klinik { get; set; } = null!;
    public string Ad { get; set; } = "";
    public string? Aciklama { get; set; }
    public int SureDakika { get; set; }
    public decimal Ucret { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
