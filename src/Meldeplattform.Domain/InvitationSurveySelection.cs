namespace Meldeplattform.Domain;

public sealed class InvitationSurveySelection
{
    public Guid InvitationId { get; private init; }
    public Guid SurveyId { get; private init; }

    private InvitationSurveySelection()
    {
    }

    public InvitationSurveySelection(Guid invitationId, Guid surveyId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(invitationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(surveyId, Guid.Empty);
        InvitationId = invitationId;
        SurveyId = surveyId;
    }
}
