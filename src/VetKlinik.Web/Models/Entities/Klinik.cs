namespace VetKlinik.Web.Models.Entities;

public class Klinik
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";
    public string Adres { get; set; } = "";
    public string Telefon { get; set; } = "";
    public bool IsActive { get; set; } = true;

    public ICollection<KlinikCalismaSaati> CalismaSaatleri { get; set; } = new List<KlinikCalismaSaati>();
    public ICollection<KlinikTatil> Tatiller { get; set; } = new List<KlinikTatil>();
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
}
