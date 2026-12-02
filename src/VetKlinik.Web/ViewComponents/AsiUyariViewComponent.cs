using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.ViewComponents;

// Navbar'daki aşı uyarı rozeti: üyenin geciken + 7 gün içinde yaklaşan aşı sayısı (E3).
public class AsiUyariViewComponent : ViewComponent
{
    private readonly IAsiService _asi;
    private readonly IKullaniciBaglamiSaglayici _baglam;

    public AsiUyariViewComponent(IAsiService asi, IKullaniciBaglamiSaglayici baglam)
    {
        _asi = asi;
        _baglam = baglam;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var ctx = await _baglam.GetirAsync();
        var uyarilar = ctx is null ? [] : await _asi.UyarilariGetirAsync(ctx);
        return View(uyarilar);
    }
}
