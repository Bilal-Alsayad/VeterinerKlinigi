using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class LoginModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;

    public LoginModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager)
    {
        _signInManager = signInManager;
        _userManager = userManager;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "E-posta zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        public bool RememberMe { get; set; }
    }

    public void OnGet(string? returnUrl = null)
    {
        ReturnUrl = returnUrl ?? Url.Content("~/");
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        // Site dışı bir adres verilirse yok sayılır (açık yönlendirme olmaz, hata sayfası da çıkmaz).
        if (!Url.IsLocalUrl(returnUrl))
        {
            returnUrl = Url.Content("~/");
        }

        ReturnUrl = returnUrl;

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var sonuc = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);
        if (sonuc.Succeeded)
        {
            // Belirli bir sayfadan gelinmediyse herkes kendi paneline gider.
            if (returnUrl == Url.Content("~/"))
            {
                var kullanici = await _userManager.FindByEmailAsync(Input.Email);
                if (kullanici is not null)
                {
                    return await RolePanelineYonlendirAsync(kullanici);
                }
            }
            return LocalRedirect(returnUrl);
        }

        ModelState.AddModelError(string.Empty, "E-posta veya şifre hatalı.");
        return Page();
    }

    private async Task<IActionResult> RolePanelineYonlendirAsync(ApplicationUser kullanici)
    {
        if (await _userManager.IsInRoleAsync(kullanici, Roller.Admin))
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }
        if (await _userManager.IsInRoleAsync(kullanici, Roller.Veteriner))
        {
            return RedirectToAction("Index", "VeterinerPanel", new { area = "" });
        }
        return RedirectToAction("Index", "Panelim", new { area = "" });
    }
}
