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
});
