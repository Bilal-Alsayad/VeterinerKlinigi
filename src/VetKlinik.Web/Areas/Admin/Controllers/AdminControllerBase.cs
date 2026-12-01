using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Controllers;
using VetKlinik.Web.Models;

namespace VetKlinik.Web.Areas.Admin.Controllers;

// Admin alanındaki her controller bundan türer: alan ve rol kısıtı tek yerde.
[Area("Admin")]
[Authorize(Roles = Roller.Admin)]
public abstract class AdminControllerBase : PanelControllerBase
{
}
