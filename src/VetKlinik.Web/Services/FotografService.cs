namespace VetKlinik.Web.Services;

// Yüklenen dosya bilgisi. IFormFile'a bağlı kalmasın diye (test edilebilir olsun) ayrı bir record.
public record FotoGirdisi(string DosyaAdi, string ContentType, long Uzunluk, Stream Icerik);

public interface IFotografService
{
    // Başarılıysa wwwroot'a göre göreli yolu döner (örn. "uploads/pets/<guid>.jpg").
    Task<IslemSonucu<string>> KaydetAsync(FotoGirdisi foto);

    // Eski fotoğrafı siler. Boş veya yanlış yol sessizce yok sayılır.
    void Sil(string? goreceliYol);
}

// Evcil hayvan fotoğrafları (E2): uzantı + content type + dosyanın ilk baytları (magic bytes) + 2 MB kontrolü.
public class FotografService : IFotografService
{
    public const long EnBuyukBoyut = 2 * 1024 * 1024;
    public const string HataMesaji = "Yalnızca JPG, PNG veya WEBP, en fazla 2 MB.";
    private const string GoreceliKlasor = "uploads/pets";

    // Uzantı -> kabul edilen content type'lar
    private static readonly Dictionary<string, string[]> Izinliler = new()
    {
        [".jpg"] = ["image/jpeg"],
        [".jpeg"] = ["image/jpeg"],
        [".png"] = ["image/png"],
        [".webp"] = ["image/webp"]
    };

    private readonly string _klasor;

    // webRootYolu: uygulamada wwwroot klasörü; testlerde geçici klasör.
    public FotografService(string webRootYolu)
    {
        _klasor = Path.Combine(webRootYolu, "uploads", "pets");
    }

    public async Task<IslemSonucu<string>> KaydetAsync(FotoGirdisi foto)
    {
        if (foto.Uzunluk <= 0 || foto.Uzunluk > EnBuyukBoyut)
        {
            return IslemSonucu<string>.Hata(HataTuru.Gecersiz, HataMesaji);
        }

        var uzanti = Path.GetExtension(foto.DosyaAdi).ToLowerInvariant();
        if (!Izinliler.TryGetValue(uzanti, out var contentTypelar) ||
            !contentTypelar.Contains(foto.ContentType, StringComparer.OrdinalIgnoreCase))
        {
            return IslemSonucu<string>.Hata(HataTuru.Gecersiz, HataMesaji);
        }

        // İçerik gerçekten bir resim mi? Uzantıyı değiştirilmiş .exe ilk baytlarından anlaşılır.
        var baslik = new byte[12];
        var okunan = await foto.Icerik.ReadAsync(baslik.AsMemory(0, baslik.Length));
        if (!BaslikUzantiyaUyuyor(baslik, okunan, uzanti))
        {
            return IslemSonucu<string>.Hata(HataTuru.Gecersiz, HataMesaji);
        }

        Directory.CreateDirectory(_klasor);
        var dosyaAdi = $"{Guid.NewGuid():N}{uzanti}";
        var tamYol = Path.Combine(_klasor, dosyaAdi);

        foto.Icerik.Position = 0;
        await using (var hedef = File.Create(tamYol))
        {
            await foto.Icerik.CopyToAsync(hedef);
        }

        return IslemSonucu<string>.Basari($"{GoreceliKlasor}/{dosyaAdi}");
    }

    public void Sil(string? goreceliYol)
    {
        if (string.IsNullOrWhiteSpace(goreceliYol))
        {
            return;
        }

        // Sadece bizim klasörümüzdeki dosya adı kullanılır; yol içinde ../ gibi şeyler işe yaramaz.
        var tamYol = Path.Combine(_klasor, Path.GetFileName(goreceliYol));
        if (File.Exists(tamYol))
        {
            File.Delete(tamYol);
        }
    }

    private static bool BaslikUzantiyaUyuyor(byte[] b, int uzunluk, string uzanti)
    {
        if (uzanti is ".jpg" or ".jpeg")
        {
            return uzunluk >= 3 && b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF;
        }

        if (uzanti == ".png")
        {
            byte[] png = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
            return uzunluk >= 8 && b.Take(8).SequenceEqual(png);
        }

        // WEBP: "RIFF" + 4 bayt boyut + "WEBP"
        return uzunluk >= 12 && b[0] == 'R' && b[1] == 'I' && b[2] == 'F' && b[3] == 'F'
            && b[8] == 'W' && b[9] == 'E' && b[10] == 'B' && b[11] == 'P';
    }
}
