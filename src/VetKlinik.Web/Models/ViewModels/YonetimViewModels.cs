using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace VetKlinik.Web.Models.ViewModels;

// Formlarda entity değil ViewModel kullanılır; böylece kullanıcı formdan istemediğimiz alanı gönderemez.

public class KlinikFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Klinik adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Klinik adı")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Adres zorunludur.")]
    [StringLength(250, ErrorMessage = "Adres en fazla {1} karakter olabilir.")]
    public string Adres { get; set; } = "";

    [Required(ErrorMessage = "Telefon zorunludur.")]
    [StringLength(20, ErrorMessage = "Telefon en fazla {1} karakter olabilir.")]
    [Phone(ErrorMessage = "Geçerli bir telefon numarası girin.")]
    public string Telefon { get; set; } = "";

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;
}

// Çalışma saatleri formundaki bir gün.
public class CalismaGunuVM : IValidatableObject
{
    public DayOfWeek Gun { get; set; }

    [Display(Name = "Kapalı")]
    public bool Kapali { get; set; }

    // Kapalı günde saat alanları boş bırakılabilir, bu yüzden nullable.
    [DataType(DataType.Time)]
    public TimeOnly? Acilis { get; set; } = new TimeOnly(9, 0);

    [DataType(DataType.Time)]
    public TimeOnly? Kapanis { get; set; } = new TimeOnly(18, 0);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Kapali)
        {
            yield break;
        }

        if (Acilis is null || Kapanis is null)
        {
            yield return new ValidationResult("Açılış ve kapanış saati zorunludur.", [nameof(Acilis), nameof(Kapanis)]);
        }
        else if (Kapanis <= Acilis)
        {
            yield return new ValidationResult("Kapanış saati açılış saatinden sonra olmalı.", [nameof(Kapanis)]);
        }
    }
}

public class CalismaSaatleriVM
{
    public int KlinikId { get; set; }
    public string KlinikAd { get; set; } = "";
    public List<CalismaGunuVM> Gunler { get; set; } = new();
}

public class TatilVM
{
    [Required(ErrorMessage = "Tarih zorunludur.")]
    [DataType(DataType.Date)]
    public DateOnly? Tarih { get; set; }

    [StringLength(200, ErrorMessage = "Açıklama en fazla {1} karakter olabilir.")]
    public string? Aciklama { get; set; }
}

public class HizmetFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    [Display(Name = "Klinik")]
    public int? KlinikId { get; set; }

    [Required(ErrorMessage = "Hizmet adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Hizmet adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Hizmet adı")]
    public string Ad { get; set; } = "";

    [StringLength(500, ErrorMessage = "Açıklama en fazla {1} karakter olabilir.")]
    [Display(Name = "Açıklama")]
    public string? Aciklama { get; set; }

    [Required(ErrorMessage = "Süre zorunludur.")]
    [Range(5, 480, ErrorMessage = "Süre 5 ile 480 dakika arasında olmalı.")]
    [Display(Name = "Süre (dakika)")]
    public int? SureDakika { get; set; }

    [Required(ErrorMessage = "Ücret zorunludur.")]
    [Range(0, 99999999, ErrorMessage = "Ücret 0 veya daha büyük olmalı.")]
    [Display(Name = "Ücret (₺)")]
    public decimal? Ucret { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public bool KlinikDegistirilebilir { get; set; } = true;
    public List<SelectListItem> Klinikler { get; set; } = new();
}

public class UzmanlikFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Uzmanlık adı zorunludur.")]
    [StringLength(100, ErrorMessage = "Uzmanlık adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Uzmanlık adı")]
    public string Ad { get; set; } = "";
}

public class TurFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Tür adı zorunludur.")]
    [StringLength(50, ErrorMessage = "Tür adı en fazla {1} karakter olabilir.")]
    [Display(Name = "Tür adı")]
    public string Ad { get; set; } = "";

    [Display(Name = "Gerekli uzmanlık")]
    public int? GerekliUzmanlikId { get; set; }

    public List<SelectListItem> Uzmanliklar { get; set; } = new();
}

public class HekimOlusturVM
{
    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    public string Soyad { get; set; } = "";

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Şifre zorunludur.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "Şifre en az {2}, en fazla {1} karakter olmalıdır.")]
    [DataType(DataType.Password)]
    [Display(Name = "Başlangıç şifresi")]
    public string Sifre { get; set; } = "";

    [Required(ErrorMessage = "Klinik seçimi zorunludur.")]
    [Display(Name = "Klinik")]
    public int? KlinikId { get; set; }

    [StringLength(50, ErrorMessage = "Unvan en fazla {1} karakter olabilir.")]
    public string? Unvan { get; set; }

    public List<int> UzmanlikIdleri { get; set; } = new();

    public List<SelectListItem> Klinikler { get; set; } = new();
    public List<SelectListItem> Uzmanliklar { get; set; } = new();
}

