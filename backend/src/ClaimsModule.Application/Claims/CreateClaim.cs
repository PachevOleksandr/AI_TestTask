using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using FluentValidation;
using FluentValidation.Results;
using MediatR;

namespace ClaimsModule.Application.Claims;

public sealed record CreateClaimCommand(
    Guid? PolicyId,
    DateOnly LossDate,
    string? CauseOfLossCode,
    string? LossDescription,
    string? LossLocation,
    decimal? EstimatedLossAmount,
    IReadOnlyList<CreateClaimParty> Parties,
    IReadOnlyList<CreateClaimRiskObject> RiskObjects,
    CreateInitialReserve? InitialReserve) : IRequest<CreateClaimResult>;

public sealed record CreateClaimParty(
    string Role,
    string PartyType,
    string? FirstName,
    string? LastName,
    string? CompanyName,
    string? Email,
    string? Phone);

public sealed record CreateClaimRiskObject(string AssetType, string? Description, string? AssetReference);
public sealed record CreateInitialReserve(string ComponentType, decimal Amount, string? Reason);
public sealed record CreateClaimIssue(string Code, string Severity, string Message);
public sealed record CreateClaimResult(Guid Id, string ClaimNumber, string Status, IReadOnlyList<CreateClaimIssue> Issues);

public sealed class CreateClaimCommandValidator : AbstractValidator<CreateClaimCommand>
{
    private static readonly string[] PartyRoles = ["Claimant", "Insured", "ThirdParty", "Witness", "Attorney"];
    private static readonly string[] PartyTypes = ["Person", "Company"];
    private static readonly string[] AssetTypes = ["Vehicle", "Property", "Person", "Equipment", "Other"];
    private static readonly string[] ReserveComponents = ["Indemnity", "Expense", "ALAE", "SubrogationRecoverable"];

