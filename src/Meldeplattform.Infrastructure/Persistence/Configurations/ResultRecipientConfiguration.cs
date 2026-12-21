using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class ResultRecipientConfiguration : IEntityTypeConfiguration<ResultRecipient>
{
    public void Configure(EntityTypeBuilder<ResultRecipient> builder)
    {
        builder.ToTable("result_recipients");
        builder.HasKey(recipient => new { recipient.ResultId, recipient.UserId });
        builder.Property(recipient => recipient.ResultId).HasColumnName("result_id");
        builder.Property(recipient => recipient.UserId).HasColumnName("user_id");
        builder.Property(recipient => recipient.AssignedAtUtc).HasColumnName("assigned_at_utc").IsRequired();

        builder.HasOne(recipient => recipient.Result)
            .WithMany(result => result.Recipients)
            .HasForeignKey(recipient => recipient.ResultId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(recipient => recipient.UserId).HasDatabaseName("ix_result_recipients_user_id");
    }
}
