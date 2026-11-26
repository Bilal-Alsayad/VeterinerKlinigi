using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data.Configurations;

public class VeterinerConfiguration : IEntityTypeConfiguration<Veteriner>
{
    public void Configure(EntityTypeBuilder<Veteriner> b)
    {
        b.ToTable("Veterinerler");
        b.Property(v => v.UserId).IsRequired();
        b.Property(v => v.Unvan).HasMaxLength(50);
        b.Property(v => v.IsActive).HasDefaultValue(true);

        // Bir kullanıcı en fazla bir veteriner kaydına bağlı (1 - 0..1).
        b.HasOne(v => v.User).WithOne(u => u.Veteriner)
            .HasForeignKey<Veteriner>(v => v.UserId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(v => v.UserId).IsUnique();

        b.HasOne(v => v.Klinik).WithMany(k => k.Veterinerler)
            .HasForeignKey(v => v.KlinikId).OnDelete(DeleteBehavior.Restrict);

        // Çoktan çoğa ilişkiler: ara tablolar VeterinerUzmanlik ve VeterinerHizmet.
        b.HasMany(v => v.Uzmanliklar).WithMany(u => u.Veterinerler)
            .UsingEntity<Dictionary<string, object>>(
                "VeterinerUzmanlik",
                j => j.HasOne<Uzmanlik>().WithMany().HasForeignKey("UzmanlikId").OnDelete(DeleteBehavior.Restrict),
                j => j.HasOne<Veteriner>().WithMany().HasForeignKey("VeterinerId").OnDelete(DeleteBehavior.Restrict),
                j => j.HasKey("VeterinerId", "UzmanlikId"));

        b.HasMany(v => v.Hizmetler).WithMany(h => h.Veterinerler)
            .UsingEntity<Dictionary<string, object>>(
                "VeterinerHizmet",
                j => j.HasOne<Hizmet>().WithMany().HasForeignKey("HizmetId").OnDelete(DeleteBehavior.Restrict),
                j => j.HasOne<Veteriner>().WithMany().HasForeignKey("VeterinerId").OnDelete(DeleteBehavior.Restrict),
                j => j.HasKey("VeterinerId", "HizmetId"));
    }
}

public class VeterinerMusaitlikConfiguration : IEntityTypeConfiguration<VeterinerMusaitlik>
{
    public void Configure(EntityTypeBuilder<VeterinerMusaitlik> b)
    {
        b.ToTable("VeterinerMusaitlikleri");
        b.HasOne(m => m.Veteriner).WithMany(v => v.Musaitlikler)
            .HasForeignKey(m => m.VeterinerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class VeterinerIzinConfiguration : IEntityTypeConfiguration<VeterinerIzin>
{
    public void Configure(EntityTypeBuilder<VeterinerIzin> b)
    {
        b.ToTable("VeterinerIzinleri");
        b.Property(i => i.Aciklama).HasMaxLength(200);
        b.HasIndex(i => new { i.VeterinerId, i.Tarih }).IsUnique();
        b.HasOne(i => i.Veteriner).WithMany(v => v.Izinler)
            .HasForeignKey(i => i.VeterinerId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class EvcilHayvanConfiguration : IEntityTypeConfiguration<EvcilHayvan>
{
    public void Configure(EntityTypeBuilder<EvcilHayvan> b)
    {
        b.ToTable("EvcilHayvanlar");
        b.Property(h => h.SahipId).IsRequired();
        b.Property(h => h.Ad).IsRequired().HasMaxLength(50);
        b.Property(h => h.Irk).IsRequired().HasMaxLength(50);
        b.Property(h => h.Kilo).HasPrecision(6, 2);
        b.Property(h => h.FotoYolu).HasMaxLength(260);
        b.Property(h => h.IsActive).HasDefaultValue(true);

        b.HasOne(h => h.Sahip).WithMany(u => u.EvcilHayvanlar)
            .HasForeignKey(h => h.SahipId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(h => h.Tur).WithMany(t => t.EvcilHayvanlar)
            .HasForeignKey(h => h.TurId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AsiKaydiConfiguration : IEntityTypeConfiguration<AsiKaydi>
{
    public void Configure(EntityTypeBuilder<AsiKaydi> b)
    {
        b.ToTable("AsiKayitlari");
        b.Property(a => a.AsiAdi).IsRequired().HasMaxLength(100);
        b.HasOne(a => a.EvcilHayvan).WithMany(h => h.AsiKayitlari)
            .HasForeignKey(a => a.EvcilHayvanId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class RandevuConfiguration : IEntityTypeConfiguration<Randevu>
{
    public void Configure(EntityTypeBuilder<Randevu> b)
    {
        b.ToTable("Randevular");
        b.Property(r => r.Ucret).HasPrecision(10, 2);
        b.Property(r => r.MuayeneNotu).HasMaxLength(2000);
        b.Property(r => r.RedNedeni).HasMaxLength(500);

        // Durum veritabanında okunabilir metin olarak saklanır (Bekliyor, Onaylandi, ...).
        b.Property(r => r.Durum).HasConversion<string>().HasMaxLength(20);

        // Çakışma sorguları için hekim + başlangıç indeksi.
        b.HasIndex(r => new { r.VeterinerId, r.Baslangic });

        b.HasOne(r => r.EvcilHayvan).WithMany(h => h.Randevular)
            .HasForeignKey(r => r.EvcilHayvanId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Hizmet).WithMany()
            .HasForeignKey(r => r.HizmetId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Veteriner).WithMany(v => v.Randevular)
            .HasForeignKey(r => r.VeterinerId).OnDelete(DeleteBehavior.Restrict);
    }
}
