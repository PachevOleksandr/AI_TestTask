import { HttpErrorResponse } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { MatSnackBar } from '@angular/material/snack-bar';

interface ApiProblem {
  title?: string;
  detail?: string;
  errors?: Record<string, string[]>;
}

@Injectable({ providedIn: 'root' })
export class ApiErrorService {
  private readonly snackBar = inject(MatSnackBar);

  show(error: HttpErrorResponse): void {
    const problem = error.error as ApiProblem | null;
    const fieldMessage = problem?.errors
      ? Object.values(problem.errors).flat().find(Boolean)
      : undefined;
    const message =
      error.status === 0
        ? 'The claims service could not be reached. Check the API connection and try again.'
        : error.status === 401
          ? 'Your session has expired. Select a role to sign in again.'
          : error.status === 403
            ? 'Your current role cannot perform this action.'
            : (fieldMessage ??
              problem?.detail ??
              problem?.title ??
              'The request could not be completed.');

    this.snackBar.open(message, 'Dismiss', {
      duration: 6500,
      horizontalPosition: 'end',
      verticalPosition: 'top',
    });
  }
}
