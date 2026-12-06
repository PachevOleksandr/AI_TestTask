namespace ClaimsModule.API.Authentication;

public static class ClaimRoles
{
    public const string Handler = "handler";
    public const string Supervisor = "supervisor";
    public const string Manager = "manager";

    public static bool IsSupported(string role) => role is Handler or Supervisor or Manager;
}
