using VetKlinik.Web.Services;

namespace VetKlinik.Web.Models.ViewModels;

// Üyenin MCP token sayfası. YeniToken sadece oluşturma isteğinin yanıtında dolu gelir (token bir kez gösterilir).
public class McpTokenlariVM
{
    public List<McpTokenOgesi> Tokenlar { get; set; } = new();
    public YeniMcpToken? YeniToken { get; set; }
    public string? Ad { get; set; }
}
