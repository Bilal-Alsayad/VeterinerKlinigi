namespace VetKlinik.Web.Models;

// Rol isimleri tek yerde tutulur; kodun içinde elle "Admin" yazmıyoruz.
public static class Roller
{
    public const string Admin = "Admin";
    public const string Veteriner = "Veteriner";
    public const string Uye = "Uye";

    public static readonly string[] Hepsi = [Admin, Veteriner, Uye];
}
