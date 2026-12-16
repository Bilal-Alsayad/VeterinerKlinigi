using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Infrastructure;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Models.ViewModels;

// Hayvan formu. SahipId ve IsActive gibi alanlar (üye için) formda yok: kullanıcı bunları gönderse bile kullanılmaz.
public class HayvanFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Tür seçimi zorunludur.")]
    [Display(Name = "Tür")]
    public int? TurId { get; set; }

    [Required(ErrorMessage = "Irk zorunludur.")]
    [StringLength(50, ErrorMessage = "Irk en fazla {1} karakter olabilir.")]
    public string Irk { get; set; } = "";

    [Required(ErrorMessage = "Doğum tarihi zorunludur.")]
    [GelecekTarihOlamaz(ErrorMessage = "Doğum tarihi bugünden sonra olamaz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Doğum tarihi")]
    public DateOnly? DogumTarihi { get; set; }

    [Required(ErrorMessage = "Kilo zorunludur.")]
    [Range(0.01, 999.99, ErrorMessage = "Kilo 0,01 ile 999,99 arasında olmalı.")]
    [Display(Name = "Kilo (kg)")]
    public decimal? Kilo { get; set; }

    [Display(Name = "Fotoğraf (isteğe bağlı)")]
    public IFormFile? Foto { get; set; }

    // Sadece düzenleme formunda (yönetici) gösterilir.
    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    // Sayfa gösterimi için (formdan gelmez)
    public string? MevcutFotoYolu { get; set; }
    public string Controller { get; set; } = "";
    public string GeriAction { get; set; } = "Index";
    public bool AktiflikGoster { get; set; }
    public List<SelectListItem> Turler { get; set; } = new();
}

// Üyenin "Hayvanlarım" sayfası: hayvanlar ve aşı uyarısı olanların uyarısı (anahtar: hayvan id).
public record HayvanlarimVM(List<HayvanListeOgesi> Hayvanlar, Dictionary<int, HayvanAsiUyarisi> Uyarilar);

public class AsiFormVM
{
    public int Id { get; set; }
    public int EvcilHayvanId { get; set; }
    public string HayvanAd { get; set; } = "";

    [Required(ErrorMessage = "Aşı adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Aşı adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Aşı adı")]
    public string AsiAdi { get; set; } = "";

    [Required(ErrorMessage = "Yapıldığı tarih zorunludur.")]
    [GelecekTarihOlamaz(ErrorMessage = "Yapıldığı tarih bugünden sonra olamaz.")]
    [DataType(DataType.Date)]
    [Display(Name = "Yapıldığı tarih")]
    public DateOnly? YapildigiTarih { get; set; }

    [DahaSonraOlmali(nameof(YapildigiTarih), "Sonraki doz tarihi yapıldığı tarihten sonra olmalı.")]
    [DataType(DataType.Date)]
    [Display(Name = "Sonraki doz tarihi (isteğe bağlı)")]
    public DateOnly? SonrakiDozTarihi { get; set; }
}
