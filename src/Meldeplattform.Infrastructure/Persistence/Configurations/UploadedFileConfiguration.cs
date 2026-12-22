using Meldeplattform.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Meldeplattform.Infrastructure.Persistence.Configurations;

public sealed class UploadedFileConfiguration : IEntityTypeConfiguration<UploadedFile>
{
    public void Configure(EntityTypeBuilder<UploadedFile> builder)
    {
        builder.ToTable("uploaded_files");
        builder.HasKey(file => file.Id);
        builder.Property(file => file.Id).HasColumnName("id");
        builder.Property(file => file.ReportId).HasColumnName("report_id").IsRequired();
        builder.Property(file => file.OriginalName).HasColumnName("original_name").HasMaxLength(255).IsRequired();
        builder.Property(file => file.StorageKey).HasColumnName("storage_key").HasMaxLength(512).IsRequired();
        builder.Property(file => file.Length).HasColumnName("length").IsRequired();
        builder.Property(file => file.CandidateMediaType).HasColumnName("candidate_media_type").HasMaxLength(255);
        builder.Property(file => file.ValidatedMediaType).HasColumnName("validated_media_type").HasMaxLength(255);
        builder.Property(file => file.ContentHashSha256).HasColumnName("content_hash_sha256").HasMaxLength(64);
        builder.Property(file => file.StorageStatus).HasColumnName("storage_status").IsRequired();
        builder.Property(file => file.UploadedAtUtc).HasColumnName("uploaded_at_utc").IsRequired();
        builder.Property(file => file.DeletedAtUtc).HasColumnName("deleted_at_utc");
        builder.Property(file => file.ScanCompletedAtUtc).HasColumnName("scan_completed_at_utc");

        builder.HasIndex(file => file.ReportId).HasDatabaseName("ix_uploaded_files_report_id");
        builder.HasIndex(file => file.StorageStatus).HasDatabaseName("ix_uploaded_files_storage_status");
        builder.HasIndex(file => file.StorageKey).IsUnique().HasDatabaseName("ux_uploaded_files_storage_key");
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_uploaded_files_status",
            "storage_status IN (0, 1, 2, 3, 4, 5)"));
        builder.ToTable(table => table.HasCheckConstraint(
            "ck_uploaded_files_length",
            "length > 0"));
    }
}
