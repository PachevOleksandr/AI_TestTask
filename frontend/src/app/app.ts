import { Component, effect, inject, untracked } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { MatButtonModule } from '@angular/material/button';
import { MatSnackBarModule } from '@angular/material/snack-bar';
import { SlicePipe } from '@angular/common';
import { AuthService } from './core/auth.service';
import { MockRole } from './core/auth.types';
import { PendingRequestsService } from './core/pending-requests.service';

@Component({
  imports: [
    MatButtonModule,
    MatSnackBarModule,
    ReactiveFormsModule,
    RouterLink,
    RouterLinkActive,
    RouterOutlet,
    SlicePipe,
  ],
  selector: 'app-root',
  styleUrl: './app.scss',
  templateUrl: './app.html',
})
export class App {
  protected readonly auth = inject(AuthService);
  protected readonly pending = inject(PendingRequestsService);
  protected readonly roleControl = new FormControl<MockRole>('handler', { nonNullable: true });

  constructor() {
    effect(() => {
      const currentRole = this.auth.role();
      if (currentRole)
        untracked(() => this.roleControl.setValue(currentRole, { emitEvent: false }));
    });
  }

  protected switchRole(): void {
    this.auth.switchRole(this.roleControl.value).subscribe();
  }

  protected signOut(): void {
    this.auth.clearSession();
  }
}
