namespace VetKlinik.Web.Models.Entities;

// Bir günde satır yoksa klinik o gün kapalıdır.
public class KlinikCalismaSaati
{
    public int Id { get; set; }
    public int KlinikId { get; set; }
    public Klinik Klinik { get; set; } = null!;
    public DayOfWeek Gun { get; set; }
    public TimeOnly Acilis { get; set; }
    public TimeOnly Kapanis { get; set; }
}
