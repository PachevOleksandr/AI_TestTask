using ClaimsModule.Application.Abstractions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace ClaimsModule.Application.Claims;

public sealed record CreateReserveCommand(Guid ClaimId, string ComponentType, decimal Amount, string Reason)
    : IRequest<ReserveCommandResult>;
public sealed record ApproveReserveCommand(Guid ClaimId, Guid ReserveId) : IRequest<ReserveCommandResult>;
public sealed record RejectReserveCommand(Guid ClaimId, Guid ReserveId, string Reason) : IRequest<ReserveCommandResult>;
public sealed record RetractReserveCommand(Guid ClaimId, Guid ReserveId) : IRequest<ReserveCommandResult>;
public sealed record RetryReservePostingCommand(Guid ClaimId, Guid ReserveId) : IRequest<ReservePostingRetryResult>;
public sealed record ReservePostingRetryResult(Guid ClaimId, Guid ReserveId, string PostingStatus);
public sealed record SetReserveOverrideCommand(Guid ClaimId, string Reason) : IRequest<ReserveOverrideResult>;
public sealed record ListReservesQuery(Guid ClaimId) : IRequest<ReserveListDto?>;
public sealed record GetReserveHistoryQuery(Guid ClaimId, int Page = 1, int PageSize = 20)
    : IRequest<PagedResult<ReserveHistoryItemDto>?>;

public sealed record ReserveCommandResult(
    Guid ReserveId,
    Guid ClaimId,
    Guid ReserveComponentId,
    string ComponentType,
    decimal Amount,
    string Status,
    decimal CurrentBalance,
    decimal ProjectedAggregate,
    bool AggregateLimitExceeded,
    string PostingStatus);

public sealed record ReserveComponentBalanceDto(string ComponentType, decimal CurrentBalance, decimal PendingAmount);
public sealed record ReserveTransactionDto(
    Guid ReserveId,
    Guid ReserveComponentId,
    string ComponentType,
    decimal Amount,
    string Status,
    string Reason,
    Guid SubmittedBy,
    DateTimeOffset SubmittedAt,
    Guid? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    string? RejectionReason,
    string PostingStatus,
    string? PostingJobId);
public sealed record ReserveListDto(
    Guid ClaimId,
    decimal ApprovedTotal,
    bool OverrideEnabled,
    string? OverrideReason,
    IReadOnlyList<ReserveComponentBalanceDto> Components,
    IReadOnlyList<ReserveTransactionDto> Transactions);
public sealed record ReserveHistoryItemDto(
    Guid Id,
    Guid ReserveId,
    Guid ReserveComponentId,
    string ComponentType,
    int ChangeSequence,
    decimal Amount,
    decimal PreviousAmount,
    decimal NewAmount,
    string Status,
    string ChangeReason,
    Guid ChangedBy,
    DateTimeOffset CreatedAt,
    Guid? ApprovedBy,
    DateTimeOffset? ApprovedAt,
    string? RejectionReason,
    string PostingStatus,
    string? PostingJobId);
public sealed record ReserveOverrideResult(Guid ClaimId, bool Enabled, string Reason);

public sealed class CreateReserveCommandValidator : AbstractValidator<CreateReserveCommand>
{
    public CreateReserveCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.ComponentType).NotEmpty().MaximumLength(50);
        RuleFor(command => command.Reason).Must(value => !string.IsNullOrWhiteSpace(value))
            .WithMessage("A reserve reason is required.");
    }
}

public sealed class ApproveReserveCommandValidator : AbstractValidator<ApproveReserveCommand>
{
    public ApproveReserveCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.ReserveId).NotEmpty();
    }
}

public sealed class RejectReserveCommandValidator : AbstractValidator<RejectReserveCommand>
{
    public RejectReserveCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.ReserveId).NotEmpty();
        RuleFor(command => command.Reason).Must(value => !string.IsNullOrWhiteSpace(value))
            .WithMessage("A rejection reason is required.");
    }
}

public sealed class RetractReserveCommandValidator : AbstractValidator<RetractReserveCommand>
{
    public RetractReserveCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.ReserveId).NotEmpty();
    }
}

public sealed class RetryReservePostingCommandValidator : AbstractValidator<RetryReservePostingCommand>
{
    public RetryReservePostingCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.ReserveId).NotEmpty();
    }
}

