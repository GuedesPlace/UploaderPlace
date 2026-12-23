using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class ReporterGroupMembershipConfiguration : IEntityTypeConfiguration<ReporterGroupMembership>
{
    public void Configure(EntityTypeBuilder<ReporterGroupMembership> builder)
    {
        builder.ToTable("reporter_group_memberships");
        builder.HasKey(membership => new { membership.ReporterGroupId, membership.UserId });
        builder.Property(membership => membership.ReporterGroupId).HasColumnName("reporter_group_id");
        builder.Property(membership => membership.UserId).HasColumnName("user_id");
        builder.Property(membership => membership.JoinedAtUtc).HasColumnName("joined_at_utc").IsRequired();
        builder.Property(membership => membership.LeftAtUtc).HasColumnName("left_at_utc");
        builder.HasOne<ReporterGroup>()
            .WithMany(group => group.Members)
            .HasForeignKey(membership => membership.ReporterGroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(membership => membership.UserId).HasDatabaseName("ix_reporter_group_memberships_user_id");
    }
}
