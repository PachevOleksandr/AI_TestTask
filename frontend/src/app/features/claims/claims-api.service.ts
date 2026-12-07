import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { ApiClientService } from '../../core/api-client.service';
import {
  CauseOfLossOption,
  ClaimDetailSummary,
  ClaimListFilter,
  ClaimListItem,
  CreateClaimRequest,
  CreateClaimResult,
  PagedResult,
  PolicySearchResult,
} from './claims.models';

@Injectable({ providedIn: 'root' })
export class ClaimsApiService {
  private readonly api = inject(ApiClientService);

  listClaims(filter: ClaimListFilter) {
    let params = new HttpParams()
      .set('page', filter.page)
      .set('pageSize', filter.pageSize);
    for (const [key, value] of Object.entries(filter)) {
      if (key !== 'page' && key !== 'pageSize' && value) params = params.set(key, value);
    }
    return this.api.get<PagedResult<ClaimListItem>>('claims', params);
  }

  listCauses() {
    return this.api.get<CauseOfLossOption[]>('causes-of-loss');
  }

  searchPolicies(search: string) {
    return this.api.get<PolicySearchResult[]>(
      'policies/search',
      new HttpParams().set('q', search),
    );
  }

  createClaim(request: CreateClaimRequest) {
    return this.api.post<CreateClaimResult, CreateClaimRequest>('claims', request);
  }

  getClaim(claimId: string) {
    return this.api.get<ClaimDetailSummary>(`claims/${encodeURIComponent(claimId)}`);
  }
}
