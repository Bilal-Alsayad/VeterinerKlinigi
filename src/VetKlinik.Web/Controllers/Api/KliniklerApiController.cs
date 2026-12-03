using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[Route("api/klinikler")]
public class KliniklerApiController : ApiControllerBase
{
    private readonly IHizmetService _hizmetler;

    public KliniklerApiController(IHizmetService hizmetler)
    {
        _hizmetler = hizmetler;
    }

    /// <summary>Kliniğin aktif hizmetlerini (süre ve ücretiyle) listeler.</summary>
    [HttpGet("{id:int}/hizmetler")]
    [EndpointSummary("Kliniğin hizmetleri")]
    [ProducesResponseType<List<HizmetDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Hizmetler(int id)
    {
        var sonuc = await _hizmetler.KlinikHizmetleriAsync(id);
        return sonuc.Basarili ? Ok(sonuc.Veri) : Hata(sonuc.HataTuru, sonuc.Mesaj);
    }
}
