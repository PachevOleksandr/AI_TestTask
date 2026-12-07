import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { environment } from '../../environments/environment';
import { AuthService } from './auth.service';

export const authInterceptor: HttpInterceptorFn = (request, next) => {
  const baseUrl = new URL(environment.apiBaseUrl, window.location.origin);
  const requestUrl = new URL(request.url, window.location.origin);
  const isApiRequest =
    requestUrl.origin === baseUrl.origin &&
    requestUrl.pathname.startsWith(`${baseUrl.pathname.replace(/\/$/, '')}/`);
  const isTokenRequest = requestUrl.pathname.endsWith('/testing/mock-token');
  const token = inject(AuthService).accessToken;

  if (!isApiRequest || isTokenRequest || !token) return next(request);
  return next(request.clone({ setHeaders: { Authorization: `Bearer ${token}` } }));
};
