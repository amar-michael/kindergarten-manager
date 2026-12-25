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
    path: 'kindergartens/:kindergartenId/renewal/:schoolYearId',
    title: 'חידוש לשנה הבאה',
    loadComponent: () => import('./pages/renewal/renewal').then((m) => m.RenewalPage),
  },
  {
    path: 'kindergartens/:kindergartenId/registration/:schoolYearId',
    title: 'רישום ומקומות',
    loadComponent: () => import('./pages/registration/registration').then((m) => m.RegistrationPage),
  },
  {
    path: 'sign/:token',
    title: 'טופס רישום',
    loadComponent: () => import('./pages/sign/sign').then((m) => m.SignPage),
  },
  {
    path: 'forms/:formId',
    title: 'טופס רישום',
    loadComponent: () => import('./pages/registration-form/registration-form').then((m) => m.RegistrationFormPage),
  },
  {
    path: 'inquiries',
    title: 'פניות',
    loadComponent: () => import('./pages/inquiries/inquiries').then((m) => m.InquiriesPage),
  },
  {
    path: 'inquiries/:inquiryId',
    title: 'פנייה',
    loadComponent: () => import('./pages/inquiry/inquiry').then((m) => m.InquiryPage),
  },
  {
    path: 'registrations/:registrationId/form',
    title: 'טופס רישום',
    loadComponent: () => import('./pages/registration-form/registration-form').then((m) => m.RegistrationFormPage),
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
  {
    path: 'settings',
    title: 'הגדרות',
    loadComponent: () => import('./pages/settings/settings').then((m) => m.SettingsPage),
  },
  { path: '**', redirectTo: 'kindergartens' },
];
