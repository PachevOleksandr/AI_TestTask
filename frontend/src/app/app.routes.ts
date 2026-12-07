import { Routes } from '@angular/router';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () =>
      import('./features/workspace/workspace.component').then(
        (module) => module.WorkspaceComponent,
      ),
    title: 'Claims workspace',
  },
  { path: '**', redirectTo: '' },
];
