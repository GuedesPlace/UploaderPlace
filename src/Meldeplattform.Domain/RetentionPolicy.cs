namespace Meldeplattform.Domain;

public static class RetentionPolicy
{
    public const int RetentionMonths = 6;

    public static DateTimeOffset CalculateExpiresAtUtc(DateTimeOffset uploadedAtUtc)
    {
        if (uploadedAtUtc.Offset != TimeSpan.Zero)
        {
            uploadedAtUtc = uploadedAtUtc.ToUniversalTime();
        }

        return uploadedAtUtc.AddMonths(RetentionMonths);
    }

    public static bool IsExpired(DateTimeOffset? expiresAtUtc, DateTimeOffset nowUtc)
    {
        return expiresAtUtc is not null
            && expiresAtUtc.Value.ToUniversalTime() <= nowUtc.ToUniversalTime();
    }
}
