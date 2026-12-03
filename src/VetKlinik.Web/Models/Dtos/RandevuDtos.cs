namespace VetKlinik.Web.Models.Dtos;

// API'nin dışarı verdiği veriler. Entity asla doğrudan döndürülmez: e-posta, kullanıcı id gibi alanlar sızmasın.

public record HizmetDto(int Id, string Ad, string? Aciklama, int SureDakika, decimal Ucret);

public record UygunHekimDto(int VeterinerId, string AdSoyad, string? Unvan, IReadOnlyList<string> Uzmanliklar, IReadOnlyList<string> Saatler);

// Mesaj doluysa liste neden boş (örn. "Klinik bu tarihte tatil.").
public record UygunSaatlerDto(string? Mesaj, IReadOnlyList<UygunHekimDto> Hekimler);
