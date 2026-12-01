using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Areas.Admin.Controllers;

public class DashboardController : AdminControllerBase
{
    private readonly IYonetimOzetiService _ozet;

    public DashboardController(IYonetimOzetiService ozet)
    {
        _ozet = ozet;
    }

    public async Task<IActionResult> Index() => View(await _ozet.GetirAsync());
}