public class HekimDuzenleVM
{
    public int Id { get; set; }
    public string Email { get; set; } = "";
    public string KlinikAd { get; set; } = "";

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    public string Soyad { get; set; } = "";

    [StringLength(50, ErrorMessage = "Unvan en fazla {1} karakter olabilir.")]
    public string? Unvan { get; set; }

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;

    public List<int> UzmanlikIdleri { get; set; } = new();
    public List<int> HizmetIdleri { get; set; } = new();

    public List<SelectListItem> Uzmanliklar { get; set; } = new();
    public List<SelectListItem> Hizmetler { get; set; } = new();
}

public class UyeDuzenleVM
{
    public string Id { get; set; } = "";

    [Required(ErrorMessage = "Ad zorunludur.")]
    [StringLength(50, ErrorMessage = "Ad en fazla {1} karakter olabilir.")]
    public string Ad { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur.")]
    [StringLength(50, ErrorMessage = "Soyad en fazla {1} karakter olabilir.")]
    public string Soyad { get; set; } = "";

    [Required(ErrorMessage = "E-posta zorunludur.")]
    [EmailAddress(ErrorMessage = "Geçerli bir e-posta adresi girin.")]
    [StringLength(256, ErrorMessage = "E-posta en fazla {1} karakter olabilir.")]
    [Display(Name = "E-posta")]
    public string Email { get; set; } = "";

    [Display(Name = "Aktif")]
    public bool IsActive { get; set; } = true;
}

public class ProfilVM
{
    public string AdSoyad { get; set; } = "";
    public string Email { get; set; } = "";
    public string KlinikAd { get; set; } = "";

    [StringLength(50, ErrorMessage = "Unvan en fazla {1} karakter olabilir.")]
    public string? Unvan { get; set; }
}

public class MusaitlikFormVM : IValidatableObject
{
    [Required(ErrorMessage = "Gün seçimi zorunludur.")]
    [Display(Name = "Gün")]
    public DayOfWeek? Gun { get; set; }

    [Required(ErrorMessage = "Başlangıç saati zorunludur.")]
    [DataType(DataType.Time)]
    [Display(Name = "Başlangıç")]
    public TimeOnly? Baslangic { get; set; }

    [Required(ErrorMessage = "Bitiş saati zorunludur.")]
    [DataType(DataType.Time)]
    [Display(Name = "Bitiş")]
    public TimeOnly? Bitis { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Baslangic is not null && Bitis is not null && Bitis <= Baslangic)
        {
            yield return new ValidationResult("Bitiş saati başlangıç saatinden sonra olmalı.", [nameof(Bitis)]);
        }
    }
}

public class IzinFormVM
{
    [Required(ErrorMessage = "Tarih zorunludur.")]
    [DataType(DataType.Date)]
    public DateOnly? Tarih { get; set; }

    [StringLength(200, ErrorMessage = "Açıklama en fazla {1} karakter olabilir.")]
    public string? Aciklama { get; set; }
}

// Müsaitlik ve izin bölümleri hem admin panelinde hem hekim panelinde aynı partial ile gösterilir.
// Form hangi controller'a gönderilecek bilgisi burada taşınır.
public class TakvimBolumuVM<TListe, TForm>
{
    public int VeterinerId { get; set; }
    public string Area { get; set; } = "";
    public string Controller { get; set; } = "";
    public List<TListe> Liste { get; set; } = new();
    public TForm Form { get; set; } = default!;
}

// Müsaitlik bloğu veya izin düzenleme sayfası: admin ve hekim paneli aynı görünümü kullanır.
public class TakvimDuzenleVM<TForm> where TForm : new()
{
    public int VeterinerId { get; set; }
    public int KayitId { get; set; }
    public string Area { get; set; } = "";
    public string Controller { get; set; } = "";
    public string GeriAction { get; set; } = "";
    public string HekimAd { get; set; } = "";
    public TForm Form { get; set; } = new();
}

// Hizmet raporu sayfası: filtreler GET ile gelir.
public class HizmetRaporuVM
{
    public DateOnly? Baslangic { get; set; }
    public DateOnly? Bitis { get; set; }
    public int? KlinikId { get; set; }
    public string? Hata { get; set; }
    public IReadOnlyList<VetKlinik.Web.Services.OdemeKaydi> Kayitlar { get; set; } = [];
    public List<SelectListItem> Klinikler { get; set; } = new();
}

public class SilOnayVM
{
    public string Baslik { get; set; } = "";
    public string Ad { get; set; } = "";
    public string Mesaj { get; set; } = "";
    public string Dugme { get; set; } = "Sil";
    public string GeriAction { get; set; } = "Index";
}
