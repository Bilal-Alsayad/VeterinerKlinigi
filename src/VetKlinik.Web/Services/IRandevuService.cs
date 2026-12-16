using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

// Randevu isteği: Baslangic klinikteki yerel saattir, bitiş hizmet süresinden hesaplanır.
public record RandevuTalebi(int EvcilHayvanId, int HizmetId, int VeterinerId, DateTime Baslangic);

public record RandevuFiltresi(
    RandevuDurumu? Durum = null,
    DateOnly? BaslangicTarihi = null,
    DateOnly? BitisTarihi = null,
    int? KlinikId = null,
    int? VeterinerId = null,
    int? EvcilHayvanId = null);

public record UygunHekim(
    int VeterinerId,
    string AdSoyad,
    string? Unvan,
    IReadOnlyList<string> Uzmanliklar,
    IReadOnlyList<string> Saatler,
    // Hekimin çalıştığı ama başka bir randevu yüzünden alınamayan saatler. Formda kırmızı ve seçilemez gösterilir.
    IReadOnlyList<string> DoluSaatler);

// Mesaj, liste boşsa nedenini (örn. "Klinik bu tarihte tatil."), hekimler varsa ama hiç boş saat yoksa bunu açıklar.
public record UygunSaatSonucu(string? Mesaj, IReadOnlyList<UygunHekim> Hekimler);

public interface IRandevuService
{
    // Bölüm 5.3: rezervasyon kontrolü; ilk hatada durur.
    Task<IslemSonucu> KontrolEtAsync(RandevuTalebi talep, KullaniciBaglami ctx, int? haricRandevuId = null);

    // Bölüm 5.4: kontrol + kayıt, serializable transaction içinde. Yeni randevu her zaman Bekliyor başlar.
    Task<IslemSonucu<Randevu>> OlusturAsync(RandevuTalebi talep, KullaniciBaglami ctx);

    Task<IslemSonucu<Randevu>> OnaylaAsync(int randevuId, KullaniciBaglami ctx);
    Task<IslemSonucu<Randevu>> ReddetAsync(int randevuId, string? neden, KullaniciBaglami ctx);
    Task<IslemSonucu<Randevu>> TamamlaAsync(int randevuId, string? not, KullaniciBaglami ctx);
    Task<IslemSonucu<Randevu>> MuayeneNotuKaydetAsync(int randevuId, string? not, KullaniciBaglami ctx);
    Task<IslemSonucu<Randevu>> IptalAsync(int randevuId, KullaniciBaglami ctx);

    // Sadece Admin
    Task<IslemSonucu<Randevu>> AdminGuncelleAsync(int randevuId, RandevuTalebi talep, KullaniciBaglami ctx);
    Task<IslemSonucu> AdminSilAsync(int randevuId, KullaniciBaglami ctx);

    Task<IslemSonucu<Randevu>> GetirAsync(int randevuId, KullaniciBaglami ctx);
    Task<IslemSonucu<IReadOnlyList<Randevu>>> ListeleAsync(RandevuFiltresi filtre, KullaniciBaglami ctx);

    // Arayüz butonları için: sunucunun kuralıyla aynı (İptal butonu sadece izin varsa görünür; sunucu yine de kontrol eder).
    bool IptalEdilebilirMi(Randevu randevu, KullaniciBaglami ctx);
    bool OnaylanabilirMi(Randevu randevu);
    bool TamamlanabilirMi(Randevu randevu);

    // Bölüm 5.5: rezervasyon sayfası, API ve MCP aynı fonksiyonu kullanır.
    Task<IslemSonucu<UygunSaatSonucu>> UygunSaatleriGetirAsync(
        int hizmetId, DateOnly tarih, KullaniciBaglami? ctx = null, int? evcilHayvanId = null);
}
