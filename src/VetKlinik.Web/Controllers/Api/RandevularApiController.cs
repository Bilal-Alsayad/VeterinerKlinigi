using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Dtos;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

[Route("api/randevular")]
public class RandevularApiController : ApiControllerBase
{
    private readonly IRandevuService _randevular;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public RandevularApiController(IRandevuService randevular, IKullaniciBaglamiSaglayici baglam)
    {
        _randevular = randevular;
        _baglam = baglam;
    }

    /// <summary>
    /// Randevunun detayını döner. Randevu sahibi, kendi hekimi ve yönetici görebilir; başkası için 404 döner.
    /// </summary>
    [HttpGet("{id:int}")]
    [Authorize]
    [EndpointSummary("Randevu detayı")]
    [ProducesResponseType<RandevuDetayDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx is null)
        {
            return Unauthorized();
        }

        var sonuc = await _randevular.GetirAsync(id, ctx);
        return sonuc.Basarili ? Ok(Donustur(sonuc.Veri!)) : Hata(sonuc.HataTuru, sonuc.Mesaj);
    }

    /// <summary>
    /// Yeni randevu oluşturur (durum: Bekliyor). Sadece üyeler; hayvan üyeye ait olmalıdır.
    /// Başarılıysa 201 ve Location başlığı döner; saat doluysa ya da kurallara aykırıysa 409 { neden } döner.
    /// </summary>
    [HttpPost]
    [Authorize(Roles = Roller.Uye)]
    [EndpointSummary("Randevu oluştur")]
    [ProducesResponseType<RandevuDetayDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Olustur([FromBody] RandevuOlusturDto girdi)
    {
        var ctx = await _baglam.GetirAsync();
        if (ctx is null)
        {
            return Unauthorized();
        }

        var talep = new RandevuTalebi(girdi.EvcilHayvanId, girdi.HizmetId, girdi.VeterinerId, girdi.Baslangic);
        var sonuc = await _randevular.OlusturAsync(talep, ctx);
        if (!sonuc.Basarili)
        {
            return Hata(sonuc.HataTuru, sonuc.Mesaj);
        }

        // Yanıtta hayvan, hizmet ve hekim adları da olsun diye kayıt ilişkileriyle yeniden okunur.
        var detay = await _randevular.GetirAsync(sonuc.Veri!.Id, ctx);
        if (!detay.Basarili)
        {
            return Hata(detay.HataTuru, detay.Mesaj);
        }

        var dto = Donustur(detay.Veri!);
        return CreatedAtAction(nameof(GetById), new { id = dto.Id }, dto);
    }

    private static RandevuDetayDto Donustur(Randevu r) => new(
        r.Id, r.EvcilHayvanId, r.EvcilHayvan.Ad, r.HizmetId, r.Hizmet.Ad,
        r.VeterinerId, $"{r.Veteriner.User.Ad} {r.Veteriner.User.Soyad}", r.Hizmet.KlinikId, r.Hizmet.Klinik.Ad,
        r.Baslangic, r.Bitis, r.SureDakika, r.Ucret, r.Durum, r.RedNedeni, r.MuayeneNotu);
}
