using VetKlinik.Web.Infrastructure;

namespace VetKlinik.Tests;

// M9: Identity UI'nin kullanmadığımız (İngilizce) hazır sayfaları kapalı olmalı.
public class IdentitySayfaTestleri
{
    [Theory]
    [InlineData("/Identity/Account/Login")]
    [InlineData("/Identity/Account/Register")]
    [InlineData("/Identity/Account/Logout")]
    [InlineData("/Identity/Account/AccessDenied")]
    [InlineData("/identity/account/login/")]
    [InlineData("/")]
    [InlineData("/Randevularim")]
    public void KullanilanSayfalar_Acik(string yol) => Assert.False(IdentitySayfaKisitlamasi.KapaliMi(yol));

    [Theory]
    [InlineData("/Identity/Account/ForgotPassword")]
    [InlineData("/Identity/Account/Manage")]
    [InlineData("/Identity/Account/Manage/DeletePersonalData")]
    [InlineData("/identity/account/manage/changepassword")]
    [InlineData("/Identity/Account/ResendEmailConfirmation")]
    [InlineData("/Identity/Account/Login/baska")]
    public void DigerHazirSayfalar_Kapali(string yol) => Assert.True(IdentitySayfaKisitlamasi.KapaliMi(yol));
}
