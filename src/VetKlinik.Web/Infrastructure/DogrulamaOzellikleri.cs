using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.Web.Infrastructure;

// Doğum tarihi ve aşı tarihi gelecekte olamaz. Hem sunucuda hem (IClientModelValidator + dogrulama-tr.js) tarayıcıda çalışır.
[AttributeUsage(AttributeTargets.Property)]
public class GelecekTarihOlamazAttribute : ValidationAttribute, IClientModelValidator
{
    public GelecekTarihOlamazAttribute() : base("Tarih bugünden sonra olamaz.")
    {
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is DateOnly tarih && tarih > DateOnly.FromDateTime(DateTime.Today))
        {
            return new ValidationResult(ErrorMessageString);
        }

        return ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes["data-val"] = "true";
        context.Attributes["data-val-gelecektarih"] = ErrorMessageString;
    }
}

// "Bu tarih, öbür alandaki tarihten sonra olmalı" kuralı (örn. SonrakiDozTarihi > YapildigiTarih).
[AttributeUsage(AttributeTargets.Property)]
public class DahaSonraOlmaliAttribute : ValidationAttribute, IClientModelValidator
{
    private readonly string _digerAlan;

    public DahaSonraOlmaliAttribute(string digerAlan, string hataMesaji) : base(hataMesaji)
    {
        _digerAlan = digerAlan;
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        var diger = validationContext.ObjectType.GetProperty(_digerAlan)?.GetValue(validationContext.ObjectInstance);
        if (value is DateOnly bu && diger is DateOnly onceki && bu <= onceki)
        {
            return new ValidationResult(ErrorMessageString);
        }

        return ValidationResult.Success;
    }

    public void AddValidation(ClientModelValidationContext context)
    {
        context.Attributes["data-val"] = "true";
        context.Attributes["data-val-dahasonra"] = ErrorMessageString;
        context.Attributes["data-val-dahasonra-diger"] = _digerAlan;
    }
}
