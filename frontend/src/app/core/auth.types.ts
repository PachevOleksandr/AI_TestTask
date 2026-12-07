export const MOCK_ROLES = ['handler', 'supervisor', 'manager'] as const;

export type MockRole = (typeof MOCK_ROLES)[number];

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
