namespace VetKlinik.Web.Models.Entities;

public class VeterinerMusaitlik
{
    public int Id { get; set; }
    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;
    public DayOfWeek Gun { get; set; }
    public TimeOnly Baslangic { get; set; }
    public TimeOnly Bitis { get; set; }
}
