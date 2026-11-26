namespace VetKlinik.Web.Models.Entities;

public class KlinikTatil
{
    public int Id { get; set; }
    public int KlinikId { get; set; }
    public Klinik Klinik { get; set; } = null!;
    public DateOnly Tarih { get; set; }
    public string? Aciklama { get; set; }
}
