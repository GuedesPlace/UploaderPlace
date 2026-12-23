namespace Meldeplattform.Domain;

public sealed class InvitationGroupSelection
{
    public Guid InvitationId { get; private init; }
    public Guid ReporterGroupId { get; private init; }

    private InvitationGroupSelection()
    {
    }

    public InvitationGroupSelection(Guid invitationId, Guid reporterGroupId)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(invitationId, Guid.Empty);
        ArgumentOutOfRangeException.ThrowIfEqual(reporterGroupId, Guid.Empty);
        InvitationId = invitationId;
        ReporterGroupId = reporterGroupId;
    }
}
