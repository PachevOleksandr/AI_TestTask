import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';
import { authInterceptor } from './auth.interceptor';

describe('authInterceptor', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    sessionStorage.setItem(
      'claims.auth.session',
      JSON.stringify({
        accessToken: 'active-token',
        tokenType: 'Bearer',
        expiresInSeconds: 900,
        userId: '00000000-0000-0000-0000-000000000001',
        organisationId: '00000000-0000-0000-0000-000000000002',
        role: 'handler',
        expiresAt: Date.now() + 60_000,
      }),
    );
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([authInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    http.verify();
    sessionStorage.clear();
  });

  it('adds the bearer token only to API requests', () => {
    const client = TestBed.inject(HttpClient);
    client.get('/api/claims').subscribe();
    client.get('https://storage.example.test/document').subscribe();

    const apiRequest = http.expectOne('/api/claims');
    expect(apiRequest.request.headers.get('Authorization')).toBe('Bearer active-token');
    apiRequest.flush([]);

    const externalRequest = http.expectOne('https://storage.example.test/document');
    expect(externalRequest.request.headers.has('Authorization')).toBe(false);
    externalRequest.flush('file');
  });
});
