namespace Meldeplattform.Domain;

public sealed class SurveyParticipant
{
    public Guid SurveyId { get; private init; }
    public Guid UserId { get; private init; }
    public DateTimeOffset AdmittedAtUtc { get; private init; }
    public string AdmissionSource { get; private init; } = string.Empty;

    private SurveyParticipant()
    {
    }

    public SurveyParticipant(Guid surveyId, Guid userId, DateTimeOffset admittedAtUtc, string admissionSource)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(surveyId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(userId, Guid.Empty);
        if (string.IsNullOrWhiteSpace(admissionSource))
        {
            throw new ArgumentException("An admission source is required.", nameof(admissionSource));
        }

        SurveyId = surveyId;
        UserId = userId;
        AdmittedAtUtc = admittedAtUtc.ToUniversalTime();
        AdmissionSource = admissionSource.Trim();
    }
}
