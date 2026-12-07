import { CommonModule, CurrencyPipe, DatePipe } from '@angular/common';
import { Component, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { catchError, debounceTime, distinctUntilChanged, of, switchMap } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { ClaimsApiService } from '../claims/claims-api.service';
import { CauseOfLossOption, PolicySearchResult } from '../claims/claims.models';
import { evaluateInitialReserve, lossDateNotInFuture, partyIdentityValidator } from './fnol.rules';

type PartyForm = FormGroup<{
  role: FormControl<'Claimant' | 'Insured' | 'ThirdParty' | 'Witness' | 'Attorney'>;
  partyType: FormControl<'Person' | 'Company'>;
  firstName: FormControl<string>; lastName: FormControl<string>; companyName: FormControl<string>;
  email: FormControl<string>; phone: FormControl<string>;
}>;
type RiskForm = FormGroup<{
  assetType: FormControl<'Vehicle' | 'Property' | 'Person' | 'Equipment' | 'Other'>;
  description: FormControl<string>; assetReference: FormControl<string>;
}>;

@Component({
  selector: 'app-fnol', standalone: true,
  imports: [CommonModule, CurrencyPipe, DatePipe, MatButtonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './fnol.component.html', styleUrl: './fnol.component.scss',
})
export class FnolComponent {
  private readonly api = inject(ClaimsApiService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  protected readonly auth = inject(AuthService);
  protected readonly step = signal(0);
  protected readonly causes = signal<CauseOfLossOption[]>([]);
  protected readonly policies = signal<PolicySearchResult[]>([]);
  protected readonly policyQuery = new FormControl('', { nonNullable: true });
  protected readonly selectedPolicy = signal<PolicySearchResult | null>(null);
  protected readonly policySearchFailed = signal(false);
  protected readonly causeLoadFailed = signal(false);
  protected readonly submitting = signal(false);
  protected readonly submitError = signal('');
  protected readonly policyId = new FormControl<string | null>(null);
  protected readonly form = new FormGroup({
    lossDate: new FormControl('', { nonNullable: true, validators: [Validators.required, lossDateNotInFuture] }),
    causeOfLossCode: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    lossDescription: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.minLength(20), Validators.maxLength(2000)] }),
    lossLocation: new FormControl('', { nonNullable: true, validators: [Validators.required, Validators.maxLength(500)] }),
    estimatedLossAmount: new FormControl<number | null>(null, [Validators.min(0)]),
    parties: new FormArray<PartyForm>([]),
    riskObjects: new FormArray<RiskForm>([]),
    reserveEnabled: new FormControl(false, { nonNullable: true }),
    reserveComponent: new FormControl('Indemnity', { nonNullable: true }),
    reserveAmount: new FormControl<number | null>(null),
    reserveReason: new FormControl('', { nonNullable: true }),
    warningsConfirmed: new FormControl(false, { nonNullable: true }),
  });
  protected readonly partyControls = this.form.controls.parties;
  protected readonly riskControls = this.form.controls.riskObjects;
  protected readonly reservePreview = signal<ReturnType<typeof evaluateInitialReserve> | null>(null);

  constructor() {
    effect(() => {
      if (this.auth.role()) this.loadCauses();
    });
    this.policyQuery.valueChanges.pipe(
      debounceTime(250), distinctUntilChanged(),
      switchMap(query => {
        const value = query.trim();
        if (value.length < 2) { this.policies.set([]); return of([]); }
        this.policySearchFailed.set(false);
        return this.api.searchPolicies(value).pipe(catchError(() => { this.policySearchFailed.set(true); return of([]); }));
      }), takeUntilDestroyed(this.destroyRef),
    ).subscribe(results => this.policies.set(results));
    this.route.queryParamMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const policyId = params.get('policyId');
      if (policyId) this.policyId.setValue(policyId);
    });
    this.addParty('Claimant');
    this.form.controls.reserveAmount.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.updateReservePreview());
    this.form.controls.reserveComponent.valueChanges.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(() => this.updateReservePreview());
  }

  protected loadCauses(): void {
    this.causeLoadFailed.set(false);
    this.api.listCauses().pipe(catchError(() => { this.causeLoadFailed.set(true); return of([]); }), takeUntilDestroyed(this.destroyRef))
      .subscribe(items => this.causes.set(items));
  }
  protected choosePolicy(policy: PolicySearchResult): void {
    this.selectedPolicy.set(policy); this.policyId.setValue(policy.id);
    this.policyQuery.setValue(`${policy.policyNumber} — ${policy.clientName}`, { emitEvent: false }); this.policies.set([]);
  }
  protected clearPolicy(): void { this.selectedPolicy.set(null); this.policyId.setValue(null); this.policyQuery.setValue(''); }
  protected continueWithoutPolicy(): void { this.clearPolicy(); }
  protected addParty(role: 'Claimant' | 'Insured' | 'ThirdParty' | 'Witness' | 'Attorney' = 'Insured'): void {
    this.partyControls.push(new FormGroup({
      role: new FormControl(role, { nonNullable: true }), partyType: new FormControl<'Person' | 'Company'>('Person', { nonNullable: true }),
      firstName: new FormControl('', { nonNullable: true }), lastName: new FormControl('', { nonNullable: true }),
      companyName: new FormControl('', { nonNullable: true }), email: new FormControl('', { nonNullable: true }), phone: new FormControl('', { nonNullable: true }),
    }, { validators: partyIdentityValidator }));
  }
  protected removeParty(index: number): void { if (this.partyControls.length > 1) this.partyControls.removeAt(index); }
  protected addRisk(): void {
    this.riskControls.push(new FormGroup({
      assetType: new FormControl<'Vehicle' | 'Property' | 'Person' | 'Equipment' | 'Other'>('Vehicle', { nonNullable: true }),
      description: new FormControl('', { nonNullable: true, validators: [Validators.required] }), assetReference: new FormControl('', { nonNullable: true }),
    }));
  }
  protected removeRisk(index: number): void { this.riskControls.removeAt(index); }
  protected next(): void {
    const controls = this.step() === 0
      ? [this.form.controls.lossDate, this.form.controls.causeOfLossCode, this.form.controls.lossDescription, this.form.controls.lossLocation, this.form.controls.estimatedLossAmount]
      : this.step() === 1 ? [...this.partyControls.controls, ...this.riskControls.controls] : [];
    controls.forEach(control => control.markAllAsTouched());
    if (controls.some(control => control.invalid)) return;
    this.step.update(value => Math.min(2, value + 1));
  }
  protected back(): void { this.step.update(value => Math.max(0, value - 1)); }
  protected policyOutOfPeriod(): boolean {
    const policy = this.selectedPolicy(); const date = this.form.controls.lossDate.value;
    return !!policy && !!date && (date < policy.effectiveDate.slice(0, 10) || date > policy.expirationDate.slice(0, 10));
  }
  protected warnings(): string[] {
    const issues: string[] = [];
    if (!this.selectedPolicy()) issues.push('Policy is unknown or not linked. The claim will require review.');
    if (this.policyOutOfPeriod()) issues.push('The loss date falls outside this policy period.');
    if (!this.partyControls.controls.some(party => party.controls.role.value === 'Claimant')) {
      issues.push('At least one claimant is required before this draft can be opened.');
    }
    if (this.riskControls.length === 0) issues.push('No risk object has been recorded.');
    return issues;
  }
  protected submit(): void {
    if (!this.auth.role()) return;
    const warnings = this.warnings();
    if (warnings.length && !this.form.controls.warningsConfirmed.value) {
      this.form.controls.warningsConfirmed.markAsTouched(); return;
    }
    const reserveEnabled = this.form.controls.reserveEnabled.value;
    const amount = this.form.controls.reserveAmount.value;
    if (reserveEnabled && (!this.selectedPolicy() || amount === null || !this.form.controls.reserveReason.value.trim())) {
      this.submitError.set('An initial reserve requires a linked policy, amount, and reason.'); return;
    }
    if (reserveEnabled && amount !== null && this.reservePreview()?.valid === false) {
      this.submitError.set('The initial reserve amount or component is invalid.'); return;
    }
    if (reserveEnabled && !this.reservePreview()?.authorized) {
      this.submitError.set(`This reserve requires the ${this.reservePreview()?.requiredRole} role.`); return;
    }
    this.submitting.set(true); this.submitError.set('');
    const value = this.form.getRawValue();
    this.api.createClaim({
      policyId: this.policyId.value, lossDate: value.lossDate, causeOfLossCode: value.causeOfLossCode,
      lossDescription: value.lossDescription.trim(), lossLocation: value.lossLocation.trim(), estimatedLossAmount: value.estimatedLossAmount,
      parties: value.parties.map(party => ({ ...party, firstName: party.firstName.trim(), lastName: party.lastName.trim(), companyName: party.companyName.trim() || null, email: party.email.trim() || null, phone: party.phone.trim() || null })),
      riskObjects: value.riskObjects.map(risk => ({ ...risk, description: risk.description.trim(), assetReference: risk.assetReference.trim() || null })),
      initialReserve: reserveEnabled ? { componentType: value.reserveComponent, amount: amount!, reason: value.reserveReason.trim() } : null,
    }).pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: result => { this.submitting.set(false); this.router.navigate(['/claims', result.id], { state: { claimNumber: result.claimNumber } }); },
      error: () => { this.submitting.set(false); this.submitError.set('The claim could not be created. Review the details and try again.'); },
    });
  }
  protected retryCauses(): void { this.loadCauses(); }
  private updateReservePreview(): void {
    const amount = this.form.controls.reserveAmount.value;
    const role = this.auth.role();
    this.reservePreview.set(amount !== null && role ? evaluateInitialReserve(amount, this.form.controls.reserveComponent.value, role) : null);
  }
}
