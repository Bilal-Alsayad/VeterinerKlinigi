using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using VetKlinik.Web.Models.Entities;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Models.ViewModels;

// Randevu alma formu (üye) ve admin randevu oluştur/düzenle formu aynı modeli kullanır.
// Durum, Ücret, Süre gibi alanlar burada YOK: kullanıcı bunları gönderse bile kullanılmaz (over-posting koruması).
public class RandevuFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Klinik seçin.")]
    [Display(Name = "Klinik")]
    public int? KlinikId { get; set; }

    [Required(ErrorMessage = "Hizmet seçin.")]
    [Display(Name = "Hizmet")]
    public int? HizmetId { get; set; }

    [Required(ErrorMessage = "Evcil hayvan seçin.")]
    [Display(Name = "Evcil hayvan")]
    public int? EvcilHayvanId { get; set; }

    [Required(ErrorMessage = "Tarih seçin.")]
    [DataType(DataType.Date)]
    public DateOnly? Tarih { get; set; }

    // Slot düğmesine tıklanınca JavaScript bu iki gizli alanı doldurur.
    [Required(ErrorMessage = "Müsait bir hekim ve saat seçin.")]
    public int? VeterinerId { get; set; }

    [Required(ErrorMessage = "Müsait bir hekim ve saat seçin.")]
    public TimeOnly? Saat { get; set; }

    // Sayfa gösterimi (formdan gelmez)
    public string Baslik { get; set; } = "Randevu al";
    public string Controller { get; set; } = "Randevularim";
    public string Action { get; set; } = "Al";
    public string GeriAction { get; set; } = "Index";
    public string? MevcutOzet { get; set; }
    public string? SeciliVeterinerAd { get; set; }
    public List<SelectListItem> Klinikler { get; set; } = new();
    public List<SelectListItem> Hayvanlar { get; set; } = new();

    public RandevuTalebi ToTalep() => new(EvcilHayvanId!.Value, HizmetId!.Value, VeterinerId!.Value, Tarih!.Value.ToDateTime(Saat!.Value));
}

// Listelerde bir randevu satırı ve ona uygulanabilecek işlemler. Kurallar serviste; burada sadece sonuç taşınır.
public record RandevuSatiri(Randevu Randevu, bool Onaylanabilir, bool Reddedilebilir, bool Tamamlanabilir, bool NotDuzenlenebilir, bool Iptalable)
{
    public static RandevuSatiri Olustur(Randevu r, KullaniciBaglami ctx, IRandevuService servis)
    {
        // Onayla/Reddet: bekleyen randevuyu sadece admin veya randevunun kendi hekimi karara bağlar.
        // Saati geçmiş talep onaylanamaz ama reddedilerek kapatılabilir.
        var hekimVeyaAdmin = ctx.IsAdmin || ctx.VeterinerId == r.VeterinerId;
        return new RandevuSatiri(
            r,
            Onaylanabilir: hekimVeyaAdmin && servis.OnaylanabilirMi(r),
            Reddedilebilir: hekimVeyaAdmin && r.Durum == RandevuDurumu.Bekliyor,
            Tamamlanabilir: hekimVeyaAdmin && servis.TamamlanabilirMi(r),
            NotDuzenlenebilir: hekimVeyaAdmin && r.Durum == RandevuDurumu.Tamamlandi,
            Iptalable: servis.IptalEdilebilirMi(r, ctx));
    }
}

public class RandevuListeVM
{
    public List<RandevuSatiri> Satirlar { get; set; } = new();
    public bool AdminMi { get; set; }

    // Filtreler (GET ile gelir)
    public RandevuDurumu? Durum { get; set; }
    public DateOnly? BaslangicTarihi { get; set; }
    public DateOnly? BitisTarihi { get; set; }
    public int? KlinikId { get; set; }
    public int? VeterinerId { get; set; }

    public List<SelectListItem> Klinikler { get; set; } = new();
    public List<SelectListItem> Hekimler { get; set; } = new();
}

public class BugunVM
{
    public DateOnly Tarih { get; set; }
    public List<RandevuSatiri> Bugun { get; set; } = new();
    public int BekleyenSayisi { get; set; }
    public int BugunSayisi { get; set; }
}

public class PanelimVM
{
    public string Ad { get; set; } = "";
    public DateOnly Tarih { get; set; }
    public int HayvanSayisi { get; set; }
    public string HayvanAdlari { get; set; } = "";
    public List<RandevuSatiri> Yaklasan { get; set; } = new();
    public List<AsiUyarisi> AsiUyarilari { get; set; } = new();
}

public class AdminDashboardVM
{
    public YonetimOzeti Ozet { get; set; } = null!;
    public List<RandevuSatiri> Bugun { get; set; } = new();
    public List<RandevuSatiri> Bekleyenler { get; set; } = new();
    public int BekleyenSayisi { get; set; }
    public int BugunSayisi { get; set; }
}
