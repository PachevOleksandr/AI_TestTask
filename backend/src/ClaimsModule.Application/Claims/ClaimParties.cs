using ClaimsModule.Application.Abstractions;
using FluentValidation;
using MediatR;

namespace ClaimsModule.Application.Claims;

public sealed record AddClaimPartyCommand(Guid ClaimId, CreateClaimParty Party) : IRequest<ClaimPartyDto>;
public sealed record RemoveClaimPartyCommand(Guid ClaimId, Guid PartyId) : IRequest<Unit>;

public sealed class AddClaimPartyCommandValidator : AbstractValidator<AddClaimPartyCommand>
{
    private static readonly string[] PartyRoles = ["Claimant", "Insured", "ThirdParty", "Witness", "Attorney"];
    private static readonly string[] PartyTypes = ["Person", "Company"];

    public AddClaimPartyCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.Party).NotNull();
        When(command => command.Party is not null, () =>
        {
            RuleFor(command => command.Party.Role)
                .Must(value => PartyRoles.Contains(value, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Party role is not supported.");
            RuleFor(command => command.Party.PartyType)
                .Must(value => PartyTypes.Contains(value, StringComparer.OrdinalIgnoreCase))
                .WithMessage("Party type is not supported.");
            RuleFor(command => command.Party.FirstName).MaximumLength(255);
            RuleFor(command => command.Party.LastName).MaximumLength(255);
            RuleFor(command => command.Party.CompanyName).MaximumLength(255);
            RuleFor(command => command.Party.Email).MaximumLength(255);
            RuleFor(command => command.Party.Phone).MaximumLength(50);
        });
    }
}

public sealed class RemoveClaimPartyCommandValidator : AbstractValidator<RemoveClaimPartyCommand>
{
    public RemoveClaimPartyCommandValidator()
    {
        RuleFor(command => command.ClaimId).NotEmpty();
        RuleFor(command => command.PartyId).NotEmpty();
    }
}

public sealed class AddClaimPartyHandler(IClaimPartyStore store, ICurrentUser currentUser)
    : IRequestHandler<AddClaimPartyCommand, ClaimPartyDto>
{
    public Task<ClaimPartyDto> Handle(AddClaimPartyCommand request, CancellationToken cancellationToken) =>
        store.AddAsync(request.ClaimId, request.Party with
        {
            Role = request.Party.Role.Trim(),
            PartyType = request.Party.PartyType.Trim(),
            FirstName = request.Party.FirstName?.Trim(),
            LastName = request.Party.LastName?.Trim(),
            CompanyName = request.Party.CompanyName?.Trim(),
            Email = request.Party.Email?.Trim(),
            Phone = request.Party.Phone?.Trim()
        }, currentUser.UserId, cancellationToken);
}

public sealed class RemoveClaimPartyHandler(IClaimPartyStore store, ICurrentUser currentUser)
    : IRequestHandler<RemoveClaimPartyCommand, Unit>
{
    public async Task<Unit> Handle(RemoveClaimPartyCommand request, CancellationToken cancellationToken)
    {
        await store.RemoveAsync(request.ClaimId, request.PartyId, currentUser.UserId, cancellationToken);
        return Unit.Value;
    }
}
