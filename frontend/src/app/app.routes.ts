import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./features/claims/dashboard.component').then(
      (module) => module.ClaimsDashboardComponent,
    ),
    title: 'Claims',
  },
  {
    path: 'claims/new',
    loadComponent: () => import('./features/fnol/fnol.component').then(
      (module) => module.FnolComponent,
    ),
    title: 'Log a claim',
  },
  {
    path: 'claims/:id',
    loadComponent: () => import('./features/claims/claim-created.component').then(
      (module) => module.ClaimCreatedComponent,
    ),
    title: 'Claim details',
  },
  { path: '**', redirectTo: '' },
];