public sealed class RetryReservePostingHandler(
    IReservePostingOutboxStore outboxStore,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<RetryReservePostingCommand, ReservePostingRetryResult>
{
    public async Task<ReservePostingRetryResult> Handle(
        RetryReservePostingCommand request, CancellationToken cancellationToken)
    {
        await outboxStore.RetryFailedPostingAsync(
            request.ClaimId, request.ReserveId, currentUser.UserId, timeProvider.GetUtcNow(), cancellationToken);
        return new ReservePostingRetryResult(request.ClaimId, request.ReserveId, "Pending");
    }
}

public sealed class SetReserveOverrideCommandValidator : AbstractValidator<SetReserveOverrideCommand>
{
    public SetReserveOverrideCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.Reason).Must(value => !string.IsNullOrWhiteSpace(value))
            .WithMessage("A reserve override reason is required.");
    }
}

public sealed class GetReserveHistoryQueryValidator : AbstractValidator<GetReserveHistoryQuery>
{
    public GetReserveHistoryQueryValidator()
    {
        RuleFor(query => query.ClaimId).NotEmpty();
        RuleFor(query => query.Page).GreaterThanOrEqualTo(1);
        RuleFor(query => query.PageSize).InclusiveBetween(1, 100);
    }
}

public sealed class ReserveWorkflowValidationException(
    IEnumerable<ValidationFailure> errors,
    IReadOnlyList<string>? blockers = null,
    IReadOnlyList<string>? warnings = null) : ValidationException(errors)
{
    public IReadOnlyList<string> Blockers { get; } = blockers ?? [];
    public IReadOnlyList<string> Warnings { get; } = warnings ?? [];
}

public sealed class CreateReserveHandler(IReserveStore store, ICurrentUser user, TimeProvider timeProvider)
    : IRequestHandler<CreateReserveCommand, ReserveCommandResult>
{
    public Task<ReserveCommandResult> Handle(CreateReserveCommand request, CancellationToken cancellationToken) =>
        store.CreateAsync(request with { ComponentType = ClaimsModule.Domain.Claims.ReserveComponents.Normalize(request.ComponentType), Reason = request.Reason.Trim() },
            user.UserId, user.Role, timeProvider.GetUtcNow(), cancellationToken);
}

public sealed class ApproveReserveHandler(IReserveStore store, ICurrentUser user, TimeProvider timeProvider)
    : IRequestHandler<ApproveReserveCommand, ReserveCommandResult>
{
    public Task<ReserveCommandResult> Handle(ApproveReserveCommand request, CancellationToken cancellationToken) =>
        store.ApproveAsync(request.ClaimId, request.ReserveId, user.UserId, user.Role,
            timeProvider.GetUtcNow(), cancellationToken);
}

public sealed class RejectReserveHandler(IReserveStore store, ICurrentUser user, TimeProvider timeProvider)
    : IRequestHandler<RejectReserveCommand, ReserveCommandResult>
{
    public Task<ReserveCommandResult> Handle(RejectReserveCommand request, CancellationToken cancellationToken) =>
        store.RejectAsync(request.ClaimId, request.ReserveId, request.Reason.Trim(), user.UserId, user.Role,
            timeProvider.GetUtcNow(), cancellationToken);
}

public sealed class RetractReserveHandler(IReserveStore store, ICurrentUser user, TimeProvider timeProvider)
    : IRequestHandler<RetractReserveCommand, ReserveCommandResult>
{
    public Task<ReserveCommandResult> Handle(RetractReserveCommand request, CancellationToken cancellationToken) =>
        store.RetractAsync(request.ClaimId, request.ReserveId, user.UserId, timeProvider.GetUtcNow(), cancellationToken);
}

public sealed class SetReserveOverrideHandler(IReserveStore store, ICurrentUser user)
    : IRequestHandler<SetReserveOverrideCommand, ReserveOverrideResult>
{
    public Task<ReserveOverrideResult> Handle(SetReserveOverrideCommand request, CancellationToken cancellationToken) =>
        store.SetOverrideAsync(request.ClaimId, request.Reason.Trim(), user.UserId, user.Role, cancellationToken);
}

public sealed class ListReservesHandler(IReserveStore store)
    : IRequestHandler<ListReservesQuery, ReserveListDto?>
{
    public Task<ReserveListDto?> Handle(ListReservesQuery request, CancellationToken cancellationToken) =>
        store.ListAsync(request.ClaimId, cancellationToken);
}

public sealed class GetReserveHistoryHandler(IReserveStore store)
    : IRequestHandler<GetReserveHistoryQuery, PagedResult<ReserveHistoryItemDto>?>
{
    public Task<PagedResult<ReserveHistoryItemDto>?> Handle(
        GetReserveHistoryQuery request, CancellationToken cancellationToken) =>
        store.GetHistoryAsync(request.ClaimId, request.Page, request.PageSize, cancellationToken);
}
