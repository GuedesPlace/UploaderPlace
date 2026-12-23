using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class SurveyConfiguration : IEntityTypeConfiguration<Survey>
{
    public void Configure(EntityTypeBuilder<Survey> builder)
    {
        builder.ToTable("surveys");
        builder.HasKey(survey => survey.Id);
        builder.Property(survey => survey.Id).HasColumnName("id");
        builder.Property(survey => survey.ReporterGroupId).HasColumnName("reporter_group_id").IsRequired();
        builder.Property(survey => survey.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
        builder.Property(survey => survey.Description).HasColumnName("description").HasMaxLength(2000);
        builder.Property(survey => survey.Status).HasColumnName("status").IsRequired();
        builder.Property(survey => survey.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(survey => survey.ClosedAtUtc).HasColumnName("closed_at_utc");
        builder.Property(survey => survey.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(survey => survey.RowVersion).IsRowVersion();
        builder.HasOne<ReporterGroup>()
            .WithMany(group => group.Surveys)
            .HasForeignKey(survey => survey.ReporterGroupId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(survey => survey.ReporterGroupId).HasDatabaseName("ix_surveys_reporter_group_id");
        builder.HasIndex(survey => survey.Status).HasDatabaseName("ix_surveys_status");
        builder.ToTable(table => table.HasCheckConstraint("ck_surveys_status", "status IN (0, 1)"));
    }
}
