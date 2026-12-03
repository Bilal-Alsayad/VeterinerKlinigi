using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// M7: API'nin kullandığı hekim filtresi ve JSON/DTO kuralları.
public class ApiKurallariTestleri : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    private VeterinerService Servis => new(_o.Db, userManager: null!);

    // İkinci klinikte uzmanlıklı bir hekim ve pasif bir hekim ekler.
    private (Veteriner Hekim2, Uzmanlik Uzmanlik) DigerVerileriEkle()
    {
        var uzmanlik = new Uzmanlik { Ad = "Egzotik hayvan" };
        var klinik2 = new Klinik { Ad = "Can Dostlar", Adres = "Adapazarı", Telefon = "0264 111 11 11" };
        var hizmet2 = new Hizmet { Klinik = klinik2, Ad = "Aşı", SureDakika = 15, Ucret = 200m };

        var hekim2 = new Veteriner { User = _o.YeniKullanici("hekim2@test.com", "Can", "Yıldız"), Klinik = klinik2 };
        hekim2.Uzmanliklar.Add(uzmanlik);
        hekim2.Hizmetler.Add(hizmet2);

        var pasif = new Veteriner { User = _o.YeniKullanici("pasif@test.com", "Pasif", "Hekim"), Klinik = klinik2, IsActive = false };
        pasif.Uzmanliklar.Add(uzmanlik);

        _o.Db.AddRange(uzmanlik, klinik2, hizmet2, hekim2, pasif);
        _o.Db.SaveChanges();
        return (hekim2, uzmanlik);
    }

    [Fact]
    public async Task HekimFiltresi_FiltreYoksa_SadeceAktifHekimlerGelir()
    {
        DigerVerileriEkle();

        var liste = await Servis.AktifleriAraAsync(null, null, null);

        Assert.Equal(2, liste.Count);
        Assert.DoesNotContain(liste, h => h.AdSoyad == "Pasif Hekim");
    }

    [Fact]
    public async Task HekimFiltresi_KlinikUzmanlikVeHizmet_BirlikteUygulanir()
    {
        var (hekim2, uzmanlik) = DigerVerileriEkle();

        var klinikte = await Servis.AktifleriAraAsync(_o.Klinik.Id, null, null);
        var uzmanlikla = await Servis.AktifleriAraAsync(null, uzmanlik.Id, null);
        var hizmetle = await Servis.AktifleriAraAsync(null, null, _o.Hizmet.Id);
        var celisen = await Servis.AktifleriAraAsync(_o.Klinik.Id, uzmanlik.Id, null);

        Assert.Equal([_o.Hekim.Id], klinikte.Select(h => h.Id));
        Assert.Equal([hekim2.Id], uzmanlikla.Select(h => h.Id));
        Assert.Equal([_o.Hekim.Id], hizmetle.Select(h => h.Id));
        Assert.Empty(celisen);
        Assert.Equal(["Egzotik hayvan"], uzmanlikla.Single().Uzmanliklar);
    }

    [Fact]
    public void RandevuDto_Zaman_YyyyMmDdTHHmmBicimindeOkunurVeYazilir()
    {
        var dto = JsonSerializer.Deserialize<RandevuOlusturDto>(
            """{"evcilHayvanId":1,"hizmetId":2,"veterinerId":3,"baslangic":"2030-01-07T10:30"}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        Assert.Equal(new DateTime(2030, 1, 7, 10, 30, 0), dto.Baslangic);

        var detay = new RandevuDetayDto(1, 1, "Pamuk", 2, "Muayene", 3, "Ayşe Kaya", 1, "Pati",
            dto.Baslangic, dto.Baslangic.AddMinutes(30), 30, 500m, RandevuDurumu.Bekliyor, null, null);
        var json = JsonSerializer.Serialize(detay, new JsonSerializerOptions(JsonSerializerDefaults.Web));

        Assert.Contains("\"baslangic\":\"2030-01-07T10:30\"", json);
        Assert.Contains("\"bitis\":\"2030-01-07T11:00\"", json);
    }

    [Fact]
    public void RandevuDto_BozukTarih_JsonExceptionFirlatir()
    {
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<RandevuOlusturDto>(
            """{"evcilHayvanId":1,"hizmetId":2,"veterinerId":3,"baslangic":"07.01.2030"}""",
            new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }

    [Fact]
    public void RandevuDto_SifirIdler_DogrulamadanGecmez()
    {
        // Parametre seviyesindeki [Range] kuralı MVC tarafından okunur; burada aynı kural property'den doğrulanır.
        var parametreler = typeof(RandevuOlusturDto).GetConstructors().Single().GetParameters();

        foreach (var ad in new[] { "EvcilHayvanId", "HizmetId", "VeterinerId" })
        {
            var range = parametreler.Single(p => p.Name == ad).GetCustomAttributes(typeof(RangeAttribute), false).Single();
            Assert.False(((RangeAttribute)range).IsValid(0));
            Assert.True(((RangeAttribute)range).IsValid(1));
        }
    }
}
