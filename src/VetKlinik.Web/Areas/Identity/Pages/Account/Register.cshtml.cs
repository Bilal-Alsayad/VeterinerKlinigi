using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Areas.Identity.Pages.Account;

[AllowAnonymous]
[EnableRateLimiting(HizSiniri.Kayit)]
public class RegisterModel : PageModel
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;

    public RegisterModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
    {
        _userManager = userManager;
        _signInManager = signInManager;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ad zorunludur.")]
        [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
        public string Ad { get; set; } = "";

        [Required(ErrorMessage = "Soyad zorunludur.")]
        [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
        public string Soyad { get; set; } = "";

        [Required(ErrorMessage = "E-posta zorunludur.")]
        [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
        public string Email { get; set; } = "";

        [Required(ErrorMessage = "Şifre zorunludur.")]
        [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az {2}, en fazla {1} karakter olmalıdır.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";

        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Şifreler aynı değil.")]
        public string ConfirmPassword { get; set; } = "";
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

        var kullanici = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            Ad = Input.Ad.Trim(),
            Soyad = Input.Soyad.Trim()
        };

        var sonuc = await _userManager.CreateAsync(kullanici, Input.Password);
        if (!sonuc.Succeeded)
        {
            // "Bu e-posta kayıtlı" demiyoruz; aynı e-posta için gelen iki hata da tek genel mesaj olur.
            var mesajlar = sonuc.Errors
                .Select(h => h.Code is nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.DuplicateUserName)
                    ? "Bu bilgilerle kayıt oluşturulamadı. Daha önce kayıt olduysanız giriş yapın."
                    : h.Description)
                .Distinct();
            foreach (var mesaj in mesajlar)
            {
                ModelState.AddModelError(string.Empty, mesaj);
            }

            return Page();
        }

        // Kendi kendine kayıt olan herkes sadece "Uye" olur; rol seçimi yok.
        await _userManager.AddToRoleAsync(kullanici, Roller.Uye);

        await _signInManager.SignInAsync(kullanici, isPersistent: false);
        // Yeni üye, belirli bir sayfadan gelmediyse doğrudan kendi paneline gider.
        return returnUrl == Url.Content("~/")
            ? RedirectToAction("Index", "Panelim", new { area = "" })
            : LocalRedirect(returnUrl);
    }
}
