using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[Route("api/hayvanlar")]
[Authorize]
public class HayvanlarApiController : ApiControllerBase
{
    private readonly IAsiService _asilar;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public HayvanlarApiController(IAsiService asilar, IKullaniciBaglamiSaglayici baglam)
    {
        _asilar = asilar;
        _baglam = baglam;
    }

    /// <summary>
    /// Hayvanın aşı takvimini döner: geçmiş, yaklaşan ve geciken aşılar.
    /// Üye sadece kendi hayvanını, hekim sadece hastalarını görür; yetkisi olmayan için 404 döner.
    /// </summary>
    [HttpGet("{id:int}/asilar")]
    [EndpointSummary("Hayvanın aşı takvimi")]
    [ProducesResponseType<AsiTakvimiDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Asilar(int id)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx is null)
        {
            return Unauthorized();
        }

        var sonuc = await _asilar.TakvimGetirAsync(id, ctx);
        if (!sonuc.Basarili)
        {
            return Hata(sonuc.HataTuru, sonuc.Mesaj);
        }

        var t = sonuc.Veri!;
        return Ok(new AsiTakvimiDto(
            t.Gecmis.Select(a => new AsiDto(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi)).ToList(),
            t.Yaklasan.Select(a => new YaklasanAsiDto(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi, a.YediGunIcinde)).ToList(),
            t.Geciken.Select(a => new AsiDto(a.Id, a.AsiAdi, a.YapildigiTarih, a.SonrakiDozTarihi)).ToList()));
    }
}
