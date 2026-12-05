namespace VetKlinik.Web.Models.Entities;

// MCP istemcilerinin (yapay zeka asistanı) kullandığı kişisel erişim anahtarı.
// Tokenin kendisi saklanmaz; sadece SHA-256 özeti (hex) tutulur.
public class McpToken
{
    public int Id { get; set; }
    public string UserId { get; set; } = "";
    public ApplicationUser User { get; set; } = null!;
    public string Ad { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public string Onek { get; set; } = "";
    public DateTime OlusturmaTarihi { get; set; }
    public DateTime? SonKullanimTarihi { get; set; }
    public bool IptalEdildi { get; set; }
}
