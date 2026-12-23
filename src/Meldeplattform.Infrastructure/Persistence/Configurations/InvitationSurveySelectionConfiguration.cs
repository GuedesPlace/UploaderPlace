using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class InvitationSurveySelectionConfiguration : IEntityTypeConfiguration<InvitationSurveySelection>
{
    public void Configure(EntityTypeBuilder<InvitationSurveySelection> builder)
    {
        builder.ToTable("invitation_survey_selections");
        builder.HasKey(selection => new { selection.InvitationId, selection.SurveyId });
        builder.Property(selection => selection.InvitationId).HasColumnName("invitation_id");
        builder.Property(selection => selection.SurveyId).HasColumnName("survey_id");
        builder.HasOne<Survey>()
            .WithMany()
            .HasForeignKey(selection => selection.SurveyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
