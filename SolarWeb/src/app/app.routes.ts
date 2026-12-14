import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'module' },
  {
    path: 'module',
    title: 'Module – Solarplaner',
    loadComponent: () => import('./panels/panels-page').then((m) => m.PanelsPage),
  },
  {
    path: 'projekte',
    title: 'Projekte – Solarplaner',
    loadComponent: () => import('./projects/projects-page').then((m) => m.ProjectsPage),
  },
  {
    path: 'projekte/:id',
    title: 'Projekt – Solarplaner',
    loadComponent: () => import('./projects/project-page').then((m) => m.ProjectPage),
  },
];
