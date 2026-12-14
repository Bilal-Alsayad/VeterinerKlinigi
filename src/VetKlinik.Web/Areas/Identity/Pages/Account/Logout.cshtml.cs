using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Areas.Identity.Pages.Account;

// Çıkış sadece POST ile yapılır (antiforgery token zorunlu); GET sayfası onay ister.
[AllowAnonymous]
public class LogoutModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public LogoutModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        // Damga değişince daha önce verilmiş tüm çerezler geçersiz olur (kopyalanmış olan ve diğer cihazlar dahil).
        if (await _userManager.GetUserAsync(User) is { } kullanici)
        {
            await _userManager.UpdateSecurityStampAsync(kullanici);
        }

        await _signInManager.SignOutAsync();

        // Sadece site içi adrese döneriz.
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToPage();
    }
}
