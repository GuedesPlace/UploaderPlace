using System.Data;
using System.IO.Compression;
using System.Security.Cryptography;
using Meldeplattform.Application.Files;
using Meldeplattform.Application.Persistence;
using Meldeplattform.Domain;
using Meldeplattform.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Meldeplattform.Application.Audit;

namespace Meldeplattform.Infrastructure.Files;

public sealed class ReportUploadService : IReportUploadService
{
    public const long MaxFileBytes = 25 * 1024 * 1024;
    public const long MaxReportBytes = 100 * 1024 * 1024;

    private readonly ApplicationDbContext _dbContext;
    private readonly IFileStorage _fileStorage;
    private readonly IMalwareScanner _malwareScanner;
    private readonly IAuditRecorder _auditRecorder;

    public ReportUploadService(
        ApplicationDbContext dbContext,
        IFileStorage fileStorage,
        IMalwareScanner malwareScanner,
        IAuditRecorder auditRecorder)
    {
        _dbContext = dbContext;
        _fileStorage = fileStorage;
        _malwareScanner = malwareScanner;
        _auditRecorder = auditRecorder;
    }

    public async Task<ReportUploadResult> UploadAsync(
        Guid ownerUserId,
        Guid surveyId,
        string description,
        IReadOnlyCollection<ReportUploadFile> files,
        CancellationToken cancellationToken = default)
    {
        if (files.Count == 0)
        {
            return new ReportUploadResult(false, null, "At least one file is required.");
        }

        var totalLength = files.Sum(file => file.Length);
        if (totalLength > MaxReportBytes)
        {
            return new ReportUploadResult(false, null, "The report exceeds 100 MB.");
        }
        if (files.Any(file => file.Length <= 0 || file.Length > MaxFileBytes))
        {
            return new ReportUploadResult(false, null, "A file is empty or exceeds 25 MB.");
        }

        await using var transaction = await _dbContext.Database.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""SELECT "id" FROM "surveys" WHERE "id" = {surveyId} FOR UPDATE""",
            cancellationToken);
        await _dbContext.Database.ExecuteSqlInterpolatedAsync(
            $"""
            SELECT "id"
            FROM "reports"
            WHERE "survey_id" = {surveyId} AND "owner_user_id" = {ownerUserId}
            FOR UPDATE
            """,
            cancellationToken);

        var survey = await _dbContext.Surveys
            .Include(item => item.Participants)
            .SingleOrDefaultAsync(item => item.Id == surveyId, cancellationToken);
        if (survey is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ReportUploadResult(false, null, "Survey not found.");
        }
        if (survey.Status != SurveyStatus.Open)
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ReportUploadResult(false, null, "Survey is closed.");
        }
        if (!survey.Participants.Any(participant => participant.UserId == ownerUserId))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ReportUploadResult(false, null, "User is not a survey participant.");
        }

        var report = await _dbContext.Reports
            .Include(item => item.Files)
            .SingleOrDefaultAsync(
                item => item.SurveyId == surveyId && item.OwnerUserId == ownerUserId,
                cancellationToken);
        if (report is not null &&
            (RetentionPolicy.IsExpired(report.ExpiresAtUtc, DateTimeOffset.UtcNow) ||
             report.Status == ReportStatus.Expired))
        {
            await transaction.RollbackAsync(cancellationToken);
            return new ReportUploadResult(false, report.Id, "The report retention period has expired.");
        }
        if (report is null)
        {
            report = new Report(surveyId, ownerUserId, description, DateTimeOffset.UtcNow);
            _dbContext.Reports.Add(report);
        }

        var activeStorageKeys = new List<string>();
        try
        {
            foreach (var upload in files)
            {
                if (!IsAllowedExtension(upload.OriginalName))
                {
                    await transaction.RollbackAsync(cancellationToken);
                    await DeleteKeysAsync(activeStorageKeys, cancellationToken);
                    return new ReportUploadResult(false, report.Id, "File type is not allowed.");
                }

                var storageKey = Guid.NewGuid().ToString("N");
                var quarantined = await _fileStorage.WriteToQuarantineAsync(
                    upload.Content,
                    storageKey,
                    cancellationToken);

                var validatedMediaType = ValidateFileSignature(upload.OriginalName, quarantined.AbsolutePath);
                if (validatedMediaType is null)
                {
                    await _fileStorage.DeleteAsync(storageKey, cancellationToken);
                    await transaction.RollbackAsync(cancellationToken);
                    await DeleteKeysAsync(activeStorageKeys, cancellationToken);
                    return new ReportUploadResult(false, report.Id, "File signature is invalid.");
                }

                var scan = await _malwareScanner.ScanAsync(
                    quarantined.AbsolutePath,
                    cancellationToken);
                if (scan.Status != MalwareScanStatus.Clean)
                {
                    await _fileStorage.DeleteAsync(storageKey, cancellationToken);
                    await transaction.RollbackAsync(cancellationToken);
                    await DeleteKeysAsync(activeStorageKeys, cancellationToken);
                    return new ReportUploadResult(false, report.Id,
                        scan.Status == MalwareScanStatus.Infected
                            ? "A malware signature was detected."
                            : "The malware scanner is unavailable.");
                }

                await _fileStorage.MoveToActiveAsync(storageKey, cancellationToken);
                activeStorageKeys.Add(storageKey);

                var hash = await ComputeSha256Async(quarantined.AbsolutePath, cancellationToken);
                var uploadedFile = new UploadedFile(
                    report.Id,
                    upload.OriginalName,
                    storageKey,
                    quarantined.Length,
                    upload.CandidateMediaType,
                    DateTimeOffset.UtcNow);
                uploadedFile.MarkQuarantined();
                uploadedFile.MarkStored(validatedMediaType, hash, DateTimeOffset.UtcNow);
                report.Files.Add(uploadedFile);
            }

            var uploadTime = DateTimeOffset.UtcNow;
            report.MarkUploaded(uploadTime);
            await _dbContext.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await _auditRecorder.RecordAsync(
                new AuditRecord(
                    ownerUserId,
                    AuditActions.ReportCreated,
                    "Report",
                    report.Id.ToString(),
                    "Succeeded",
                    new Dictionary<string, string?> { ["file_count"] = files.Count.ToString() }),
                cancellationToken);
            return new ReportUploadResult(true, report.Id, null);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            await DeleteKeysAsync(activeStorageKeys, cancellationToken);
            throw;
        }
    }

    private async Task DeleteKeysAsync(
        IReadOnlyCollection<string> storageKeys,
        CancellationToken cancellationToken)
    {
        foreach (var storageKey in storageKeys)
        {
            await _fileStorage.DeleteAsync(storageKey, cancellationToken);
        }
    }

    private static bool IsAllowedExtension(string originalName)
    {
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        return extension is ".pdf" or ".jpg" or ".jpeg" or ".png" or ".docx" or ".xlsx";
    }

    private static string? ValidateFileSignature(string originalName, string absolutePath)
    {
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        using var stream = File.OpenRead(absolutePath);
        Span<byte> header = stackalloc byte[8];
        var read = stream.Read(header);
        if (read < header.Length)
        {
            header = header[..read];
        }

        if (extension == ".pdf")
        {
            return header.Length >= 5 &&
                   header[..5].SequenceEqual("%PDF-"u8)
                ? "application/pdf"
                : null;
        }
        if (extension is ".jpg" or ".jpeg")
        {
            return header.Length >= 3 &&
                   header[0] == 0xFF &&
                   header[1] == 0xD8 &&
                   header[2] == 0xFF
                ? "image/jpeg"
                : null;
        }
        if (extension == ".png")
        {
            return header.Length >= 8 &&
                   header.SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })
                ? "image/png"
                : null;
        }
        if (extension is ".docx" or ".xlsx")
        {
            return ValidateOfficeZip(extension, absolutePath);
        }

        return null;
    }

    private static string? ValidateOfficeZip(string extension, string absolutePath)
    {
        try
        {
            using var archive = ZipFile.OpenRead(absolutePath);
            if (archive.Entries.Count > 10_000)
            {
                return null;
            }

            long uncompressedBytes = 0;
            foreach (var entry in archive.Entries)
            {
                uncompressedBytes += entry.Length;
                if (uncompressedBytes > 256 * 1024 * 1024)
                {
                    return null;
                }
            }

            var hasContentTypes = archive.Entries.Any(entry =>
                entry.FullName.Equals("[Content_Types].xml", StringComparison.OrdinalIgnoreCase));
            var hasDocument = extension == ".docx"
                ? archive.Entries.Any(entry =>
                    entry.FullName.Equals("word/document.xml", StringComparison.OrdinalIgnoreCase))
                : archive.Entries.Any(entry =>
                    entry.FullName.Equals("xl/workbook.xml", StringComparison.OrdinalIgnoreCase));
            if (!hasContentTypes || !hasDocument)
            {
                return null;
            }

            return extension == ".docx"
                ? "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                : "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
        }
        catch
        {
            return null;
        }
    }

    private static async Task<string> ComputeSha256Async(
        string absolutePath,
        CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(absolutePath);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
