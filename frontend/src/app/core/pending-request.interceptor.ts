import { HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { finalize } from 'rxjs';
import { PendingRequestsService } from './pending-requests.service';

export const pendingRequestInterceptor: HttpInterceptorFn = (request, next) => {
  const pending = inject(PendingRequestsService);
  pending.begin();
  return next(request).pipe(finalize(() => pending.end()));
};
