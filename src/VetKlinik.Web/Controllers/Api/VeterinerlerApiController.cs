using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[Route("api/veterinerler")]
public class VeterinerlerApiController : ApiControllerBase
{
    private readonly IVeterinerService _veterinerler;

    public VeterinerlerApiController(IVeterinerService veterinerler)
    {
        _veterinerler = veterinerler;
    }

    /// <summary>Aktif hekimleri listeler. klinikId, uzmanlikId ve hizmetId filtreleri isteğe bağlıdır; birlikte verilirse hepsi uygulanır.</summary>
    [HttpGet]
    [EndpointSummary("Hekimleri filtrele")]
    [ProducesResponseType<List<VeterinerDto>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> Listele([FromQuery] int? klinikId, [FromQuery] int? uzmanlikId, [FromQuery] int? hizmetId) =>
        Ok(await _veterinerler.AktifleriAraAsync(klinikId, uzmanlikId, hizmetId));
}
