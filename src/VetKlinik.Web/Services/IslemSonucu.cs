namespace VetKlinik.Web.Services;

public enum HataTuru
{
    Bulunamadi,
    Gecersiz,
    Cakisma,
    Yasak
}

// Her servis metodu sonucunu bu sınıfla döner. MVC, API ve MCP aynı sonucu kendi diline çevirir:
// Bulunamadi -> 404, Gecersiz -> 400, Cakisma -> 409, Yasak -> 403.
public class IslemSonucu
{
    public bool Basarili { get; init; }
    public HataTuru? HataTuru { get; init; }
    public string Mesaj { get; init; } = "";

    public static IslemSonucu Basari(string mesaj = "") => new() { Basarili = true, Mesaj = mesaj };

    public static IslemSonucu Hata(HataTuru tur, string mesaj) => new() { HataTuru = tur, Mesaj = mesaj };
}

public class IslemSonucu<T>
{
    public bool Basarili { get; init; }
    public T? Veri { get; init; }
    public HataTuru? HataTuru { get; init; }
    public string Mesaj { get; init; } = "";

    public static IslemSonucu<T> Basari(T veri, string mesaj = "") => new() { Basarili = true, Veri = veri, Mesaj = mesaj };

    public static IslemSonucu<T> Hata(HataTuru tur, string mesaj) => new() { HataTuru = tur, Mesaj = mesaj };

    // Başka bir sonucun hatasını aynen taşır.
    public static IslemSonucu<T> Hata(IslemSonucu diger) => Hata(diger.HataTuru ?? Services.HataTuru.Gecersiz, diger.Mesaj);

    public static IslemSonucu<T> Hata<TDiger>(IslemSonucu<TDiger> diger) => Hata(diger.HataTuru ?? Services.HataTuru.Gecersiz, diger.Mesaj);
}
