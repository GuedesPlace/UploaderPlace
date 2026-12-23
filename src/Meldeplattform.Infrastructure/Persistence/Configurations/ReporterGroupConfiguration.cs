using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class ReporterGroupConfiguration : IEntityTypeConfiguration<ReporterGroup>
{
    public void Configure(EntityTypeBuilder<ReporterGroup> builder)
    {
        builder.ToTable("reporter_groups");
        builder.HasKey(group => group.Id);
        builder.Property(group => group.Id).HasColumnName("id");
        builder.Property(group => group.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
        builder.Property(group => group.Description).HasColumnName("description").HasMaxLength(2000);
        builder.Property(group => group.IsActive).HasColumnName("is_active").IsRequired();
        builder.Property(group => group.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(group => group.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.Property(group => group.RowVersion).IsRowVersion();
        builder.HasIndex(group => new { group.Name, group.IsActive }).IsUnique()
            .HasDatabaseName("ux_reporter_groups_active_name")
            .HasFilter("is_active = TRUE");
    }
}
