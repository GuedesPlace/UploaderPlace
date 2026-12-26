namespace Meldeplattform.Domain;

public sealed class Result
{
    public const int MaxTitleLength = 255;
    public const int MaxContentLength = 100_000;
    public const int MaxWithdrawReasonLength = 2_000;

    public Guid Id { get; private init; } = Guid.NewGuid();
    public Guid SurveyId { get; private init; }
    public string Title { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public ResultStatus Status { get; private set; } = ResultStatus.Draft;
    public Guid CreatedByUserId { get; private init; }
    public Guid? UpdatedByUserId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private init; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public DateTimeOffset? PublishedAtUtc { get; private set; }
    public DateTimeOffset? WithdrawnAtUtc { get; private set; }
    public string? WithdrawReason { get; private set; }
    public uint RowVersion { get; private set; }
    private Result()
    {
    }

    public Result(Guid surveyId, Guid createdByUserId, string title, string content, DateTimeOffset createdAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(surveyId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(createdByUserId, Guid.Empty);
        ValidateText(title, content);

        SurveyId = surveyId;
        CreatedByUserId = createdByUserId;
        Title = title.Trim();
        Content = content;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
    }

    public void MarkReadyForPublication(DateTimeOffset updatedAtUtc)
    {
        if (Status != ResultStatus.Draft)
        {
            throw new InvalidOperationException("Only draft results can be marked ready for publication.");
        }

        Status = ResultStatus.ReadyForPublication;
        UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
    }

    public void Update(string title, string content, Guid updatedByUserId, DateTimeOffset updatedAtUtc)
    {
        if (Status is not ResultStatus.Draft and not ResultStatus.ReadyForPublication)
        {
            throw new InvalidOperationException("Published or withdrawn results cannot be edited.");
        }

        ArgumentOutOfRangeException.ThrowIfEqual(updatedByUserId, Guid.Empty);
        ValidateText(title, content);
        Title = title.Trim();
        Content = content;
        UpdatedByUserId = updatedByUserId;
        UpdatedAtUtc = updatedAtUtc.ToUniversalTime();
    }

    public void Publish(DateTimeOffset publishedAtUtc)
    {
        if (Status is not ResultStatus.ReadyForPublication)
        {
            throw new InvalidOperationException("Only ready results can be published.");
        }

        PublishedAtUtc = publishedAtUtc.ToUniversalTime();
        Status = ResultStatus.Published;
    }

    public void Withdraw(DateTimeOffset withdrawnAtUtc, string reason)
    {
        if (Status != ResultStatus.Published)
        {
            throw new InvalidOperationException("Only published results can be withdrawn.");
        }
        if (string.IsNullOrWhiteSpace(reason))
        {
            throw new ArgumentException("A withdraw reason is required.", nameof(reason));
        }
        if (reason.Trim().Length > MaxWithdrawReasonLength)
        {
            throw new ArgumentException("The withdraw reason is too long.", nameof(reason));
        }

        Status = ResultStatus.Withdrawn;
        WithdrawnAtUtc = withdrawnAtUtc.ToUniversalTime();
        WithdrawReason = reason.Trim();
    }

    private static void ValidateText(string title, string content)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A title is required.", nameof(title));
        }
        if (title.Trim().Length > MaxTitleLength)
        {
            throw new ArgumentException("The title is too long.", nameof(title));
        }
        if (content is null)
        {
            throw new ArgumentException("Content is required.", nameof(content));
        }
        if (content.Length > MaxContentLength)
        {
            throw new ArgumentException("The content is too long.", nameof(content));
        }
    }
}
