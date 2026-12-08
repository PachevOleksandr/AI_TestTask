import { CurrencyPipe, DatePipe, DecimalPipe } from '@angular/common';
import { HttpEventType } from '@angular/common/http';
import { Component, DestroyRef, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { catchError, distinctUntilChanged, map, of, switchMap } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { MockRole } from '../../core/auth.types';
import { ClaimsApiService } from './claims-api.service';
import { isExternalSasDownload } from './document-download';
import {
  ClaimAuditEvent, ClaimDetail, ClaimDocumentDownload, ClaimReserveHistory, ClaimReserveList,
  ClaimStatus, ClaimStatusTransitions, CreatePartyRequest, ReserveHistoryItem, ReserveTransaction,
} from './claims.models';

const roleRank: Record<MockRole, number> = { handler: 1, supervisor: 2, manager: 3 };

@Component({
  selector: 'app-claim-created', standalone: true,
  imports: [CurrencyPipe, DatePipe, DecimalPipe, MatButtonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './claim-created.component.html', styleUrl: './claim-created.component.scss',
})
export class ClaimCreatedComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ClaimsApiService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly auth = inject(AuthService);
  protected readonly claimId = signal('');
  protected readonly submittedClaimNumber = signal<string | null>(globalThis.history.state?.claimNumber ?? null);
  protected readonly claim = signal<ClaimDetail | null>(null);
  protected readonly transitions = signal<ClaimStatusTransitions | null>(null);
  protected readonly reserves = signal<ClaimReserveList | null>(null);
  protected readonly reserveHistory = signal<ClaimReserveHistory | null>(null);
  protected readonly documents = signal<ClaimDocumentDownload[]>([]);
  protected readonly audit = signal<{ items: ClaimAuditEvent[]; page: number; pageSize: number; totalCount: number } | null>(null);
  protected readonly loading = signal(true);
  protected readonly failed = signal(false);
  protected readonly operationError = signal('');
  protected readonly notice = signal('');
  protected readonly activeTab = signal(0);
  protected readonly statusDialog = signal(false);
  protected readonly transitionTarget = signal<ClaimStatus | null>(null);
  protected readonly saving = signal(false);
  protected readonly uploading = signal(false);
  protected readonly uploadProgress = signal(0);
  protected readonly selectedFile = signal<File | null>(null);
  protected readonly auditPage = signal(1);
  protected readonly reserveHistoryPage = signal(1);
  protected readonly signedInUserId = computed(() => this.auth.session()?.userId ?? null);
  protected readonly transitionForm = new FormGroup({
    reasonCode: new FormControl('', { nonNullable: true }),
    liabilityDetermined: new FormControl(false, { nonNullable: true }),
    confirmOpenReserves: new FormControl(false, { nonNullable: true }),
    justificationNote: new FormControl('', { nonNullable: true }),
  });
  protected readonly partyForm = new FormGroup({
    role: new FormControl<'Claimant' | 'Insured' | 'ThirdParty' | 'Witness' | 'Attorney'>('Claimant', { nonNullable: true }),
    partyType: new FormControl<'Person' | 'Company'>('Person', { nonNullable: true }),
    firstName: new FormControl('', { nonNullable: true }), lastName: new FormControl('', { nonNullable: true }),
    companyName: new FormControl('', { nonNullable: true }), email: new FormControl('', { nonNullable: true, validators: [Validators.email] }),
    phone: new FormControl('', { nonNullable: true }),
  });
  protected readonly reserveForm = new FormGroup({
    componentType: new FormControl('Indemnity', { nonNullable: true }),
    amount: new FormControl<number | null>(null, [Validators.required]),
    reason: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
  });
  protected readonly documentType = new FormControl('', { nonNullable: true });
  protected readonly aggregateOverrideReason = new FormControl('', { nonNullable: true });
  protected readonly rejectionReasons = new Map<string, FormControl<string>>();
  protected readonly reserveComponents = ['Indemnity', 'Expense', 'ALAE', 'SubrogationRecoverable'];

  constructor() {
    this.route.paramMap.pipe(
      map(params => params.get('id')),
      distinctUntilChanged(),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(id => {
      if (!id) { this.failed.set(true); this.loading.set(false); return; }
      this.claimId.set(id);
      this.loadAll();
    });
  }

  protected statusLabel(status: ClaimStatus): string { return status.replace(/([a-z])([A-Z])/g, '$1 $2'); }
  protected onTabKeydown(event: KeyboardEvent, index: number): void {
    let target: number | null = null;
    if (event.key === 'ArrowRight') target = (index + 1) % 5;
    if (event.key === 'ArrowLeft') target = (index + 4) % 5;
    if (event.key === 'Home') target = 0;
    if (event.key === 'End') target = 4;
    if (target === null) return;
    event.preventDefault();
    this.activeTab.set(target);
    queueMicrotask(() => globalThis.document.getElementById(`claim-tab-${target}`)?.focus());
  }
  protected beginTransition(status: ClaimStatus): void {
    this.transitionTarget.set(status);
    this.transitionForm.reset({ reasonCode: '', liabilityDetermined: false, confirmOpenReserves: false, justificationNote: '' });
    this.statusDialog.set(true);
  }
  protected cancelTransition(): void { this.statusDialog.set(false); this.transitionTarget.set(null); }
  protected needsReasonCode(): boolean { return ['Withdrawn', 'Reopened'].includes(this.transitionTarget() ?? ''); }
  protected needsLiabilityConfirmation(): boolean {
    return this.claim()?.status === 'UnderInvestigation' && this.transitionTarget() === 'PendingPayment';
  }
  protected needsReserveConfirmation(): boolean {
    return this.transitionTarget() === 'Closed' && (this.reserves()?.components.some(component => component.currentBalance > 0) ?? false);
  }
  protected canSubmitTransition(): boolean {
    const form = this.transitionForm.getRawValue();
    return !this.saving() && (!this.needsReasonCode() || !!form.reasonCode.trim()) &&
      (!this.needsLiabilityConfirmation() || form.liabilityDetermined) &&
      (!this.needsReserveConfirmation() || (!!form.confirmOpenReserves && !!form.justificationNote.trim()));
  }
  protected submitTransition(): void {
    const target = this.transitionTarget();
    if (!target || !this.canSubmitTransition()) return;
    const form = this.transitionForm.getRawValue();
    this.runAction(this.api.transitionStatus(this.claimId(), {
      toStatus: target, reasonCode: form.reasonCode.trim() || undefined,
      liabilityDetermined: form.liabilityDetermined, confirmOpenReserves: form.confirmOpenReserves,
      justificationNote: form.justificationNote.trim() || undefined,
    }), () => { this.statusDialog.set(false); this.loadAll(); this.notice.set(`Claim status changed to ${this.statusLabel(target)}.`); });
  }

  protected acknowledge(issueId: string): void {
    this.runAction(this.api.acknowledgeWarning(this.claimId(), issueId), () => {
      this.loadDetail(); this.notice.set('Warning acknowledgement saved.');
    });
  }
  protected recheckIssue(issueId: string): void {
    this.runAction(this.api.recheckValidationIssue(this.claimId(), issueId), result => {
      this.loadDetail();
      this.notice.set(result.deleted
        ? 'The issue no longer applies and was removed from the claim.'
        : 'The issue still applies to the current claim information.');
    });
  }
  protected addParty(): void {
    this.partyForm.markAllAsTouched();
    if (this.partyForm.invalid || !this.partyIdentityValid()) return;
    const value = this.partyForm.getRawValue();
    const party: CreatePartyRequest = {
      role: value.role, partyType: value.partyType,
      firstName: value.partyType === 'Person' ? value.firstName.trim() : '',
      lastName: value.partyType === 'Person' ? value.lastName.trim() : '',
      companyName: value.partyType === 'Company' ? value.companyName.trim() : null,
      email: value.email.trim() || null, phone: value.phone.trim() || null,
    };
    this.runAction(this.api.addParty(this.claimId(), party), () => { this.partyForm.reset({ role: 'Claimant', partyType: 'Person', firstName: '', lastName: '', companyName: '', email: '', phone: '' }); this.loadDetail(); });
  }
  protected partyIdentityValid(): boolean {
    const value = this.partyForm.getRawValue();
    return value.partyType === 'Company' ? !!value.companyName.trim() : !!value.firstName.trim() && !!value.lastName.trim();
  }
  protected removeParty(partyId: string): void {
    if (!window.confirm('Remove this party from the claim?')) return;
    this.runAction(this.api.removeParty(this.claimId(), partyId), () => this.loadDetail());
  }

  protected submitReserve(): void {
    this.reserveForm.markAllAsTouched();
    const value = this.reserveForm.getRawValue();
    if (this.reserveForm.invalid || value.amount === null || !value.reason.trim()) return;
    this.runAction(this.api.createReserve(this.claimId(), { componentType: value.componentType, amount: value.amount, reason: value.reason.trim() }), () => {
      this.reserveForm.reset({ componentType: 'Indemnity', amount: null, reason: '' });
      this.loadReserves(); this.loadDetail(); this.loadReserveHistory(1);
    });
  }
  protected requiredRole(transaction: ReserveTransaction | ReserveHistoryItem): MockRole {
    const amount = Math.abs(transaction.amount);
    return amount <= 10_000 ? 'handler' : amount <= 100_000 ? 'supervisor' : 'manager';
  }
  protected canDecide(transaction: ReserveTransaction): boolean {
    const role = this.auth.role(); const userId = this.signedInUserId();
    return transaction.status === 'PendingApproval' && !!role && !!userId && userId !== transaction.submittedBy &&
      roleRank[role] >= roleRank[this.requiredRole(transaction)];
  }
  protected canRetract(transaction: ReserveTransaction): boolean {
    return transaction.status === 'PendingApproval' && transaction.submittedBy === this.signedInUserId();
  }
  protected approveReserve(transaction: ReserveTransaction): void {
    if (!this.canDecide(transaction)) return;
    if (!window.confirm(`Approve ${transaction.componentType} reserve ${transaction.amount}?`)) return;
    this.runAction(this.api.approveReserve(this.claimId(), transaction.reserveId), () => this.refreshReserveData());
  }
  protected rejectReserve(transaction: ReserveTransaction): void {
    if (!this.canDecide(transaction)) return;
    const reason = this.rejectionReason(transaction.reserveId).value.trim();
    if (!reason) { this.rejectionReason(transaction.reserveId).markAsTouched(); return; }
    this.runAction(this.api.rejectReserve(this.claimId(), transaction.reserveId, reason), () => this.refreshReserveData());
  }
  protected rejectionReason(reserveId: string): FormControl<string> {
    let control = this.rejectionReasons.get(reserveId);
    if (!control) { control = new FormControl('', { nonNullable: true }); this.rejectionReasons.set(reserveId, control); }
    return control;
  }
  protected retractReserve(transaction: ReserveTransaction): void {
    if (!this.canRetract(transaction) || !window.confirm('Retract this pending reserve request?')) return;
    this.runAction(this.api.retractReserve(this.claimId(), transaction.reserveId), () => this.refreshReserveData());
  }
  protected setReserveOverride(): void {
    const reason = this.aggregateOverrideReason.value.trim();
    if (!reason) { this.aggregateOverrideReason.markAsTouched(); return; }
    this.runAction(this.api.setReserveOverride(this.claimId(), reason), () => {
      this.aggregateOverrideReason.setValue(''); this.loadReserves(); this.loadDetail();
    });
  }
  protected retryPosting(transaction: ReserveTransaction): void {
    if (transaction.postingStatus !== 'Failed' || !window.confirm('Retry this failed GL posting?')) return;
    this.runAction(this.api.retryPosting(this.claimId(), transaction.reserveId), () => this.refreshReserveData());
  }

  protected onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.selectedFile.set(input.files?.[0] ?? null);
  }
  protected uploadDocument(): void {
    const file = this.selectedFile();
    if (!file || this.uploading()) return;
    this.uploading.set(true); this.uploadProgress.set(0); this.operationError.set('');
    this.api.uploadDocument(this.claimId(), file, this.documentType.value).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: event => {
        if (event.type === HttpEventType.UploadProgress) this.uploadProgress.set(event.total ? Math.round(event.loaded * 100 / event.total) : 0);
        if (event.type === HttpEventType.Response) {
          this.uploading.set(false); this.selectedFile.set(null); this.documentType.setValue('');
          this.loadDocuments(); this.loadDetail(); this.notice.set('Document uploaded.');
        }
      },
      error: () => { this.uploading.set(false); this.operationError.set('The document could not be uploaded. Check its type and size, then try again.'); },
    });
  }
  protected openDocument(doc: ClaimDocumentDownload): void {
    if (isExternalSasDownload(doc.downloadUrl)) { window.open(doc.downloadUrl!, '_blank', 'noopener,noreferrer'); return; }
    const newTab = window.open('about:blank', '_blank');
    if (newTab) newTab.opener = null;
    this.api.downloadDocument(this.claimId(), doc.id).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: blob => {
        const url = URL.createObjectURL(blob);
        if (newTab) newTab.location.href = url;
        else { const link = globalThis.document.createElement('a'); link.href = url; link.download = doc.fileName; link.click(); }
        window.setTimeout(() => URL.revokeObjectURL(url), 60_000);
      }, error: () => { newTab?.close(); this.operationError.set('The document could not be downloaded.'); },
    });
  }
  protected pageAudit(page: number): void { this.loadAudit(page); }
  protected pageReserveHistory(page: number): void { this.loadReserveHistory(page); }
  protected totalPages(totalCount: number, pageSize: number): number { return Math.max(1, Math.ceil(totalCount / pageSize)); }
  protected retryLoad(): void { this.loadAll(); }

  private loadAll(): void {
    this.loading.set(true); this.failed.set(false); this.operationError.set('');
    this.loadDetail();
    this.api.getStatusTransitions(this.claimId()).pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.transitions.set(value));
    this.loadReserves(); this.loadDocuments(); this.loadAudit(1); this.loadReserveHistory(1);
  }
  private loadDetail(): void {
    this.api.getClaim(this.claimId()).pipe(catchError(() => { this.failed.set(true); return of(null); }), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => { this.claim.set(value); this.loading.set(false); });
  }
  private loadReserves(): void {
    this.api.listReserves(this.claimId()).pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.reserves.set(value));
  }
  private loadDocuments(): void {
    this.api.getDocuments(this.claimId()).pipe(catchError(() => of([])), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.documents.set(value));
  }
  private loadAudit(page: number): void {
    this.auditPage.set(page);
    this.api.getAudit(this.claimId(), page).pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.audit.set(value));
  }
  private loadReserveHistory(page: number): void {
    this.reserveHistoryPage.set(page);
    this.api.getReserveHistory(this.claimId(), page).pipe(catchError(() => of(null)), takeUntilDestroyed(this.destroyRef))
      .subscribe(value => this.reserveHistory.set(value));
  }
  private refreshReserveData(): void { this.loadReserves(); this.loadReserveHistory(this.reserveHistoryPage()); this.loadDetail(); }
  private runAction<T>(request: import('rxjs').Observable<T>, onSuccess: (result: T) => void): void {
    this.saving.set(true); this.operationError.set(''); this.notice.set('');
    request.pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => { this.saving.set(false); onSuccess(result); },
      error: error => {
        this.saving.set(false);
        const body = error?.error as { detail?: string; title?: string; blockers?: string[]; errors?: Record<string, string[]> } | null;
        const validationMessages = body?.errors ? Object.values(body.errors).flat() : [];
        const messages = [...(body?.blockers ?? []), ...validationMessages].filter(Boolean);
        this.operationError.set(messages.join(' ') || body?.detail || body?.title || 'The request could not be completed. Refresh and try again.');
      },
    });
  }
}
