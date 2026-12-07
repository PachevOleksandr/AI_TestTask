using ClaimsModule.Application.Abstractions;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace ClaimsModule.Application.Claims;

public sealed record TransitionClaimStatusCommand(
    Guid ClaimId,
    string ToStatus,
    string? ReasonCode = null,
    bool LiabilityDetermined = false,
    bool ConfirmOpenReserves = false,
    string? JustificationNote = null) : IRequest<TransitionClaimStatusResult>;

public sealed record TransitionClaimStatusResult(
    Guid ClaimId,
    string Status,
    IReadOnlyList<string> ValidNextStatuses);

public sealed record GetValidClaimStatusTransitionsQuery(Guid ClaimId) : IRequest<ValidClaimStatusTransitionsDto>;
public sealed record ValidClaimStatusTransitionsDto(
    Guid ClaimId,
    string CurrentStatus,
    IReadOnlyList<string> ValidNextStatuses);

public sealed class TransitionClaimStatusCommandValidator : AbstractValidator<TransitionClaimStatusCommand>
{
    public TransitionClaimStatusCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.ToStatus).NotEmpty().MaximumLength(50);
    }
}

public sealed class ClaimWorkflowValidationException : ValidationException
{
    public ClaimWorkflowValidationException(
        IEnumerable<ValidationFailure> errors,
        IReadOnlyList<string> validNextStatuses,
        IReadOnlyList<string>? blockers = null) : base(errors)
    {
        ValidNextStatuses = validNextStatuses;
        Blockers = blockers ?? [];
    }

    public IReadOnlyList<string> ValidNextStatuses { get; }
    public IReadOnlyList<string> Blockers { get; }
}

public sealed class TransitionClaimStatusHandler(IClaimLifecycleStore store, ICurrentUser currentUser)
    : IRequestHandler<TransitionClaimStatusCommand, TransitionClaimStatusResult>
{
    public Task<TransitionClaimStatusResult> Handle(
        TransitionClaimStatusCommand request, CancellationToken cancellationToken) =>
        store.TransitionAsync(request, currentUser.UserId, currentUser.Role, cancellationToken);
}

public sealed class GetValidClaimStatusTransitionsHandler(IClaimLifecycleStore store, ICurrentUser currentUser)
    : IRequestHandler<GetValidClaimStatusTransitionsQuery, ValidClaimStatusTransitionsDto>
{
    public Task<ValidClaimStatusTransitionsDto> Handle(
        GetValidClaimStatusTransitionsQuery request, CancellationToken cancellationToken) =>
        store.GetValidNextStatusesAsync(request.ClaimId, currentUser.Role, cancellationToken);
}
