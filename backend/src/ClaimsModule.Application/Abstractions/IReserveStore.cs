using ClaimsModule.Application.Claims;

namespace ClaimsModule.Application.Abstractions;

public interface IReserveStore
{
    Task<ReserveCommandResult> CreateAsync(
        CreateReserveCommand command, Guid actorId, string actorRole, DateTimeOffset now, CancellationToken cancellationToken);
    Task<ReserveCommandResult> ApproveAsync(
        Guid claimId, Guid reserveId, Guid actorId, string actorRole, DateTimeOffset now, CancellationToken cancellationToken);
    Task<ReserveCommandResult> RejectAsync(
        Guid claimId, Guid reserveId, string reason, Guid actorId, string actorRole, DateTimeOffset now, CancellationToken cancellationToken);
    Task<ReserveCommandResult> RetractAsync(
        Guid claimId, Guid reserveId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
    Task<ReserveOverrideResult> SetOverrideAsync(
        Guid claimId, string reason, Guid actorId, string actorRole, CancellationToken cancellationToken);
    Task<ReserveListDto?> ListAsync(Guid claimId, CancellationToken cancellationToken);
    Task<PagedResult<ReserveHistoryItemDto>?> GetHistoryAsync(
        Guid claimId, int page, int pageSize, CancellationToken cancellationToken);
}
