import { Routes } from '@angular/router';
import { Reconciliation } from './pages/reconciliation/reconciliation';

export const routes: Routes = [
  { path: '', component: Reconciliation },
  { path: '**', redirectTo: '' },
];
