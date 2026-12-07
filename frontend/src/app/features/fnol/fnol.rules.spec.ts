import { describe, expect, it } from 'vitest';
import { FormControl, FormGroup } from '@angular/forms';
import { evaluateInitialReserve, isFutureLossDate, partyIdentityValidator } from './fnol.rules';

describe('FNOL rules', () => {
  it('rejects future dates and accepts today or a past loss date', () => {
    expect(isFutureLossDate('2026-04-04', '2026-04-03')).toBe(true);
    expect(isFutureLossDate('2026-04-03', '2026-04-03')).toBe(false);
    expect(isFutureLossDate('2026-04-02', '2026-04-03')).toBe(false);
    expect(isFutureLossDate('', '2026-04-03')).toBe(false);
  });

  it('applies reserve role thresholds at each boundary', () => {
    expect(evaluateInitialReserve(10_000, 'Indemnity', 'handler')).toMatchObject({
      valid: true, requiredRole: 'handler', autoApproved: true, authorized: true,
    });
    expect(evaluateInitialReserve(10_000.01, 'Indemnity', 'handler').authorized).toBe(false);
    expect(evaluateInitialReserve(10_000.01, 'Indemnity', 'supervisor').authorized).toBe(true);
    expect(evaluateInitialReserve(100_000, 'Expense', 'supervisor').authorized).toBe(true);
    expect(evaluateInitialReserve(100_000.01, 'ALAE', 'supervisor').authorized).toBe(false);
    expect(evaluateInitialReserve(100_000.01, 'ALAE', 'manager').authorized).toBe(true);
  });

  it('allows negative values only for recovery and thresholds their absolute amount', () => {
    expect(evaluateInitialReserve(-5_000, 'SubrogationRecoverable', 'handler').valid).toBe(true);
    expect(evaluateInitialReserve(-5_000, 'Indemnity', 'handler').valid).toBe(false);
    expect(evaluateInitialReserve(-20_000, 'SubrogationRecoverable', 'handler').authorized).toBe(false);
  });

  it('requires person names or a company name according to party type', () => {
    const party = new FormGroup({
      partyType: new FormControl('Person'),
      firstName: new FormControl(''),
      lastName: new FormControl(''),
      companyName: new FormControl(''),
    }, { validators: partyIdentityValidator });
    expect(party.hasError('partyIdentity')).toBe(true);
    party.controls.firstName.setValue('Avery');
    party.controls.lastName.setValue('Stone');
    expect(party.hasError('partyIdentity')).toBe(false);
    party.controls.partyType.setValue('Company');
    expect(party.hasError('partyIdentity')).toBe(true);
    party.controls.companyName.setValue('Stone Roofing Ltd');
    expect(party.hasError('partyIdentity')).toBe(false);
  });
});
