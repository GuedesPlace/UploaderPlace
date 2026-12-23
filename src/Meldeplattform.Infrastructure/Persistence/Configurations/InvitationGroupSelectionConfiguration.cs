using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class InvitationGroupSelectionConfiguration : IEntityTypeConfiguration<InvitationGroupSelection>
{
    public void Configure(EntityTypeBuilder<InvitationGroupSelection> builder)
    {
        builder.ToTable("invitation_group_selections");
        builder.HasKey(selection => new { selection.InvitationId, selection.ReporterGroupId });
        builder.Property(selection => selection.InvitationId).HasColumnName("invitation_id");
        builder.Property(selection => selection.ReporterGroupId).HasColumnName("reporter_group_id");
        builder.HasOne<ReporterGroup>()
            .WithMany()
            .HasForeignKey(selection => selection.ReporterGroupId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
