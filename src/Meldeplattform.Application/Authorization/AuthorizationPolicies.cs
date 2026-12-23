namespace Meldeplattform.Application.Authorization;

public static class AuthorizationPolicies
{
    public const string Authenticated = "Authenticated";
    public const string ActiveAccount = "ActiveAccount";
    public const string ActiveMfaAccount = "ActiveMfaAccount";
    public const string AdminOnly = "AdminOnly";
    public const string ReporterOnly = "ReporterOnly";
    public const string AdminOrReporter = "AdminOrReporter";
}
