namespace Meldeplattform.Domain;

public enum FileStorageStatus
{
    PendingQuarantine = 0,
    Quarantined = 1,
    Stored = 2,
    PendingDelete = 3,
    Deleted = 4,
    Rejected = 5
}
