import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { ClaimsApiService } from './claims-api.service';

describe('ClaimsApiService', () => {
  let api: ClaimsApiService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    api = TestBed.inject(ClaimsApiService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('sends paging and non-empty dashboard filters using the API contract names', () => {
    api.listClaims({
      page: 2,
      pageSize: 10,
      status: 'Open',
      dateFrom: '2026-01-01',
      assignedHandlerId: '00000000-0000-0000-0000-000000000001',
      causeOfLossCode: 'FIRE',
      search: 'CLM-2026',
    }).subscribe();

    const request = http.expectOne(value => value.url === '/api/claims');
    expect(request.request.params.get('page')).toBe('2');
    expect(request.request.params.get('pageSize')).toBe('10');
    expect(request.request.params.get('dateFrom')).toBe('2026-01-01');
    expect(request.request.params.get('assignedHandlerId')).toBe('00000000-0000-0000-0000-000000000001');
    expect(request.request.params.get('causeOfLossCode')).toBe('FIRE');
    expect(request.request.params.get('search')).toBe('CLM-2026');
    request.flush({ items: [], page: 2, pageSize: 10, totalCount: 0 });
  });

  it('posts FNOL with the API request shape', () => {
    const payload = {
      policyId: null,
      lossDate: '2026-06-01',
      causeOfLossCode: 'FIRE',
      lossDescription: 'Kitchen fire caused smoke damage.',
      lossLocation: 'Main kitchen',
      estimatedLossAmount: null,
      parties: [],
      riskObjects: [],
      initialReserve: null,
    };
    api.createClaim(payload).subscribe();

    const request = http.expectOne('/api/claims');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual(payload);
    request.flush({ id: 'claim-id', claimNumber: 'CLM-2026-0000001', status: 'Draft', issues: [] });
  });

  it('loads claim subresources using their documented endpoints', () => {
    api.getStatusTransitions('claim-id').subscribe();
    http.expectOne('/api/claims/claim-id/status-transitions').flush({ claimId: 'claim-id', currentStatus: 'Open', validNextStatuses: ['UnderInvestigation'] });
    api.listReserves('claim-id').subscribe();
    http.expectOne('/api/claims/claim-id/reserves').flush({ claimId: 'claim-id', approvedTotal: 0, overrideEnabled: false, overrideReason: null, components: [], transactions: [] });
    api.getReserveHistory('claim-id', 2).subscribe();
    const history = http.expectOne('/api/claims/claim-id/reserves/history?page=2&pageSize=20');
    expect(history.request.method).toBe('GET');
    history.flush({ items: [], page: 2, pageSize: 20, totalCount: 0 });
    api.getAudit('claim-id', 3).subscribe();
    const audit = http.expectOne('/api/claims/claim-id/audit?page=3&pageSize=20');
    audit.flush({ items: [], page: 3, pageSize: 20, totalCount: 0 });
  });

  it('sends party and reserve actions to the claim-scoped API routes', () => {
    api.addParty('claim-id', { role: 'Claimant', partyType: 'Person', firstName: 'A', lastName: 'B', companyName: null, email: null, phone: null }).subscribe();
    const party = http.expectOne('/api/claims/claim-id/parties');
    expect(party.request.method).toBe('POST');
    party.flush({ id: 'party-id' });
    api.approveReserve('claim-id', 'reserve-id').subscribe();
    const approve = http.expectOne('/api/claims/claim-id/reserves/reserve-id/approve');
    expect(approve.request.method).toBe('POST');
    approve.flush({ reserveId: 'reserve-id' });
    api.transitionStatus('claim-id', { toStatus: 'UnderInvestigation' }).subscribe();
    const transition = http.expectOne('/api/claims/claim-id/status');
    expect(transition.request.method).toBe('PUT');
    transition.flush({ claimId: 'claim-id', status: 'UnderInvestigation', validNextStatuses: [] });
    api.retryPosting('claim-id', 'reserve-id').subscribe();
    const retry = http.expectOne('/api/claims/claim-id/reserves/reserve-id/retry-posting');
    expect(retry.request.method).toBe('POST');
    retry.flush({ claimId: 'claim-id', reserveId: 'reserve-id', postingStatus: 'Pending' });
  });

  it('rechecks a claim validation issue using its claim-scoped route', () => {
    api.recheckValidationIssue('claim-id', 'issue-id').subscribe();

    const request = http.expectOne('/api/claims/claim-id/validation-issues/issue-id/recheck');
    expect(request.request.method).toBe('POST');
    request.flush({ issueId: 'issue-id', deleted: true });
  });
});
