using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Data;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Services;

public record McpTokenOgesi(int Id, string Ad, string Onek, DateTime OlusturmaTarihi, DateTime? SonKullanimTarihi, bool IptalEdildi);

// Yeni oluşturulan tokenin açık metni sadece bu sonuçta bulunur; veritabanında saklanmaz.
public record YeniMcpToken(int Id, string Ad, string Token);

// Token doğrulanınca kimlik oluşturmak için gereken bilgiler.
public record McpTokenSahibi(string UserId, string AdSoyad, IReadOnlyList<string> Roller);

public interface IMcpTokenService
{
    Task<IslemSonucu<YeniMcpToken>> OlusturAsync(string userId, string? ad);
    Task<List<McpTokenOgesi>> ListeleAsync(string userId);
    Task<IslemSonucu> IptalAsync(int tokenId, string userId);

    // Geçerli (iptal edilmemiş, sahibi aktif) token ise sahibini döner ve son kullanım tarihini günceller; yoksa null.
    Task<McpTokenSahibi?> DogrulaAsync(string token);
}

public class McpTokenService : IMcpTokenService
{
    public const string Onekimi = "vk_";
    private const int OnekUzunlugu = 8;
    private const int EnFazlaAktifToken = 10;

    private readonly AppDbContext _db;
    private readonly ISaat _saat;

    public McpTokenService(AppDbContext db, ISaat saat)
    {
        _db = db;
        _saat = saat;
    }

    // SHA-256 özeti, 64 karakterlik küçük harf hex olarak.
    public static string Hashle(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public async Task<IslemSonucu<YeniMcpToken>> OlusturAsync(string userId, string? ad)
    {
        ad = ad?.Trim();
        if (string.IsNullOrEmpty(ad))
        {
            return IslemSonucu<YeniMcpToken>.Hata(HataTuru.Gecersiz, "Token adı zorunludur.");
        }
        if (ad.Length > 50)
        {
            return IslemSonucu<YeniMcpToken>.Hata(HataTuru.Gecersiz, "Token adı en fazla 50 karakter olabilir.");
        }

        if (await _db.McpTokenleri.CountAsync(t => t.UserId == userId && !t.IptalEdildi) >= EnFazlaAktifToken)
        {
            return IslemSonucu<YeniMcpToken>.Hata(HataTuru.Gecersiz,
                $"Aynı anda en fazla {EnFazlaAktifToken} aktif tokeniniz olabilir. Önce kullanmadığınız bir tokeni iptal edin.");
        }

        // 32 rastgele byte, Base64Url ile yazılır.
        var token = Onekimi + WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));

        var kayit = new McpToken
        {
            UserId = userId,
            Ad = ad,
            TokenHash = Hashle(token),
            Onek = token[..OnekUzunlugu],
            OlusturmaTarihi = _saat.UtcSimdi
        };
        _db.McpTokenleri.Add(kayit);
        await _db.SaveChangesAsync();

        return IslemSonucu<YeniMcpToken>.Basari(new YeniMcpToken(kayit.Id, kayit.Ad, token));
    }

    public Task<List<McpTokenOgesi>> ListeleAsync(string userId) =>
        _db.McpTokenleri
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.OlusturmaTarihi)
            .Select(t => new McpTokenOgesi(t.Id, t.Ad, t.Onek, t.OlusturmaTarihi, t.SonKullanimTarihi, t.IptalEdildi))
            .ToListAsync();

    public async Task<IslemSonucu> IptalAsync(int tokenId, string userId)
    {
        // Başkasının tokeni için "yok" cevabı verilir (404 kuralı).
        var token = await _db.McpTokenleri.FirstOrDefaultAsync(t => t.Id == tokenId && t.UserId == userId);
        if (token is null)
        {
            return IslemSonucu.Hata(HataTuru.Bulunamadi, "Token bulunamadı.");
        }

        token.IptalEdildi = true;
        await _db.SaveChangesAsync();
        return IslemSonucu.Basari("Token iptal edildi.");
    }

    public async Task<McpTokenSahibi?> DogrulaAsync(string token)
    {
        var ozet = Hashle(token);
        var kayit = await _db.McpTokenleri
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == ozet && !t.IptalEdildi && t.User.IsActive);
        if (kayit is null)
        {
            return null;
        }

        kayit.SonKullanimTarihi = _saat.UtcSimdi;
        await _db.SaveChangesAsync();

        var roller = await (
            from ur in _db.UserRoles
            join r in _db.Roles on ur.RoleId equals r.Id
            where ur.UserId == kayit.UserId
            select r.Name!).ToListAsync();

        return new McpTokenSahibi(kayit.UserId, $"{kayit.User.Ad} {kayit.User.Soyad}".Trim(), roller);
    }
}
