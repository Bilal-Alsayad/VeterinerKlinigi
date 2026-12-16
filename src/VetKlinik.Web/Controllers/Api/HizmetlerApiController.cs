using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[Route("api/hizmetler")]
public class HizmetlerApiController : ApiControllerBase
{
    private readonly IRandevuService _randevular;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public HizmetlerApiController(IRandevuService randevular, IKullaniciBaglamiSaglayici baglam)
    {
        _randevular = randevular;
        _baglam = baglam;
    }

    /// <summary>
    /// Seçilen hizmet ve tarih için hekimlerin boş saatlerini (saatler) ve randevuyla dolmuş saatlerini (doluSaatler) döner.
    /// Rezervasyon sayfası ve MCP ile aynı fonksiyonu kullanır.
    /// evcilHayvanId verilirse giriş gerekir; hayvanın türü uzmanlık istiyorsa sadece uygun hekimler gelir.
    /// </summary>
    [HttpGet("{id:int}/uygun-hekimler")]
    [EndpointSummary("Uygun hekimler ve boş saatler")]
    [ProducesResponseType<UygunSaatlerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UygunHekimler(int id, [FromQuery] DateOnly? tarih, [FromQuery] int? evcilHayvanId)
    {
        if (tarih is null)
        {
            return Hata(HataTuru.Gecersiz, "Tarih zorunludur (yyyy-MM-dd).");
        }

        // Hayvan seçildiyse sahiplik kontrolü gerekir; bu da giriş yapılmış olmasını ister.
        var ctx = await _baglam.GetirAsync();
        if (evcilHayvanId is not null && ctx is null)
        {
            return Unauthorized();
        }

        var sonuc = await _randevular.UygunSaatleriGetirAsync(id, tarih.Value, ctx, evcilHayvanId);
        if (!sonuc.Basarili)
        {
            return Hata(sonuc.HataTuru, sonuc.Mesaj);
        }

        var dto = new UygunSaatlerDto(sonuc.Veri!.Mesaj, sonuc.Veri.Hekimler
            .Select(h => new UygunHekimDto(h.VeterinerId, h.AdSoyad, h.Unvan, h.Uzmanliklar, h.Saatler, h.DoluSaatler))
            .ToList());
        return Ok(dto);
    }
}
