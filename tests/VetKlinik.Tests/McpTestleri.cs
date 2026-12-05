using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Mcp;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// M8: MCP token servisi ve araçlar. SQLite in-memory.
// Not: asi_takvimi ve randevu_olustur hayvanı adıyla arar (AdlaBulAsync, ILike). Bu SQLite'ta çalışmadığı için
// o iki aracın ad arama kısmı PostgreSQL üzerinde elle denenir; burada ad aramasına girmeyen yollar test edilir.
public class McpTestleri : IDisposable
{
    private readonly TestOrtami _o = new();
    private readonly McpTokenService _tokenlar;

    public McpTestleri()
    {
        _tokenlar = new McpTokenService(_o.Db, _o.Saat);
    }

    public void Dispose() => _o.Dispose();

    // Giriş yapmış kullanıcıyı (ya da hiç kimseyi) taklit eder.
    private class SahteBaglam(KullaniciBaglami? ctx) : IKullaniciBaglamiSaglayici
    {
        public Task<KullaniciBaglami?> GetirAsync() => Task.FromResult(ctx);
    }

    private KlinikAraclari Araclar(KullaniciBaglami? ctx)
    {
        var asi = new AsiService(_o.Db, _o.Saat);
        var hayvanlar = new EvcilHayvanService(_o.Db, _o.Saat, new FotografService(Path.GetTempPath()), asi);
        return new KlinikAraclari(new SahteBaglam(ctx), hayvanlar, new KlinikService(_o.Db), new HizmetService(_o.Db), asi, _o.Servis);
    }

    // ---------- Token servisi ----------

    [Fact]
    public void Hashle_64HarfHexVeHerZamanAyni()
    {
        var ozet = McpTokenService.Hashle("vk_ornek");

        Assert.Equal(64, ozet.Length);
        Assert.Matches("^[0-9a-f]{64}$", ozet);
        Assert.Equal(ozet, McpTokenService.Hashle("vk_ornek"));
        Assert.NotEqual(ozet, McpTokenService.Hashle("vk_baska"));
    }

    [Fact]
    public async Task Olustur_TokenVkIleBaslar_VeritabaninaSadeceOzetYazilir()
    {
        var sonuc = await _tokenlar.OlusturAsync(_o.Uye1.Id, "VS Code");

        Assert.True(sonuc.Basarili, sonuc.Mesaj);
        var token = sonuc.Veri!.Token;
        Assert.StartsWith("vk_", token);

        var kayit = await _o.Db.McpTokenleri.SingleAsync();
        Assert.Equal(McpTokenService.Hashle(token), kayit.TokenHash);
        Assert.Equal(token[..8], kayit.Onek);
        Assert.DoesNotContain(token, kayit.TokenHash + kayit.Onek + kayit.Ad);
        Assert.False(kayit.IptalEdildi);
    }

    [Fact]
    public async Task Olustur_BosVeyaCokUzunAd_Reddedilir()
    {
        Assert.False((await _tokenlar.OlusturAsync(_o.Uye1.Id, "   ")).Basarili);
        Assert.False((await _tokenlar.OlusturAsync(_o.Uye1.Id, new string('a', 51))).Basarili);
        Assert.Empty(_o.Db.McpTokenleri);
    }

    [Fact]
    public async Task Dogrula_GecerliTokenSahibiniDonerVeSonKullanimiGunceller()
    {
        var token = (await _tokenlar.OlusturAsync(_o.Uye1.Id, "VS Code")).Veri!.Token;
        Assert.Null((await _o.Db.McpTokenleri.SingleAsync()).SonKullanimTarihi);

        var sahip = await _tokenlar.DogrulaAsync(token);

        Assert.NotNull(sahip);
        Assert.Equal(_o.Uye1.Id, sahip.UserId);
        Assert.Equal("Elif Yılmaz", sahip.AdSoyad);
        Assert.Equal(TestOrtami.SimdiVarsayilan, (await _o.Db.McpTokenleri.SingleAsync()).SonKullanimTarihi);
    }

    [Fact]
    public async Task Dogrula_RastgeleVeIptalEdilmisToken_Reddedilir()
    {
        var yeni = (await _tokenlar.OlusturAsync(_o.Uye1.Id, "VS Code")).Veri!;

        Assert.Null(await _tokenlar.DogrulaAsync("vk_rastgele"));

        Assert.True((await _tokenlar.IptalAsync(yeni.Id, _o.Uye1.Id)).Basarili);
        Assert.Null(await _tokenlar.DogrulaAsync(yeni.Token));
    }

    [Fact]
    public async Task Iptal_BaskasininTokeni_BulunamadiDonerVeTokenAktifKalir()
    {
        var yeni = (await _tokenlar.OlusturAsync(_o.Uye1.Id, "VS Code")).Veri!;

        var sonuc = await _tokenlar.IptalAsync(yeni.Id, _o.Uye2.Id);

        Assert.False(sonuc.Basarili);
        Assert.Equal(HataTuru.Bulunamadi, sonuc.HataTuru);
        Assert.NotNull(await _tokenlar.DogrulaAsync(yeni.Token));
    }

