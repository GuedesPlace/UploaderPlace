namespace Meldeplattform.Application.Audit;

public static class AuditActions
{
    public const string Login = "auth.login";
    public const string Logout = "auth.logout";
    public const string MfaConfigured = "auth.mfa.configured";
    public const string InvitationCreated = "invitation.create";
    public const string InvitationAccepted = "invitation.accept";
    public const string InvitationRegenerated = "invitation.regenerate";
    public const string AccountActivated = "account.activate";
    public const string AccountDeactivated = "account.deactivate";
    public const string AccountReset = "account.reset";
    public const string GroupMembershipChanged = "group.membership.changed";
    public const string SurveyCreated = "survey.create";
    public const string SurveyParticipantSnapshot = "survey.participant.snapshot";
    public const string ReportCreated = "report.create";
    public const string ReportDownloaded = "report.download";
    public const string FileUploaded = "file.upload";
    public const string FileDeleted = "file.delete";
    public const string ResultCreated = "result.create";
    public const string ResultUpdated = "result.update";
    public const string ResultMarkedReady = "result.mark-ready";
    public const string ResultPublished = "result.publish";
    public const string ResultWithdrawn = "result.withdraw";
    public const string SettingsChanged = "settings.changed";
    public const string RetentionPurged = "retention.purge";
    public const string AuditRetentionPurged = "audit.retention.purge";
}
