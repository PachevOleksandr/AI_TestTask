using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using Xunit;

namespace ClaimsModule.Tests.Application;

public sealed class ClaimPartyCommandHandlerTests
{
    [Fact]
    public async Task Add_party_uses_authenticated_actor_and_returns_created_party()
    {
        var store = new RecordingPartyStore();
        var user = new TestCurrentUser();
        var handler = new AddClaimPartyHandler(store, user);

        var result = await handler.Handle(new AddClaimPartyCommand(Guid.NewGuid(), new CreateClaimParty(
            "Claimant", "Person", "Alex", "Example", null, "alex@example.test", null)), CancellationToken.None);

        Assert.Equal(user.UserId, store.ActorId);
        Assert.Equal("Claimant", result.Role);
        Assert.Equal("Alex", result.FirstName);
    }

    [Fact]
    public async Task Add_party_rejects_unsupported_roles_before_persistence()
    {
        var store = new RecordingPartyStore();
        var validator = new AddClaimPartyCommandValidator();
        var result = await validator.ValidateAsync(new AddClaimPartyCommand(Guid.NewGuid(), new CreateClaimParty(
            "Other", "Person", "Alex", "Example", null, null, null)), TestContext.Current.CancellationToken);

        Assert.Contains(result.Errors, failure => failure.PropertyName == "Party.Role");
        Assert.Null(store.ActorId);
    }

    [Fact]
    public async Task Remove_party_records_actor_and_party_id()
    {
        var store = new RecordingPartyStore();
        var user = new TestCurrentUser();
        var handler = new RemoveClaimPartyHandler(store, user);
        var claimId = Guid.NewGuid();
        var partyId = Guid.NewGuid();

        await handler.Handle(new RemoveClaimPartyCommand(claimId, partyId), CancellationToken.None);

        Assert.Equal(user.UserId, store.ActorId);
        Assert.Equal(claimId, store.ClaimId);
        Assert.Equal(partyId, store.PartyId);
    }

    private sealed class RecordingPartyStore : IClaimPartyStore
    {
        public Guid? ActorId { get; private set; }
        public Guid? ClaimId { get; private set; }
        public Guid? PartyId { get; private set; }

        public Task<ClaimPartyDto> AddAsync(
            Guid claimId, CreateClaimParty party, Guid actorId, CancellationToken cancellationToken)
        {
            ClaimId = claimId;
            ActorId = actorId;
            return Task.FromResult(new ClaimPartyDto(Guid.NewGuid(), party.Role, party.PartyType,
                party.FirstName ?? "", party.LastName ?? "", party.CompanyName, party.Email, party.Phone));
        }

        public Task RemoveAsync(Guid claimId, Guid partyId, Guid actorId, CancellationToken cancellationToken)
        {
            ClaimId = claimId;
            PartyId = partyId;
            ActorId = actorId;
            return Task.CompletedTask;
        }
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public string Role => "handler";
    }
}
