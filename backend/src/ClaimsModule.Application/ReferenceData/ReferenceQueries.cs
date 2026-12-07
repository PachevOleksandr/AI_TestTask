using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using MediatR;

namespace ClaimsModule.Application.ReferenceData;

public sealed record ListActiveCausesQuery : IRequest<IReadOnlyList<CauseOfLossCode>>;
public sealed record SearchPoliciesQuery(string? Search) : IRequest<IReadOnlyList<Policy>>;
public sealed record GetPolicyCoverageQuery(Guid PolicyId) : IRequest<Policy?>;

public sealed class ListActiveCausesHandler(IReferenceDataReader reader)
    : IRequestHandler<ListActiveCausesQuery, IReadOnlyList<CauseOfLossCode>>
{
    public Task<IReadOnlyList<CauseOfLossCode>> Handle(ListActiveCausesQuery request, CancellationToken cancellationToken) =>
        reader.ListActiveCausesAsync(cancellationToken);
}

public sealed class SearchPoliciesHandler(IReferenceDataReader reader)
    : IRequestHandler<SearchPoliciesQuery, IReadOnlyList<Policy>>
{
    public Task<IReadOnlyList<Policy>> Handle(SearchPoliciesQuery request, CancellationToken cancellationToken) =>
        reader.SearchPoliciesAsync(request.Search, cancellationToken);
}

public sealed class GetPolicyCoverageHandler(IReferenceDataReader reader)
    : IRequestHandler<GetPolicyCoverageQuery, Policy?>
{
    public Task<Policy?> Handle(GetPolicyCoverageQuery request, CancellationToken cancellationToken) =>
        reader.GetPolicyWithCoveragesAsync(request.PolicyId, cancellationToken);
}
