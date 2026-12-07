import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';
import { MockRole } from '../../core/auth.types';

const roleRank: Record<MockRole, number> = { handler: 1, supervisor: 2, manager: 3 };

export function isFutureLossDate(value: string, today: string): boolean {
  return value.length > 0 && value > today;
}

export const lossDateNotInFuture: ValidatorFn = (
  control: AbstractControl,
): ValidationErrors | null => {
  const today = new Date().toISOString().slice(0, 10);
  return isFutureLossDate(String(control.value ?? ''), today) ? { futureDate: true } : null;
};

export const partyIdentityValidator: ValidatorFn = (control): ValidationErrors | null => {
  const partyType = control.get('partyType')?.value;
  if (partyType === 'Company') {
    return String(control.get('companyName')?.value ?? '').trim().length > 0
      ? null
      : { partyIdentity: 'Enter the company name.' };
  }
  const firstName = String(control.get('firstName')?.value ?? '').trim();
  const lastName = String(control.get('lastName')?.value ?? '').trim();
  return firstName && lastName ? null : { partyIdentity: 'Enter the person’s first and last name.' };
};

export interface InitialReserveEvaluation {
  valid: boolean;
  authorized: boolean;
  autoApproved: boolean;
  requiredRole: MockRole;
}

export function evaluateInitialReserve(
  amount: number,
  componentType: string,
  role: MockRole,
): InitialReserveEvaluation {
  const validComponent = ['Indemnity', 'Expense', 'ALAE', 'SubrogationRecoverable'].includes(componentType);
  const amountValid = Number.isFinite(amount) && amount !== 0 &&
    (amount > 0 ? amount <= 10_000_000 : componentType === 'SubrogationRecoverable');
  const absoluteAmount = Math.abs(amount);
  const requiredRole: MockRole = absoluteAmount <= 10_000 ? 'handler'
    : absoluteAmount <= 100_000 ? 'supervisor' : 'manager';

  return {
    valid: validComponent && amountValid,
    authorized: roleRank[role] >= roleRank[requiredRole],
    autoApproved: absoluteAmount <= 10_000,
    requiredRole,
  };
}
