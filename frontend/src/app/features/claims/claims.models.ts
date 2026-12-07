export interface ClaimListItem {
  id: string;
  claimNumber: string;
  clientName: string | null;
  policyNumber: string | null;
  lossDate: string;
  status: ClaimStatus;
  totalReserves: number;
}

export type ClaimStatus =
  | 'Draft'
  | 'Open'
  | 'UnderInvestigation'
  | 'PendingPayment'
  | 'Closed'
  | 'Reopened'
  | 'Withdrawn';

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  totalCount: number;
}

export interface ClaimListFilter {
  page: number;
  pageSize: number;
  status?: ClaimStatus | '';
  dateFrom?: string;
  dateTo?: string;
  assignedHandlerId?: string;
  causeOfLossCode?: string;
  search?: string;
}

export interface CauseOfLossOption {
  id: string;
  code: string;
  name: string;
  perilCategory: string;
}

export interface PolicySearchResult {
  id: string;
  policyNumber: string;
  clientName: string;
  effectiveDate: string;
  expirationDate: string;
  status: string;
}

export interface CreateClaimParty {
  role: 'Claimant' | 'Insured' | 'ThirdParty' | 'Witness' | 'Attorney';
  partyType: 'Person' | 'Company';
  firstName: string;
  lastName: string;
  companyName: string | null;
  email: string | null;
  phone: string | null;
}

export interface CreateClaimRiskObject {
  assetType: 'Vehicle' | 'Property' | 'Person' | 'Equipment' | 'Other';
  description: string;
  assetReference: string | null;
}

export interface CreateClaimRequest {
  policyId: string | null;
  lossDate: string;
  causeOfLossCode: string;
  lossDescription: string;
  lossLocation: string;
  estimatedLossAmount: number | null;
  parties: CreateClaimParty[];
  riskObjects: CreateClaimRiskObject[];
  initialReserve: {
    componentType: string;
    amount: number;
    reason: string;
  } | null;
}

export interface CreateClaimResult {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
  issues: { code: string; severity: 'Critical' | 'Warning'; message: string }[];
}

export interface ClaimDetailSummary {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
  policy: { policyNumber: string; clientName: string } | null;
  lossEvent: { lossDate: string; causeOfLossCode: string };
}
