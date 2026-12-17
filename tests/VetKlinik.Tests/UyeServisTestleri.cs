using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using VetKlinik.Web.Areas.Admin.Controllers;
using VetKlinik.Web.Models;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Tests;

// Yöneticinin üye sayfası: üyelerin bilgileri ve hayvanları.
public class UyeServisTestleri : IDisposable
{
    private readonly TestOrtami _o = new();

    public void Dispose() => _o.Dispose();

    // Okuma metotları UserManager ve fotoğraf servisi kullanmaz; düzenleme ve silme UyeYonetimTestleri içinde.
    private UyeService Uyeler => new(_o.Db, _o.Saat, null!, null!);

    // Uye1 ve Uye2 üye, hekimin hesabı veteriner rolünde.
    private void RolleriVer()
    {
        var uye = new IdentityRole(Roller.Uye);
        var veteriner = new IdentityRole(Roller.Veteriner);
        _o.Db.Roles.AddRange(uye, veteriner);
        _o.Db.UserRoles.AddRange(
            new IdentityUserRole<string> { UserId = _o.Uye1.Id, RoleId = uye.Id },
            new IdentityUserRole<string> { UserId = _o.Uye2.Id, RoleId = uye.Id },
            new IdentityUserRole<string> { UserId = _o.Hekim.UserId, RoleId = veteriner.Id });
        _o.Db.SaveChanges();
    }

    [Fact]
    public async Task Listele_SadeceUyeleriKendiHayvanlariylaGetirir()
    {
        RolleriVer();
        _o.Db.EvcilHayvanlar.Add(new EvcilHayvan
        {
            Sahip = _o.Uye1, Ad = "Boncuk", Tur = _o.Kopek, Irk = "Kaniş",
            DogumTarihi = new DateOnly(2029, 1, 4), Kilo = 5m, IsActive = false
        });
        await _o.Db.SaveChangesAsync();

        var liste = await Uyeler.ListeleAsync();

        Assert.Equal(["Elif Yılmaz", "Murat Çelik"], liste.Select(u => u.AdSoyad).ToArray()); // hekim listede yok
        Assert.Equal("uye1@test.com", liste[0].Email);

        // Pasif hayvan da görünür ama pasif olarak işaretlidir.
        Assert.Equal(["Boncuk", "Pamuk"], liste[0].Hayvanlar.Select(h => h.Ad).ToArray());
        Assert.False(liste[0].Hayvanlar[0].IsActive);
        Assert.Equal("1 yaş", liste[0].Hayvanlar[0].Yas);
        Assert.Equal(["Karabaş"], liste[1].Hayvanlar.Select(h => h.Ad).ToArray());
    }

    [Fact]
    public async Task Getir_HayvaniOlmayanUyeyiDeGetirir_UyeOlmayaniGetirmez()
    {
        RolleriVer();
        _o.Db.EvcilHayvanlar.Remove(_o.Kopek2);
        await _o.Db.SaveChangesAsync();

        var uye = await Uyeler.GetirAsync(_o.Uye2.Id);
        Assert.Equal("Murat Çelik", uye!.AdSoyad);
        Assert.Empty(uye.Hayvanlar);

        Assert.Null(await Uyeler.GetirAsync(_o.Hekim.UserId)); // veteriner hesabı üye değil
        Assert.Null(await Uyeler.GetirAsync("yok"));
    }

    [Fact]
    public void UyeSayfasi_SadeceYoneticiyeAcik()
    {
        var yetki = typeof(UyelerController).GetCustomAttribute<AuthorizeAttribute>(inherit: true);
        Assert.Equal(Roller.Admin, yetki!.Roles);
    }
}
