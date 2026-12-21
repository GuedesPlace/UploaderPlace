namespace Meldeplattform.Domain;

public sealed class Result
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public string Title { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public ResultStatus Status { get; private set; } = ResultStatus.Draft;
    public Guid CreatedByUserId { get; private init; }
    public Guid? UpdatedByUserId { get; private set; }
    public DateTimeOffset CreatedAtUtc { get; private init; }
    public DateTimeOffset? UpdatedAtUtc { get; private set; }
    public DateTimeOffset? PublishedAtUtc { get; private set; }
    public DateTimeOffset? WithdrawnAtUtc { get; private set; }
    public uint RowVersion { get; private set; }
    public ICollection<ResultRecipient> Recipients { get; private init; } = new List<ResultRecipient>();

    private Result()
    {
    }

    public Result(Guid createdByUserId, string title, string content, DateTimeOffset createdAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(createdByUserId, Guid.Empty);
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A title is required.", nameof(title));
        }

        CreatedByUserId = createdByUserId;
        Title = title.Trim();
        Content = content;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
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
}
