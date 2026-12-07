export const MOCK_ROLES = ['handler', 'supervisor', 'manager'] as const;

export type MockRole = (typeof MOCK_ROLES)[number];

export const MOCK_USER_CHOICES = [
  { role: 'handler', userId: 'c1000000-0000-0000-0000-000000000001', label: 'Test handler' },
  { role: 'supervisor', userId: 'c1000000-0000-0000-0000-000000000002', label: 'Test supervisor' },
  { role: 'manager', userId: 'c1000000-0000-0000-0000-000000000003', label: 'Test manager' },
] as const;

export interface MockTokenResponse {
  accessToken: string;
  tokenType: 'Bearer';
  expiresInSeconds: number;
  userId: string;
  organisationId: string;
  role: MockRole;
}

export interface AuthSession extends MockTokenResponse {
  expiresAt: number;
}
