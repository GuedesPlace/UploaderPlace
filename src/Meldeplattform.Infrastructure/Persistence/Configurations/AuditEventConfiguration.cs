using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class AuditEventConfiguration : IEntityTypeConfiguration<AuditEvent>
{
    public void Configure(EntityTypeBuilder<AuditEvent> builder)
    {
        builder.ToTable("audit_events");
        builder.HasKey(auditEvent => auditEvent.Id);
        builder.Property(auditEvent => auditEvent.Id).HasColumnName("id");
        builder.Property(auditEvent => auditEvent.OccurredAtUtc).HasColumnName("occurred_at_utc").IsRequired();
        builder.Property(auditEvent => auditEvent.ActorUserId).HasColumnName("actor_user_id");
        builder.Property(auditEvent => auditEvent.Action).HasColumnName("action").HasMaxLength(128).IsRequired();
        builder.Property(auditEvent => auditEvent.ResourceType).HasColumnName("resource_type").HasMaxLength(128).IsRequired();
        builder.Property(auditEvent => auditEvent.ResourceId).HasColumnName("resource_id").HasMaxLength(128);
        builder.Property(auditEvent => auditEvent.Outcome).HasColumnName("outcome").HasMaxLength(32).IsRequired();
        builder.Property(auditEvent => auditEvent.CorrelationId).HasColumnName("correlation_id").IsRequired();
        builder.Property(auditEvent => auditEvent.RedactedContextJson).HasColumnName("redacted_context_json").HasColumnType("jsonb");

        builder.HasIndex(auditEvent => auditEvent.OccurredAtUtc).HasDatabaseName("ix_audit_events_occurred_at_utc");
        builder.HasIndex(auditEvent => auditEvent.CorrelationId).HasDatabaseName("ix_audit_events_correlation_id");
        builder.HasIndex(auditEvent => new { auditEvent.ResourceType, auditEvent.ResourceId })
            .HasDatabaseName("ix_audit_events_resource");
    }
}
