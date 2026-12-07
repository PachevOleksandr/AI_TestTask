import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, DestroyRef, computed, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { EMPTY, Subject, catchError, finalize, of, switchMap } from 'rxjs';
import { MOCK_USER_CHOICES } from '../../core/auth.types';
import { AuthService } from '../../core/auth.service';
import { ClaimsApiService } from './claims-api.service';
import { CauseOfLossOption, ClaimListFilter, ClaimListItem, ClaimStatus } from './claims.models';

const STATUS_OPTIONS: { value: ClaimStatus; label: string }[] = [
  { value: 'Draft', label: 'Draft' },
  { value: 'Open', label: 'Open' },
  { value: 'UnderInvestigation', label: 'Under investigation' },
  { value: 'PendingPayment', label: 'Pending payment' },
  { value: 'Closed', label: 'Closed' },
  { value: 'Reopened', label: 'Reopened' },
  { value: 'Withdrawn', label: 'Withdrawn' },
];

@Component({
  selector: 'app-claims-dashboard',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, MatButtonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './dashboard.component.html',
  styleUrl: './dashboard.component.scss',
})
export class ClaimsDashboardComponent {
  private readonly api = inject(ClaimsApiService);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly request$ = new Subject<ClaimListFilter>();

  protected readonly filters = new FormGroup({
    search: new FormControl('', { nonNullable: true }),
    status: new FormControl<ClaimStatus | ''>('', { nonNullable: true }),
    dateFrom: new FormControl('', { nonNullable: true }),
    dateTo: new FormControl('', { nonNullable: true }),
    assignedHandlerId: new FormControl('', { nonNullable: true }),
    causeOfLossCode: new FormControl('', { nonNullable: true }),
    pageSize: new FormControl(20, { nonNullable: true }),
  });
  protected readonly statuses = STATUS_OPTIONS;
  protected readonly handlers = MOCK_USER_CHOICES;
  protected readonly causes = signal<CauseOfLossOption[]>([]);
  protected readonly items = signal<ClaimListItem[]>([]);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  protected readonly totalCount = signal(0);
  protected readonly page = signal(1);
  protected readonly pageSize = signal(20);
  protected readonly totalPages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));
  protected get hasFilters(): boolean {
    const value = this.filters.getRawValue();
    return !!(value.search || value.status || value.dateFrom || value.dateTo || value.assignedHandlerId || value.causeOfLossCode);
  }

  constructor() {
    this.request$.pipe(
      switchMap(filter => {
        this.loading.set(true);
        this.failed.set(false);
        return this.api.listClaims(filter).pipe(
          catchError(() => {
            this.failed.set(true);
            return EMPTY;
          }),
          finalize(() => this.loading.set(false)),
        );
      }),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(result => {
      this.items.set(result.items);
      this.totalCount.set(result.totalCount);
    });

    effect(() => {
      if (this.auth.role()) {
        this.api.listCauses().pipe(
          catchError(() => of([])),
          takeUntilDestroyed(this.destroyRef),
        ).subscribe(causes => this.causes.set(causes));
        this.loadPage(1);
      } else {
        this.items.set([]);
        this.totalCount.set(0);
        this.causes.set([]);
      }
    });
  }

  protected applyFilters(): void {
    this.loadPage(1);
  }

  protected clearFilters(): void {
    this.filters.reset({ search: '', status: '', dateFrom: '', dateTo: '', assignedHandlerId: '', causeOfLossCode: '', pageSize: 20 });
    this.loadPage(1);
  }

  protected previousPage(): void {
    if (this.page() > 1) this.loadPage(this.page() - 1);
  }

  protected nextPage(): void {
    if (this.page() < this.totalPages()) this.loadPage(this.page() + 1);
  }

  protected statusLabel(status: ClaimStatus): string {
    return STATUS_OPTIONS.find(option => option.value === status)?.label ?? status;
  }

  protected openClaim(claimId: string): void {
    this.router.navigate(['/claims', claimId]);
  }

  private loadPage(page: number): void {
    const raw = this.filters.getRawValue();
    this.page.set(page);
    this.pageSize.set(raw.pageSize);
    this.request$.next({
      page,
      pageSize: raw.pageSize,
      status: raw.status,
      dateFrom: raw.dateFrom,
      dateTo: raw.dateTo,
      assignedHandlerId: raw.assignedHandlerId,
      causeOfLossCode: raw.causeOfLossCode,
      search: raw.search.trim(),
    });
  }
}
