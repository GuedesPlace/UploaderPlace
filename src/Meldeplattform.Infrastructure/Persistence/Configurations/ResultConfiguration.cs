using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class ResultConfiguration : IEntityTypeConfiguration<Result>
{
    public void Configure(EntityTypeBuilder<Result> builder)
    {
        builder.ToTable("results");
        builder.HasKey(result => result.Id);
        builder.Property(result => result.Id).HasColumnName("id");
        builder.Property(result => result.SurveyId).HasColumnName("survey_id").IsRequired();
        builder.Property(result => result.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
        builder.Property(result => result.Content).HasColumnName("content").IsRequired();
        builder.Property(result => result.Status).HasColumnName("status").IsRequired();
        builder.Property(result => result.CreatedByUserId).HasColumnName("created_by_user_id").IsRequired();
        builder.Property(result => result.UpdatedByUserId).HasColumnName("updated_by_user_id");
        builder.Property(result => result.CreatedAtUtc).HasColumnName("created_at_utc").IsRequired();
        builder.Property(result => result.UpdatedAtUtc).HasColumnName("updated_at_utc");
        builder.Property(result => result.PublishedAtUtc).HasColumnName("published_at_utc");
        builder.Property(result => result.WithdrawnAtUtc).HasColumnName("withdrawn_at_utc");
        builder.Property(result => result.WithdrawReason)
            .HasColumnName("withdraw_reason")
            .HasMaxLength(Result.MaxWithdrawReasonLength);
        builder.Property(result => result.RowVersion).IsRowVersion();

        builder.HasOne<Survey>()
            .WithMany(survey => survey.Results)
            .HasForeignKey(result => result.SurveyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(result => result.Status).HasDatabaseName("ix_results_status");
        builder.HasIndex(result => result.SurveyId).HasDatabaseName("ix_results_survey_id");
        builder.HasIndex(result => result.PublishedAtUtc).HasDatabaseName("ix_results_published_at_utc");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_results_status",
            "status IN (0, 1, 2, 3)"));
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_results_withdraw_reason",
            "status <> 3 OR (withdraw_reason IS NOT NULL AND char_length(btrim(withdraw_reason)) BETWEEN 1 AND 2000)"));
    }
}
