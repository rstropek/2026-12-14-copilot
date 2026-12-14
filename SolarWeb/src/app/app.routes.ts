import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'module' },
  {
    path: 'module',
    title: 'Module – Solarplaner',
    loadComponent: () => import('./panels/panels-page').then((m) => m.PanelsPage),
  },
];
