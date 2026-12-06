namespace ClaimsModule.Application.Abstractions;

/// <summary>Trusted identity values obtained from the validated authentication principal.</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
    string Role { get; }
}
