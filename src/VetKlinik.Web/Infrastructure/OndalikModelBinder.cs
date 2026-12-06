using System.Globalization;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace VetKlinik.Web.Infrastructure;

// Türkçe kullanıcı "4,5" yazar, bazıları "4.5". tr-TR kültüründe "4.5" binlik ayracı sayılıp 45 olurdu.
// Bu binder iki yazımı da ondalık sayı olarak kabul eder (binlik ayracı kullanmıyoruz).
public class OndalikModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var deger = bindingContext.ValueProvider.GetValue(bindingContext.ModelName);
        if (deger == ValueProviderResult.None)
        {
            return Task.CompletedTask;
        }

        bindingContext.ModelState.SetModelValue(bindingContext.ModelName, deger);
        var metin = deger.FirstValue?.Trim();

        if (string.IsNullOrEmpty(metin))
        {
            // Boş değer: nullable alan null kalır, zorunlu alanı [Required] yakalar.
            return Task.CompletedTask;
        }

        // En fazla 2 ondalık basamak (veritabanı da öyle). Böylece binlik ayracıyla yazılan "1.250" sessizce 1,25 olmaz.
        if (decimal.TryParse(metin.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var sayi)
            && OndalikBasamak(metin) <= 2)
        {
            bindingContext.Result = ModelBindingResult.Success(sayi);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName,
                "Geçerli bir sayı girin: en fazla 2 ondalık basamak, binlik ayracı olmadan (örn. 1250,50).");
        }

        return Task.CompletedTask;
    }

    // Ayraçtan sonra yazılan basamak sayısı ("1,250" -> 3).
    private static int OndalikBasamak(string metin)
    {
        var ayrac = metin.LastIndexOfAny([',', '.']);
        return ayrac < 0 ? 0 : metin.Length - ayrac - 1;
    }
}

public class OndalikModelBinderProvider : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext context)
    {
        var tip = context.Metadata.ModelType;
        return tip == typeof(decimal) || tip == typeof(decimal?) ? new OndalikModelBinder() : null;
    }
}
