import { HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { ApiClientService } from '../../core/api-client.service';
import {
  CauseOfLossOption,
  ClaimDetailSummary,
  ClaimListFilter,
  ClaimListItem,
  ClaimDetail,
  CreateClaimRequest,
  CreateClaimResult,
  CreatePartyRequest,
  CreateReserveRequest,
  PagedResult,
  PolicySearchResult,
  ClaimStatusTransitions,
  TransitionStatusRequest,
  ClaimReserveList,
  ReserveHistoryItem,
  ReserveActionResult,
  RecheckValidationIssueResult,
  ClaimAuditEvent,
  ClaimDocument,
  ClaimDocumentDownload,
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
    return this.api.get<ClaimDetail>(`claims/${encodeURIComponent(claimId)}`);
  }

  getStatusTransitions(claimId: string) {
    return this.api.get<ClaimStatusTransitions>(`claims/${encodeURIComponent(claimId)}/status-transitions`);
  }

  transitionStatus(claimId: string, request: TransitionStatusRequest) {
    return this.api.put<{ claimId: string; status: string; validNextStatuses: string[] }, TransitionStatusRequest>(
      `claims/${encodeURIComponent(claimId)}/status`, request,
    );
  }

  acknowledgeWarning(claimId: string, issueId: string) {
    return this.api.put<unknown, Record<string, never>>(
      `claims/${encodeURIComponent(claimId)}/validation-issues/${encodeURIComponent(issueId)}/acknowledgement`, {},
    );
  }

  recheckValidationIssue(claimId: string, issueId: string) {
    return this.api.post<RecheckValidationIssueResult, Record<string, never>>(
      `claims/${encodeURIComponent(claimId)}/validation-issues/${encodeURIComponent(issueId)}/recheck`, {},
    );
  }

  addParty(claimId: string, party: CreatePartyRequest) {
    return this.api.post<unknown, CreatePartyRequest>(`claims/${encodeURIComponent(claimId)}/parties`, party);
  }

  removeParty(claimId: string, partyId: string) {
    return this.api.delete(`claims/${encodeURIComponent(claimId)}/parties/${encodeURIComponent(partyId)}`);
  }

  listReserves(claimId: string) {
    return this.api.get<ClaimReserveList>(`claims/${encodeURIComponent(claimId)}/reserves`);
  }

  createReserve(claimId: string, request: CreateReserveRequest) {
    return this.api.post<ReserveActionResult, CreateReserveRequest>(`claims/${encodeURIComponent(claimId)}/reserves`, request);
  }

  getReserveHistory(claimId: string, page = 1, pageSize = 20) {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.api.get<PagedResult<ReserveHistoryItem>>(`claims/${encodeURIComponent(claimId)}/reserves/history`, params);
  }

  approveReserve(claimId: string, reserveId: string) {
    return this.api.post<ReserveActionResult, Record<string, never>>(
      `claims/${encodeURIComponent(claimId)}/reserves/${encodeURIComponent(reserveId)}/approve`, {},
    );
  }

  rejectReserve(claimId: string, reserveId: string, reason: string) {
    return this.api.post<ReserveActionResult, { reason: string }>(
      `claims/${encodeURIComponent(claimId)}/reserves/${encodeURIComponent(reserveId)}/reject`, { reason },
    );
  }

  retractReserve(claimId: string, reserveId: string) {
    return this.api.post<ReserveActionResult, Record<string, never>>(
      `claims/${encodeURIComponent(claimId)}/reserves/${encodeURIComponent(reserveId)}/retract`, {},
    );
  }

  retryPosting(claimId: string, reserveId: string) {
    return this.api.post<{ claimId: string; reserveId: string; postingStatus: string }, Record<string, never>>(
      `claims/${encodeURIComponent(claimId)}/reserves/${encodeURIComponent(reserveId)}/retry-posting`, {},
    );
  }

  setReserveOverride(claimId: string, reason: string) {
    return this.api.put<unknown, { reason: string }>(`claims/${encodeURIComponent(claimId)}/reserve-override`, { reason });
  }

  getDocuments(claimId: string) {
    return this.api.get<ClaimDocumentDownload[]>(`claims/${encodeURIComponent(claimId)}/documents`);
  }

  uploadDocument(claimId: string, file: File, documentType: string) {
    const form = new FormData();
    form.append('file', file, file.name);
    if (documentType) form.append('documentType', documentType);
    return this.api.postFormWithProgress<ClaimDocument>(`claims/${encodeURIComponent(claimId)}/documents`, form);
  }

  downloadDocument(claimId: string, documentId: string) {
    return this.api.getBlob(`claims/${encodeURIComponent(claimId)}/documents/${encodeURIComponent(documentId)}`);
  }

  getAudit(claimId: string, page = 1, pageSize = 20) {
    const params = new HttpParams().set('page', page).set('pageSize', pageSize);
    return this.api.get<PagedResult<ClaimAuditEvent>>(`claims/${encodeURIComponent(claimId)}/audit`, params);
  }
}
