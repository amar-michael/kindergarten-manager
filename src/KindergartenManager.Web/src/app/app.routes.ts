import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', redirectTo: 'kindergartens', pathMatch: 'full' },
  {
    path: 'kindergartens',
    title: 'גנים',
    loadComponent: () => import('./pages/kindergarten-list/kindergarten-list').then((m) => m.KindergartenList),
  },
  {
    path: 'kindergartens/:kindergartenId',
    title: 'ילדים',
    loadComponent: () => import('./pages/children-list/children-list').then((m) => m.ChildrenList),
  },
  {
    path: 'children/new',
    title: 'הוספת ילד',
    loadComponent: () => import('./pages/child-form/child-form').then((m) => m.ChildForm),
  },
  {
    path: 'children/:id',
    title: 'כרטיס ילד',
    loadComponent: () => import('./pages/child-details/child-details').then((m) => m.ChildDetailsPage),
  },
  {
    path: 'children/:id/edit',
    title: 'עריכת ילד',
    loadComponent: () => import('./pages/child-form/child-form').then((m) => m.ChildForm),
  },
  { path: '**', redirectTo: 'kindergartens' },
];
