using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class ReportConfiguration : IEntityTypeConfiguration<Report>
{
    public void Configure(EntityTypeBuilder<Report> builder)
    {
        builder.ToTable("reports");
        builder.HasKey(report => report.Id);
        builder.Property(report => report.Id).HasColumnName("id");
        builder.Property(report => report.SurveyId).HasColumnName("survey_id").IsRequired();
        builder.Property(report => report.OwnerUserId).HasColumnName("owner_user_id").IsRequired();
        builder.Property(report => report.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(report => report.UpdatedAtUtc).HasColumnName("updated_at_utc").IsRequired();
        builder.Property(report => report.ExpiresAtUtc).HasColumnName("expires_at_utc");
        builder.Property(report => report.Status).HasColumnName("status").IsRequired();
        builder.Property(report => report.Description).HasColumnName("description").HasMaxLength(2000);
        builder.Property(report => report.ProcessingReason).HasColumnName("processing_reason").HasMaxLength(2000);
        builder.Property(report => report.RowVersion).IsRowVersion();

        builder.HasMany(report => report.Files)
            .WithOne(file => file.Report)
            .HasForeignKey(file => file.ReportId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Survey>()
            .WithMany(survey => survey.Reports)
            .HasForeignKey(report => report.SurveyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(report => new { report.SurveyId, report.OwnerUserId })
            .IsUnique()
            .HasDatabaseName("ux_reports_survey_owner");
        builder.HasIndex(report => report.OwnerUserId).HasDatabaseName("ix_reports_owner_user_id");
        builder.HasIndex(report => report.ExpiresAtUtc).HasDatabaseName("ix_reports_expires_at_utc");
        builder.HasIndex(report => new { report.Status, report.ExpiresAtUtc })
            .HasDatabaseName("ix_reports_status_expires_at_utc");
        builder.HasIndex(report => new { report.OwnerUserId, report.Status })
            .HasDatabaseName("ix_reports_owner_status");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_reports_status",
            "status IN (0, 1, 2, 3, 4)"));
    }
}
