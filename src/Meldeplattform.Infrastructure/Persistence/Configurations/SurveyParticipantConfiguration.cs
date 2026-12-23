using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class SurveyParticipantConfiguration : IEntityTypeConfiguration<SurveyParticipant>
{
    public void Configure(EntityTypeBuilder<SurveyParticipant> builder)
    {
        builder.ToTable("survey_participants");
        builder.HasKey(participant => new { participant.SurveyId, participant.UserId });
        builder.Property(participant => participant.SurveyId).HasColumnName("survey_id");
        builder.Property(participant => participant.UserId).HasColumnName("user_id");
        builder.Property(participant => participant.AdmittedAtUtc).HasColumnName("admitted_at_utc").IsRequired();
        builder.Property(participant => participant.AdmissionSource).HasColumnName("admission_source").HasMaxLength(255).IsRequired();
        builder.HasOne<Survey>()
            .WithMany(survey => survey.Participants)
            .HasForeignKey(participant => participant.SurveyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(participant => participant.UserId).HasDatabaseName("ix_survey_participants_user_id");
    }
}
