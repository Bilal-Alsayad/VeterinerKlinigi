using Microsoft.AspNetCore.Mvc;
using VetKlinik.Web.Services;

namespace VetKlinik.Web.Controllers.Api;

// REST API controller'larının ortak tabanı. Controller'lar ince kalır: servisi çağırır, sonucu HTTP koduna çevirir.
//   Bulunamadi -> 404, Gecersiz -> 400 (ProblemDetails), Cakisma -> 409 { neden }, Yasak -> 403
[ApiController]
[IgnoreAntiforgeryToken] // API cookie ile çağrılır; antiforgery sadece MVC formları için (SameSite=Lax zaten korur).
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult Hata(HataTuru? tur, string mesaj) => tur switch
    {
        HataTuru.Bulunamadi => NotFound(Problem(mesaj, StatusCodes.Status404NotFound)),
        HataTuru.Cakisma => Conflict(new { neden = mesaj }),
        HataTuru.Yasak => StatusCode(StatusCodes.Status403Forbidden, Problem(mesaj, StatusCodes.Status403Forbidden)),
        _ => BadRequest(Problem(mesaj, StatusCodes.Status400BadRequest))
    };

    protected IActionResult Hata(IslemSonucu sonuc) => Hata(sonuc.HataTuru, sonuc.Mesaj);

    private ProblemDetails Problem(string mesaj, int durum) => new() { Status = durum, Detail = mesaj };
}
