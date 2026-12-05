using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using VetKlinik.Web.Models.Entities;

namespace VetKlinik.Web.Data.Configurations;

public class McpTokenConfiguration : IEntityTypeConfiguration<McpToken>
{
    public void Configure(EntityTypeBuilder<McpToken> b)
    {
        b.ToTable("McpTokenleri");
        b.Property(t => t.Ad).IsRequired().HasMaxLength(50);
        b.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
        b.Property(t => t.Onek).IsRequired().HasMaxLength(8);
        b.HasIndex(t => t.TokenHash).IsUnique();
        b.HasOne(t => t.User).WithMany()
            .HasForeignKey(t => t.UserId).OnDelete(DeleteBehavior.Restrict);
    }
}