    public CreateClaimCommandValidator()
    {
        RuleFor(command => command.LossDate).NotEqual(default(DateOnly));
        RuleFor(command => command.CauseOfLossCode).MaximumLength(50);
        RuleFor(command => command.Parties).NotNull();
        RuleFor(command => command.RiskObjects).NotNull();
        RuleForEach(command => command.Parties).ChildRules(party =>
        {
            party.RuleFor(value => value.Role).Must(value => PartyRoles.Contains(value, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Party role is not supported.");
            party.RuleFor(value => value.PartyType).Must(value => PartyTypes.Contains(value, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Party type is not supported.");
            party.RuleFor(value => value.FirstName).MaximumLength(255);
            party.RuleFor(value => value.LastName).MaximumLength(255);
            party.RuleFor(value => value.CompanyName).MaximumLength(255);
            party.RuleFor(value => value.Email).MaximumLength(255);
            party.RuleFor(value => value.Phone).MaximumLength(50);
        });
        RuleForEach(command => command.RiskObjects).ChildRules(risk =>
        {
            risk.RuleFor(value => value.AssetType).Must(value => AssetTypes.Contains(value, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Risk object asset type is not supported.");
            risk.RuleFor(value => value.Description).NotEmpty();
            risk.RuleFor(value => value.AssetReference).MaximumLength(255);
        });
        When(command => command.InitialReserve is not null, () =>
        {
            RuleFor(command => command.InitialReserve!.ComponentType)
                .Must(value => ReserveComponents.Contains(value, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Reserve component is not supported.");
            RuleFor(command => command.InitialReserve!.Reason).NotEmpty();
        });
    }
}

public sealed class CreateClaimHandler(
    IReferenceDataReader referenceData,
    IClaimCreationStore claimStore,
    ICurrentUser currentUser,
    TimeProvider timeProvider) : IRequestHandler<CreateClaimCommand, CreateClaimResult>
{
    public async Task<CreateClaimResult> Handle(CreateClaimCommand request, CancellationToken cancellationToken)
    {
        var claimId = Guid.NewGuid();
        var policy = request.PolicyId is { } policyId
            ? await referenceData.FindPolicyAsync(policyId, cancellationToken)
            : null;
        var cause = string.IsNullOrWhiteSpace(request.CauseOfLossCode)
            ? null
            : await referenceData.FindCauseAsync(request.CauseOfLossCode.Trim(), cancellationToken);

        var validationIssues = FnolValidationPolicy.Validate(new FnolValidationRequest
        {
            LossDate = request.LossDate,
            Today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime),
            CauseCodeIsActive = cause?.IsActive == true,
            LossDescription = request.LossDescription,
            HasPolicy = policy is not null,
            PolicyEffectiveDate = policy?.EffectiveDate,
            PolicyExpirationDate = policy?.ExpirationDate,
            RiskObjectCount = request.RiskObjects.Count,
            HasClaimant = request.Parties.Any(party => string.Equals(party.Role, "Claimant", StringComparison.OrdinalIgnoreCase))
        });

        if (request.InitialReserve is not null && policy is null)
        {
            throw new ValidationException([new ValidationFailure(
                "initialReserve", "An initial reserve requires a linked policy.")]);
        }

        var claim = new Claim
        {
            Id = claimId,
            PolicyId = policy?.Id,
            Status = "Draft",
            LossEvent = new LossEvent
            {
                Id = Guid.NewGuid(),
                LossDate = request.LossDate,
                CauseOfLossCode = request.CauseOfLossCode?.Trim() ?? string.Empty,
                Description = request.LossDescription?.Trim() ?? string.Empty,
                LossLocation = request.LossLocation?.Trim() ?? string.Empty,
                EstimatedLossAmount = request.EstimatedLossAmount
            }
        };
        var auditEvents = new List<ClaimAuditEvent>
        {
            new(claimId, "CLAIM_CREATED", "Claim created from FNOL.", currentUser.UserId)
        };

        foreach (var party in request.Parties)
        {
            var partyId = Guid.NewGuid();
            claim.Parties.Add(new ClaimParty
            {
                Id = partyId,
                Role = party.Role,
                PartyType = party.PartyType,
                FirstName = party.FirstName?.Trim() ?? string.Empty,
                LastName = party.LastName?.Trim() ?? string.Empty,
                CompanyName = party.CompanyName?.Trim(),
                Email = party.Email?.Trim(),
                Phone = party.Phone?.Trim()
            });
            auditEvents.Add(new ClaimAuditEvent(claimId, "PARTY_ADDED", "Party added during claim intake.", currentUser.UserId, partyId));
        }

        foreach (var risk in request.RiskObjects)
        {
            claim.RiskObjects.Add(new ClaimRiskObject
            {
                Id = Guid.NewGuid(),
                AssetType = risk.AssetType,
                Description = risk.Description!.Trim(),
                AssetReference = risk.AssetReference?.Trim()
            });
        }

        foreach (var issue in validationIssues)
        {
            claim.ValidationIssues.Add(new ClaimValidationIssue
            {
                Id = Guid.NewGuid(),
                Code = issue.Code,
                Severity = issue.Severity,
                Message = issue.Message
            });
            auditEvents.Add(new ClaimAuditEvent(
                claimId,
                "VALIDATION_ISSUE_RECORDED",
                issue.Message,
                currentUser.UserId,
                NewValues: $"{{\"code\":\"{issue.Code}\",\"severity\":\"{issue.Severity}\"}}"));
        }

        if (request.InitialReserve is { } initialReserve)
        {
            AddInitialReserve(claim, initialReserve, currentUser, auditEvents);
        }

        var year = timeProvider.GetUtcNow().Year;
        await claimStore.CreateAsync(claim, year, auditEvents, cancellationToken);
        return new CreateClaimResult(claim.Id, claim.ClaimNumber, claim.Status,
            validationIssues.Select(issue => new CreateClaimIssue(issue.Code, issue.Severity, issue.Message)).ToArray());
    }

    private static void AddInitialReserve(
        Claim claim,
        CreateInitialReserve input,
        ICurrentUser user,
        ICollection<ClaimAuditEvent> auditEvents)
    {
        var componentType = input.ComponentType.ToLowerInvariant() switch
        {
            "indemnity" => ReserveComponents.Indemnity,
            "expense" => ReserveComponents.Expense,
            "alae" => ReserveComponents.Alae,
            "subrogationrecoverable" => ReserveComponents.SubrogationRecoverable,
            _ => input.ComponentType
        };
        var evaluation = ReserveTransactionPolicy.Evaluate(componentType, input.Amount);
        if (!evaluation.IsValid)
        {
            throw new ValidationException([new ValidationFailure(
                "initialReserve", "Initial reserve transaction is invalid.")]);
        }

        var aggregate = ReserveAggregatePolicy.Evaluate(
            currentApprovedTotal: 0m,
            transactionAmount: input.Amount,
            overrideEnabled: false,
            overrideSetByRole: null,
            overrideReason: null);
        if (!aggregate.IsAllowed)
        {
            throw new ValidationException([new ValidationFailure(
                "initialReserve", "A manager reserve override must be set before exceeding the aggregate reserve limit.")]);
        }

        var canSubmit = evaluation.RequiredRole switch
        {
            ReserveAuthorityRoles.Handler => true,
            ReserveAuthorityRoles.Supervisor => user.Role is ReserveAuthorityRoles.Supervisor or ReserveAuthorityRoles.Manager,
            ReserveAuthorityRoles.Manager => user.Role is ReserveAuthorityRoles.Manager,
            _ => false
        };
        if (!canSubmit)
        {
            throw new UnauthorizedAccessException();
        }

        var component = new ClaimReserveComponent
        {
            Id = Guid.NewGuid(),
            ClaimId = claim.Id,
            ComponentType = componentType,
            CurrentAmount = evaluation.AutoApproved ? input.Amount : 0m
        };
        var historyId = Guid.NewGuid();
        var history = new ReserveHistory
        {
            Id = historyId,
            ReserveTransactionId = historyId,
            ClaimId = claim.Id,
            ReserveComponentId = component.Id,
            ChangeSequence = 1,
            Amount = input.Amount,
            PreviousAmount = 0m,
            NewAmount = evaluation.AutoApproved ? input.Amount : 0m,
            ChangeReason = input.Reason!.Trim(),
            ChangedBy = user.UserId,
            Status = evaluation.AutoApproved ? "Approved" : "PendingApproval",
            ApprovedBy = evaluation.AutoApproved ? user.UserId : null,
            ApprovedAt = evaluation.AutoApproved ? DateTimeOffset.UtcNow : null,
            PostingStatus = "Pending",
            IdempotencyKey = $"Reserve:{historyId}:Change:1"
        };
        component.History.Add(history);
        claim.ReserveComponents.Add(component);
        auditEvents.Add(new ClaimAuditEvent(claim.Id, "RESERVE_CREATED", "Initial reserve submitted from FNOL.", user.UserId, historyId));
        if (evaluation.AutoApproved)
        {
            auditEvents.Add(new ClaimAuditEvent(claim.Id, "RESERVE_AUTO_APPROVED", "Initial reserve was auto-approved.", user.UserId, historyId));
        }
    }
}
