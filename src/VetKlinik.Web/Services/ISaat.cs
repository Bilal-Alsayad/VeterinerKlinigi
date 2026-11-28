namespace VetKlinik.Web.Services;

// Zamanı servise dışarıdan vermek için: testlerde sahte saat kullanılır, "gelecekte mi" ve "24 saat" kuralları test edilebilir.
public interface ISaat
{
    // Klinikteki yerel saat
    DateTime Simdi { get; }

    DateTime UtcSimdi { get; }
}

public class SistemSaati : ISaat
{
    public DateTime Simdi => DateTime.Now;

    public DateTime UtcSimdi => DateTime.UtcNow;
}
