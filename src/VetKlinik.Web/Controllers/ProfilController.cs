using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.ViewModels;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers;

// Üyenin MCP tokenlarını yönettiği sayfa. Token sadece oluşturulduğu anda bir kez gösterilir.
[Authorize(Roles = Roller.Uye)]
public class ProfilController : PanelControllerBase
{
    private readonly IMcpTokenService _tokenlar;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public ProfilController(IMcpTokenService tokenlar, IKullaniciBaglamiSaglayici baglam)
    {
        _tokenlar = tokenlar;
        _baglam = baglam;
    }

    public async Task<IActionResult> McpTokenlari()
    {
        var ctx = (await _baglam.GetirAsync())!;
        return View(new McpTokenlariVM { Tokenlar = await _tokenlar.ListeleAsync(ctx.UserId) });
    }

    [HttpPost]
    public async Task<IActionResult> TokenOlustur([FromForm] string? ad)
    {
        var ctx = (await _baglam.GetirAsync())!;
        var sonuc = await _tokenlar.OlusturAsync(ctx.UserId, ad);

        // Yönlendirme yapılmaz: token sayfayı yenileyince ya da geri gidince tekrar görünmesin diye sadece bu yanıtta gösterilir.
        var vm = new McpTokenlariVM { Ad = ad };
        if (sonuc.Basarili)
        {
            vm.YeniToken = sonuc.Veri;
            vm.Ad = null;
        }
        else
        {
            ModelState.AddModelError(nameof(ad), sonuc.Mesaj);
        }

        vm.Tokenlar = await _tokenlar.ListeleAsync(ctx.UserId);
        return View(nameof(McpTokenlari), vm);
    }

    [HttpPost]
    public async Task<IActionResult> TokenIptal([FromRoute] int id)
    {
        var ctx = (await _baglam.GetirAsync())!;
        var sonuc = await _tokenlar.IptalAsync(id, ctx.UserId);
        return SonucYonlendir(sonuc, nameof(McpTokenlari));
    }
}