    [Fact]
    public async Task Listele_SadeceKendiTokenlariniGosterir()
    {
        await _tokenlar.OlusturAsync(_o.Uye1.Id, "A");
        await _tokenlar.OlusturAsync(_o.Uye2.Id, "B");

        var liste = await _tokenlar.ListeleAsync(_o.Uye1.Id);

        Assert.Equal("A", Assert.Single(liste).Ad);
    }

    // ---------- Araçlar ----------

    [Fact]
    public async Task Arac_GirisYoksa_GirisGerekliDoner()
    {
        var araclar = Araclar(null);

        Assert.Contains("giriş yapmalısınız", await araclar.HayvanlarimAsync());
        Assert.Contains("giriş yapmalısınız", await araclar.RandevularimAsync());
    }

    [Fact]
    public async Task Hayvanlarim_SadeceKendiHayvanlarini_Listeler()
    {
        var yanit = await Araclar(_o.Uye1Ctx).HayvanlarimAsync();

        Assert.Contains("Pamuk", yanit);
        Assert.DoesNotContain("Karabaş", yanit);
    }

    [Fact]
    public async Task HizmetleriListele_HizmetIdVeKlinikFiltresi()
    {
        var araclar = Araclar(_o.Uye1Ctx);

        var hepsi = await araclar.HizmetleriListeleAsync();
        Assert.Contains("Genel muayene", hepsi);
        Assert.Contains($"\"hizmetId\":{_o.Hizmet.Id}", hepsi);

        // Türkçe harflerde büyük/küçük fark etmez.
        Assert.Contains("Genel muayene", await araclar.HizmetleriListeleAsync("PATİ"));

        Assert.Contains("bulunamadı", await araclar.HizmetleriListeleAsync("Olmayan Klinik"));
    }

    [Fact]
    public async Task UygunSaatler_BozukTarih_AciklamaDoner_GecerliTarihSaatleriListeler()
    {
        var araclar = Araclar(_o.Uye1Ctx);

        Assert.Contains("yyyy-MM-dd", await araclar.UygunSaatlerAsync(_o.Hizmet.Id, "07.01.2030"));

        var yanit = await araclar.UygunSaatlerAsync(_o.Hizmet.Id, "2030-01-07");
        Assert.Contains($"\"veterinerId\":{_o.Hekim.Id}", yanit);
        Assert.Contains("\"09:00\"", yanit);
    }

    [Fact]
    public async Task RandevuOlustur_BozukTarihSaat_AciklamaDonerVeKayitYazilmaz()
    {
        var yanit = await Araclar(_o.Uye1Ctx)
            .RandevuOlusturAsync("Pamuk", _o.Hizmet.Id, _o.Hekim.Id, "2030-01-07T10:00");

        Assert.Contains("yyyy-MM-dd HH:mm", yanit);
        Assert.Empty(_o.Db.Randevular);
    }

    [Fact]
    public async Task Randevularim_SadeceKendiRandevulari_VeGecersizDurumAciklamasi()
    {
        _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);                          // Elif'in (Pamuk)
        _o.RandevuEkle(11, 0, RandevuDurumu.Bekliyor, hayvan: _o.Kopek2);       // Murat'ın (Karabaş)
        var araclar = Araclar(_o.Uye1Ctx);

        var yanit = await araclar.RandevularimAsync();
        Assert.Contains("Pamuk", yanit);
        Assert.DoesNotContain("Karabaş", yanit);

        Assert.Contains("Randevu bulunamadı", await araclar.RandevularimAsync("Onaylandi"));
        Assert.Contains("Bekliyor, Onaylandi", await araclar.RandevularimAsync("yanlis"));
    }

    [Fact]
    public async Task RandevuIptal_BaskasininRandevusu_BulunamadiDonerVeDurumDegismez()
    {
        var baskasininki = _o.RandevuEkle(11, 0, RandevuDurumu.Bekliyor, hayvan: _o.Kopek2);

        var yanit = await Araclar(_o.Uye1Ctx).RandevuIptalAsync(baskasininki.Id);

        Assert.Equal("Randevu bulunamadı.", yanit);
        Assert.Equal(RandevuDurumu.Bekliyor, (await _o.Db.Randevular.SingleAsync()).Durum);
    }

    [Fact]
    public async Task RandevuIptal_KendiRandevusu_IptalEdilir()
    {
        var randevu = _o.RandevuEkle(10, 0, RandevuDurumu.Bekliyor);

        var yanit = await Araclar(_o.Uye1Ctx).RandevuIptalAsync(randevu.Id);

        Assert.Contains("iptal edildi", yanit);
        Assert.Equal(RandevuDurumu.Iptal, (await _o.Db.Randevular.SingleAsync()).Durum);
    }
}
