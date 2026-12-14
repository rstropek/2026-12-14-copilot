import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'rechner' },
  {
    path: 'rechner',
    title: 'Rechner – Solarplaner',
    loadComponent: () => import('./calculator/calculator-page').then((m) => m.CalculatorPage),
  },
];
