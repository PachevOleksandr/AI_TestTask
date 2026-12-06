using ClaimsModule.Persistence.Configurations;
using ClaimsModule.Domain.Claims;
using Xunit;

namespace ClaimsModule.Tests.ReferenceData;

public sealed class ClaimTransitionSeedTests
{
    [Fact]
    public void Seeded_transition_matrix_contains_the_assessment_edges_and_roles()
    {
        var transitions = ReferenceSeedData.StatusTransitions
            .ToDictionary(
                transition => (transition.FromStatus, transition.ToStatus),
                transition => transition.RequiredPermission);

        var expectedEdges = new HashSet<(string From, string To)>
        {
            ("Draft", "Open"),
            ("Open", "UnderInvestigation"),
            ("Open", "PendingPayment"),
            ("Open", "Closed"),
            ("Open", "Withdrawn"),
            ("UnderInvestigation", "Open"),
            ("UnderInvestigation", "PendingPayment"),
            ("UnderInvestigation", "Closed"),
            ("UnderInvestigation", "Withdrawn"),
            ("PendingPayment", "Closed"),
            ("Closed", "Reopened"),
            ("Reopened", "Open")
        };

        Assert.Equal(
            expectedEdges.OrderBy(edge => edge.From).ThenBy(edge => edge.To),
            transitions.Keys.OrderBy(edge => edge.FromStatus).ThenBy(edge => edge.ToStatus));
        Assert.Equal("supervisor|manager", transitions[("Closed", "Reopened")]);
        Assert.Equal("system", transitions[("Reopened", "Open")]);
        Assert.False(transitions.ContainsKey(("Draft", "Closed")));
        Assert.All(
            ReferenceSeedData.StatusTransitions.Where(transition =>
                (transition.FromStatus, transition.ToStatus) is not ("Closed", "Reopened") and not ("Reopened", "Open")),
            transition => Assert.Equal("handler|supervisor|manager", transition.RequiredPermission));
    }

    [Fact]
    public void Valid_next_statuses_respect_the_seeded_role_matrix()
    {
        var handlerOptions = ClaimTransitionPolicy.GetValidNextStatuses(
            ReferenceSeedData.StatusTransitions,
            "Closed",
            "handler");
        var supervisorOptions = ClaimTransitionPolicy.GetValidNextStatuses(
            ReferenceSeedData.StatusTransitions,
            "Closed",
            "supervisor");

        Assert.Empty(handlerOptions);
        Assert.Equal(["Reopened"], supervisorOptions);
    }
}
