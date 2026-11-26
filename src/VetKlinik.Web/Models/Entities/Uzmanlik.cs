namespace VetKlinik.Web.Models.Entities;

public class Uzmanlik
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";

    public ICollection<Veteriner> Veterinerler { get; set; } = new List<Veteriner>();
    public ICollection<Tur> Turler { get; set; } = new List<Tur>();
}
