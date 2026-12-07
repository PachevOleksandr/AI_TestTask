import { Injectable, computed, signal } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class PendingRequestsService {
  private readonly count = signal(0);
  readonly isPending = computed(() => this.count() > 0);

  begin(): void {
    this.count.update((value) => value + 1);
  }
  end(): void {
    this.count.update((value) => Math.max(0, value - 1));
  }
}
