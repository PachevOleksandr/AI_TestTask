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

export interface ClaimDetail extends Omit<ClaimDetailSummary, 'policy' | 'lossEvent'> {
  assignedHandlerId: string | null;
  policy: { id: string; policyNumber: string; clientName: string; status: string } | null;
  lossEvent: { lossDate: string; causeOfLossCode: string; description: string; lossLocation: string; estimatedLossAmount: number | null };
  parties: ClaimParty[];
  riskObjects: ClaimRiskObject[];
  reserveSummary: ReserveComponentBalance[];
  totalReserves: number;
  documents: ClaimDocument[];
  validationIssues: ClaimValidationIssue[];
  recentAudit: ClaimAuditEvent[];
}

export interface ClaimParty extends CreateClaimParty { id: string }
export interface ClaimRiskObject extends CreateClaimRiskObject { id: string }
export interface ClaimValidationIssue {
  id: string; code: string; severity: 'Critical' | 'Warning'; message: string;
  acknowledgedBy: string | null; acknowledgedAt: string | null;
}
export interface RecheckValidationIssueResult { issueId: string; deleted: boolean }
export interface ClaimAuditEvent {
  id: string; eventType: string; description: string; createdAt: string; triggeredBy: string | null;
  relatedEntityId: string | null; oldValues: string | null; newValues: string | null; correlationId: string | null;
}
export interface ClaimDocument {
  id: string; fileName: string; contentType: string; fileSizeBytes: number; documentType: string | null; downloadUrl?: string | null;
}
export interface PagedResultWithTotal<T> extends PagedResult<T> {}
export interface ClaimStatusTransitions { claimId: string; currentStatus: ClaimStatus; validNextStatuses: ClaimStatus[] }
export interface TransitionStatusRequest {
  toStatus: ClaimStatus; reasonCode?: string; liabilityDetermined?: boolean;
  confirmOpenReserves?: boolean; justificationNote?: string;
}
export interface ClaimReserveList {
  claimId: string; approvedTotal: number; overrideEnabled: boolean; overrideReason: string | null;
  components: ReserveComponentBalance[]; transactions: ReserveTransaction[];
}
export interface ReserveComponentBalance { componentType: string; currentBalance: number; pendingAmount: number }
export interface ReserveTransaction {
  reserveId: string; reserveComponentId: string; componentType: string; amount: number; status: string; reason: string;
  submittedBy: string; submittedAt: string; approvedBy: string | null; approvedAt: string | null;
  rejectionReason: string | null; postingStatus: string; postingJobId: string | null;
}
export interface ReserveHistoryItem extends ReserveTransaction {
  id: string; changeSequence: number; previousAmount: number; newAmount: number; changeReason: string;
  changedBy: string; createdAt: string;
}
export interface ClaimReserveHistory extends PagedResult<ReserveHistoryItem> {}
export interface ClaimDocumentDownload extends ClaimDocument { downloadUrl: string | null }
export interface CreatePartyRequest extends Omit<CreateClaimParty, 'companyName' | 'email' | 'phone'> {
  companyName?: string | null; email?: string | null; phone?: string | null;
}
export interface CreateReserveRequest { componentType: string; amount: number; reason: string }
export interface ReserveActionResult { reserveId: string; status: string; postingStatus: string }
