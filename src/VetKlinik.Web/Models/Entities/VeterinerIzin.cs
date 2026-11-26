namespace VetKlinik.Web.Models.Entities;

public class VeterinerIzin
{
    public int Id { get; set; }
    public int VeterinerId { get; set; }
    public Veteriner Veteriner { get; set; } = null!;
    public DateOnly Tarih { get; set; }
    public string? Aciklama { get; set; }
}
