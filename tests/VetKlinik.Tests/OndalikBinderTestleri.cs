using System.Globalization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.Primitives;
using VetKlinik.Web.Infrastructure;

namespace VetKlinik.Tests;

// M9: Türkçe ondalık yazımı (plane.md 7.4).
public class OndalikBinderTestleri
{
    private static async Task<DefaultModelBindingContext> BaglaAsync(string metin)
    {
        var form = new FormCollection(new Dictionary<string, StringValues> { ["Ucret"] = metin });
        var baglam = (DefaultModelBindingContext)DefaultModelBindingContext.CreateBindingContext(
            new ActionContext { HttpContext = new DefaultHttpContext() },
            new FormValueProvider(BindingSource.Form, form, new CultureInfo("tr-TR")),
            new EmptyModelMetadataProvider().GetMetadataForType(typeof(decimal?)),
            bindingInfo: null,
            modelName: "Ucret");

        await new OndalikModelBinder().BindModelAsync(baglam);
        return baglam;
    }

    [Theory]
    [InlineData("4,5", "4.5")]
    [InlineData("4.5", "4.5")]
    [InlineData("1250", "1250")]
    [InlineData("1250,50", "1250.50")]
    [InlineData(" 99.99 ", "99.99")]
    public async Task VirgulVeNokta_AyniSayiOlarakOkunur(string metin, string beklenen)
    {
        var baglam = await BaglaAsync(metin);

        Assert.Equal(decimal.Parse(beklenen, CultureInfo.InvariantCulture), baglam.Result.Model);
    }

    // "1.250" (binlik ayracı sanılarak yazılan) sessizce 1,25 olmamalı; kullanıcıya hata gösterilmeli.
    [Theory]
    [InlineData("1.250")]
    [InlineData("1,250")]
    [InlineData("1.250,50")]
    [InlineData("abc")]
    public async Task BinlikAyraciVeIkidenFazlaBasamak_Reddedilir(string metin)
    {
        var baglam = await BaglaAsync(metin);

        Assert.False(baglam.Result.IsModelSet);
        Assert.False(baglam.ModelState.IsValid);
    }
}
