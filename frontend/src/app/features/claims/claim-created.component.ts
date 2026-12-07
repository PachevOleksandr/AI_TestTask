import { DatePipe } from '@angular/common';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { catchError, distinctUntilChanged, map, of, switchMap, tap } from 'rxjs';
import { ClaimsApiService } from './claims-api.service';
import { ClaimDetailSummary } from './claims.models';

@Component({
  selector: 'app-claim-created',
  standalone: true,
  imports: [DatePipe, MatButtonModule, RouterLink],
  templateUrl: './claim-created.component.html',
  styleUrl: './claim-created.component.scss',
})
export class ClaimCreatedComponent {
  private readonly route = inject(ActivatedRoute);
  private readonly api = inject(ClaimsApiService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly claim = signal<ClaimDetailSummary | null>(null);
  protected readonly loading = signal(true);
  protected readonly unavailable = signal(false);
  protected readonly submittedClaimNumber = signal<string | null>(history.state?.claimNumber ?? null);

  constructor() {
    this.route.paramMap.pipe(
      map(params => params.get('id')),
      distinctUntilChanged(),
      tap(() => { this.loading.set(true); this.unavailable.set(false); this.claim.set(null); }),
      switchMap(id => id ? this.api.getClaim(id).pipe(
        catchError(() => {
          this.unavailable.set(true);
          return of(null);
        }),
      ) : of(null)),
      takeUntilDestroyed(this.destroyRef),
    ).subscribe(claim => {
      this.claim.set(claim);
      this.loading.set(false);
    });
  }
}
