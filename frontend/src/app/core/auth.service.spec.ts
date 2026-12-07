import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { AuthService } from './auth.service';
import { MockTokenResponse } from './auth.types';

describe('AuthService', () => {
  let service: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('requests a mock token and keeps the returned role and identity for this tab', async () => {
    const response: MockTokenResponse = {
      accessToken: 'test-token',
      tokenType: 'Bearer',
      expiresInSeconds: 900,
      userId: '00000000-0000-0000-0000-000000000001',
      organisationId: '00000000-0000-0000-0000-000000000002',
      role: 'supervisor',
    };

    const result = new Promise<void>((resolve, reject) => {
      service.switchRole('supervisor').subscribe({ next: () => resolve(), error: reject });
    });
    const request = http.expectOne('/api/testing/mock-token');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ role: 'supervisor' });
    request.flush(response);
    await result;

    expect(service.session()?.role).toBe('supervisor');
    expect(service.session()?.userId).toBe(response.userId);
    expect(JSON.parse(sessionStorage.getItem('claims.auth.session') ?? '{}').accessToken).toBe(
      'test-token',
    );
  });

  it('discards an expired session restored from tab storage', () => {
    sessionStorage.setItem(
      'claims.auth.session',
      JSON.stringify({
        accessToken: 'expired',
        role: 'handler',
        expiresAt: Date.now() - 1,
      }),
    );
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const restored = TestBed.inject(AuthService);

    expect(restored.session()).toBeNull();
    expect(sessionStorage.getItem('claims.auth.session')).toBeNull();
  });
});
