using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[Route("api/raporlar")]
[Authorize(Roles = Roller.Admin)]
public class RaporlarApiController : ApiControllerBase
{
    private readonly IRaporService _raporlar;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public RaporlarApiController(IRaporService raporlar, IKullaniciBaglamiSaglayici baglam)
    {
        _raporlar = raporlar;
        _baglam = baglam;
    }

    /// <summary>
    /// Hizmet bazında randevu sayılarını ve ciroyu döner. Ciro sadece tamamlanan randevuların ücretinden hesaplanır.
    /// Tarihler (yyyy-MM-dd) ve klinikId isteğe bağlıdır. Sadece yönetici.
    /// </summary>
    [HttpGet("hizmetler")]
    [EndpointSummary("Hizmet raporu")]
    [ProducesResponseType<List<HizmetRaporuDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Hizmetler([FromQuery] DateOnly? baslangic, [FromQuery] DateOnly? bitis, [FromQuery] int? klinikId)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx is null)
        {
            return Unauthorized();
        }

        var sonuc = await _raporlar.HizmetRaporuAsync(baslangic, bitis, klinikId, ctx);
        if (!sonuc.Basarili)
        {
            return Hata(sonuc.HataTuru, sonuc.Mesaj);
        }

        return Ok(sonuc.Veri!.Select(s => new HizmetRaporuDto(
            s.HizmetId, s.HizmetAdi, s.KlinikAdi, s.Toplam, s.Bekliyor, s.Onaylandi, s.Reddedildi, s.Tamamlandi, s.Iptal, s.Ciro)).ToList());
    }
}
