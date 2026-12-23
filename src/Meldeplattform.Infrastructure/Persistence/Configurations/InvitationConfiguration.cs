using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        builder.ToTable("invitations");
        builder.HasKey(invitation => invitation.Id);
        builder.Property(invitation => invitation.Id).HasColumnName("id");
        builder.Property(invitation => invitation.UserId).HasColumnName("user_id").IsRequired();
        builder.Property(invitation => invitation.TokenHash).HasColumnName("token_hash").HasColumnType("bytea").IsRequired();
        builder.Property(invitation => invitation.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(invitation => invitation.ExpiresAtUtc).HasColumnName("expires_at_utc").IsRequired();
        builder.Property(invitation => invitation.UsedAtUtc).HasColumnName("used_at_utc");
        builder.Property(invitation => invitation.IssuerUserId).HasColumnName("issuer_user_id").IsRequired();
        builder.Property(invitation => invitation.Revoked).HasColumnName("revoked").IsRequired();

        builder.HasIndex(invitation => invitation.TokenHash).IsUnique().HasDatabaseName("ux_invitations_token_hash");
        builder.HasIndex(invitation => invitation.ExpiresAtUtc).HasDatabaseName("ix_invitations_expires_at_utc");
        builder.HasIndex(invitation => invitation.UserId)
            .HasFilter("used_at_utc IS NULL AND revoked = FALSE")
            .IsUnique()
            .HasDatabaseName("ux_invitations_one_active_per_user");

        builder.HasMany(invitation => invitation.GroupSelections)
            .WithOne()
            .HasForeignKey(selection => selection.InvitationId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(invitation => invitation.SurveySelections)
            .WithOne()
            .HasForeignKey(selection => selection.InvitationId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
