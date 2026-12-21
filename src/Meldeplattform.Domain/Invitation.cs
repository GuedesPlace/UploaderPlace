namespace Meldeplattform.Domain;

public sealed class Invitation
{
    public Guid Id { get; private init; } = Guid.NewGuid();
    public Guid UserId { get; private init; }
    public byte[] TokenHash { get; private init; } = [];
    public DateTimeOffset CreatedAtUtc { get; private init; }
    public DateTimeOffset ExpiresAtUtc { get; private init; }
    public DateTimeOffset? UsedAtUtc { get; private set; }
    public Guid IssuerUserId { get; private init; }
    public bool Revoked { get; private set; }

    private Invitation()
    {
    }

    public Invitation(
        Guid userId,
        byte[] tokenHash,
        Guid issuerUserId,
        DateTimeOffset createdAtUtc,
        DateTimeOffset expiresAtUtc)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(issuerUserId, Guid.Empty);
        if (tokenHash.Length != 32)
        {
            throw new ArgumentException("Invitation token hashes must contain 32 bytes.", nameof(tokenHash));
        }
        if (expiresAtUtc <= createdAtUtc)
        {
            throw new ArgumentException("Invitation expiry must follow creation.", nameof(expiresAtUtc));
        }

        UserId = userId;
        TokenHash = tokenHash;
        IssuerUserId = issuerUserId;
        CreatedAtUtc = createdAtUtc.ToUniversalTime();
        ExpiresAtUtc = expiresAtUtc.ToUniversalTime();
    }
}
