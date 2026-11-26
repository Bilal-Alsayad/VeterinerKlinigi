using Microsoft.AspNetCore.Identity;

namespace VetKlinik.Web.Models.Entities;

public class ApplicationUser : IdentityUser
{
    public string Ad { get; set; } = "";
    public string Soyad { get; set; } = "";

    public ICollection<EvcilHayvan> EvcilHayvanlar { get; set; } = new List<EvcilHayvan>();
    public Veteriner? Veteriner { get; set; }
}
