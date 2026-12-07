import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, finalize, map, tap } from 'rxjs';
import { ApiClientService } from './api-client.service';
import { AuthSession, MockRole, MockTokenResponse } from './auth.types';

const SESSION_KEY = 'claims.auth.session';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly api = inject(ApiClientService);
  private readonly state = signal<AuthSession | null>(this.restoreSession());

  readonly session = this.state.asReadonly();
  readonly role = computed(() => this.state()?.role ?? null);
  readonly isSwitching = signal(false);

  get accessToken(): string | null {
    const session = this.state();
    if (!session) return null;
    if (session.expiresAt <= Date.now()) {
      this.clearSession();
      return null;
    }
    return session.accessToken;
  }

  switchRole(role: MockRole): Observable<AuthSession> {
    this.isSwitching.set(true);
    return this.api
      .post<MockTokenResponse, { role: MockRole }>('testing/mock-token', { role })
      .pipe(
        map((response) => ({
          ...response,
          expiresAt: Date.now() + response.expiresInSeconds * 1000,
        })),
        tap((session) => this.saveSession(session)),
        finalize(() => this.isSwitching.set(false)),
      );
  }

  clearSession(): void {
    this.state.set(null);
    sessionStorage.removeItem(SESSION_KEY);
  }

  private saveSession(session: AuthSession): void {
    this.state.set(session);
    sessionStorage.setItem(SESSION_KEY, JSON.stringify(session));
  }

  private restoreSession(): AuthSession | null {
    const saved = sessionStorage.getItem(SESSION_KEY);
    if (!saved) return null;
    try {
      const session = JSON.parse(saved) as AuthSession;
      if (!session.accessToken || session.expiresAt <= Date.now()) {
        sessionStorage.removeItem(SESSION_KEY);
        return null;
      }
      return session;
    } catch {
      sessionStorage.removeItem(SESSION_KEY);
      return null;
    }
  }
}
