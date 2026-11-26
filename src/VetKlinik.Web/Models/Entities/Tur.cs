namespace VetKlinik.Web.Models.Entities;

public class Tur
{
    public int Id { get; set; }
    public string Ad { get; set; } = "";

    // Doluysa bu türdeki hayvan için sadece bu uzmanlığa sahip hekim seçilebilir.
    public int? GerekliUzmanlikId { get; set; }
    public Uzmanlik? GerekliUzmanlik { get; set; }

    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>();
}
