using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data.Configurations;

// Tüm yabancı anahtarlar DeleteBehavior.Restrict kullanır: geçmiş kayıtlar zincirleme silinmesin.

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(u => u.Ad).IsRequired().HasMaxLength(50);
        b.Property(u => u.Soyad).IsRequired().HasMaxLength(50);
        b.Property(u => u.IsActive).HasDefaultValue(true);
    }
}

public class KlinikConfiguration : IEntityTypeConfiguration<Klinik>
{
    public void Configure(EntityTypeBuilder<Klinik> b)
    {
        b.ToTable("Klinikler");
        b.Property(k => k.Ad).IsRequired().HasMaxLength(100);
        b.Property(k => k.Adres).IsRequired().HasMaxLength(250);
        b.Property(k => k.Telefon).IsRequired().HasMaxLength(20);
        b.Property(k => k.IsActive).HasDefaultValue(true);
    }
}

public class KlinikCalismaSaatiConfiguration : IEntityTypeConfiguration<KlinikCalismaSaati>
{
    public void Configure(EntityTypeBuilder<KlinikCalismaSaati> b)
    {
        b.ToTable("KlinikCalismaSaatleri");
        b.HasIndex(s => new { s.KlinikId, s.Gun }).IsUnique();
        b.HasOne(s => s.Klinik).WithMany(k => k.CalismaSaatleri)
            .HasForeignKey(s => s.KlinikId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class KlinikTatilConfiguration : IEntityTypeConfiguration<KlinikTatil>
{
    public void Configure(EntityTypeBuilder<KlinikTatil> b)
    {
        b.ToTable("KlinikTatilleri");
        b.Property(t => t.Aciklama).HasMaxLength(200);
        b.HasIndex(t => new { t.KlinikId, t.Tarih }).IsUnique();
        b.HasOne(t => t.Klinik).WithMany(k => k.Tatiller)
            .HasForeignKey(t => t.KlinikId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class HizmetConfiguration : IEntityTypeConfiguration<Hizmet>
{
    public void Configure(EntityTypeBuilder<Hizmet> b)
    {
        b.ToTable("Hizmetler");
        b.Property(h => h.Ad).IsRequired().HasMaxLength(100);
        b.Property(h => h.Aciklama).HasMaxLength(500);
        b.Property(h => h.Ucret).HasPrecision(10, 2);
        b.Property(h => h.IsActive).HasDefaultValue(true);
        b.HasOne(h => h.Klinik).WithMany(k => k.Hizmetler)
            .HasForeignKey(h => h.KlinikId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class UzmanlikConfiguration : IEntityTypeConfiguration<Uzmanlik>
{
    public void Configure(EntityTypeBuilder<Uzmanlik> b)
    {
        b.ToTable("Uzmanliklar");
        b.Property(u => u.Ad).IsRequired().HasMaxLength(100);
        b.HasIndex(u => u.Ad).IsUnique();
    }
}

public class TurConfiguration : IEntityTypeConfiguration<Tur>
{
    public void Configure(EntityTypeBuilder<Tur> b)
    {
        b.ToTable("Turler");
        b.Property(t => t.Ad).IsRequired().HasMaxLength(50);
        b.HasIndex(t => t.Ad).IsUnique();
        b.HasOne(t => t.GerekliUzmanlik).WithMany(u => u.Turler)
            .HasForeignKey(t => t.GerekliUzmanlikId).OnDelete(DeleteBehavior.Restrict);
    }
}
