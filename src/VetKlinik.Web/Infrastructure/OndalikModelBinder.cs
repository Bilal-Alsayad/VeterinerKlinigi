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

        if (decimal.TryParse(metin.Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var sayi))
        {
            bindingContext.Result = ModelBindingResult.Success(sayi);
        }
        else
        {
            bindingContext.ModelState.TryAddModelError(bindingContext.ModelName, "Geçerli bir sayı girin.");
        }

        return Task.CompletedTask;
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
