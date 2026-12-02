using VetKlinik.Web.Services;

namespace VetKlinik.Web.Infrastructure;

public static class FormDosyasiYardimcisi
{
    // Formdan gelen dosyayı servisin anlayacağı hale çevirir. Dosya seçilmediyse null.
    public static FotoGirdisi? FotoGirdisineCevir(this IFormFile? dosya) =>
        dosya is { Length: > 0 }
            ? new FotoGirdisi(dosya.FileName, dosya.ContentType, dosya.Length, dosya.OpenReadStream())
            : null;
}
