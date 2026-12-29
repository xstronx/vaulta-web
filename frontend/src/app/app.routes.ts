import { Routes } from '@angular/router';
import { requiereSesion, soloInvitados } from './core/autenticacion';

// Cada página se carga al visitarla: Chart.js solo se descarga con el dashboard.
export const routes: Routes = [
  {
    path: 'login',
    canActivate: [soloInvitados],
    title: 'Iniciar sesión · AhorroPersonal',
    loadComponent: () => import('./paginas/acceso').then(m => m.Acceso),
    data: { modo: 'login' },
  },
  {
    path: 'registro',
    canActivate: [soloInvitados],
    title: 'Crear cuenta · AhorroPersonal',
    loadComponent: () => import('./paginas/acceso').then(m => m.Acceso),
    data: { modo: 'registro' },
  },
  {
    path: '',
    canActivate: [requiereSesion],
    loadComponent: () => import('./paginas/marco').then(m => m.Marco),
    children: [
      { path: '', title: 'Resumen · AhorroPersonal', loadComponent: () => import('./paginas/dashboard').then(m => m.Dashboard) },
      { path: 'cuentas', title: 'Cuentas · AhorroPersonal', loadComponent: () => import('./paginas/cuentas').then(m => m.Cuentas) },
      { path: 'cuentas/:id', title: 'Cuenta · AhorroPersonal', loadComponent: () => import('./paginas/cuenta-detalle').then(m => m.CuentaDetalle) },
      {
        path: 'pagos', title: 'Pagos · AhorroPersonal', data: { tipo: 'Pago' },
        loadComponent: () => import('./paginas/operaciones').then(m => m.Operaciones),
      },
      {
        path: 'ingresos', title: 'Ingresos · AhorroPersonal', data: { tipo: 'Ingreso' },
        loadComponent: () => import('./paginas/operaciones').then(m => m.Operaciones),
      },
      { path: 'metas', title: 'Metas · AhorroPersonal', loadComponent: () => import('./paginas/metas').then(m => m.Metas) },
      { path: 'categorias', title: 'Categorías · AhorroPersonal', loadComponent: () => import('./paginas/categorias').then(m => m.Categorias) },
    ],
  },
  { path: '**', redirectTo: '' },
];
