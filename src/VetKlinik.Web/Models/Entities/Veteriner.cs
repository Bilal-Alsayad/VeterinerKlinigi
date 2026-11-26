namespace VetKlinik.Web.Models.Entities;

public class Veteriner
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;
    public int KlinikId { get; set; }
    public Klinik Klinik { get; set; } = null!;
    public string? Unvan { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Uzmanlik> Uzmanliklar { get; set; } = new List<Uzmanlik>();
    public ICollection<Hizmet> Hizmetler { get; set; } = new List<Hizmet>();
    public ICollection<VeterinerMusaitlik> Musaitlikler { get; set; } = new List<VeterinerMusaitlik>();
    public ICollection<VeterinerIzin> Izinler { get; set; } = new List<VeterinerIzin>();
    public ICollection<Randevu> Randevular { get; set; } = new List<Randevu>();
}
