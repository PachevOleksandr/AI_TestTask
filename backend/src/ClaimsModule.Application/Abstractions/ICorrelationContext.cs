namespace ClaimsModule.Application.Abstractions;

/// <summary>Correlation identifier for the current HTTP request, used by logs and audit events.</summary>
public interface ICorrelationContext
{
    Guid? CorrelationId { get; }
}
