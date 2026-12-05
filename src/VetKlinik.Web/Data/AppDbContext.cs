using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Klinik> Klinikler => Set<Klinik>();
    public DbSet<KlinikCalismaSaati> KlinikCalismaSaatleri => Set<KlinikCalismaSaati>();
    public DbSet<KlinikTatil> KlinikTatilleri => Set<KlinikTatil>();
    public DbSet<Hizmet> Hizmetler => Set<Hizmet>();
    public DbSet<Uzmanlik> Uzmanliklar => Set<Uzmanlik>();
    public DbSet<Tur> Turler => Set<Tur>();
    public DbSet<Veteriner> Veterinerler => Set<Veteriner>();
    public DbSet<VeterinerMusaitlik> VeterinerMusaitlikleri => Set<VeterinerMusaitlik>();
    public DbSet<VeterinerIzin> VeterinerIzinleri => Set<VeterinerIzin>();
    public DbSet<EvcilHayvan> EvcilHayvanlar => Set<EvcilHayvan>();
    public DbSet<AsiKaydi> AsiKayitlari => Set<AsiKaydi>();
    public DbSet<Randevu> Randevular => Set<Randevu>();
    public DbSet<McpToken> McpTokenleri => Set<McpToken>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Kısıtlar ve PostgreSQL'e özel sütun tipleri sadece Npgsql ile uygulanır.
        // Böylece aynı model testlerde SQLite ile de kurulabilir.
        if (Database.IsNpgsql())
        {
            NpgsqlAyarlariniUygula(modelBuilder);
        }
    }

    private static void NpgsqlAyarlariniUygula(ModelBuilder modelBuilder)
    {
        // Randevu saatleri klinikteki yerel saattir: "timestamp without time zone" kullanılır.
        modelBuilder.Entity<Randevu>(b =>
        {
            b.Property(r => r.Baslangic).HasColumnType("timestamp without time zone");
            b.Property(r => r.Bitis).HasColumnType("timestamp without time zone");
            b.ToTable(t => t.HasCheckConstraint("CK_Randevu_Bitis", "\"Bitis\" > \"Baslangic\""));
        });

        modelBuilder.Entity<Hizmet>().ToTable(t =>
        {
            t.HasCheckConstraint("CK_Hizmet_SureDakika", "\"SureDakika\" BETWEEN 5 AND 480");
            t.HasCheckConstraint("CK_Hizmet_Ucret", "\"Ucret\" >= 0");
        });

        modelBuilder.Entity<KlinikCalismaSaati>().ToTable(t =>
            t.HasCheckConstraint("CK_KlinikCalismaSaati_Saat", "\"Kapanis\" > \"Acilis\""));

        modelBuilder.Entity<VeterinerMusaitlik>().ToTable(t =>
            t.HasCheckConstraint("CK_VeterinerMusaitlik_Saat", "\"Bitis\" > \"Baslangic\""));
    }
}
