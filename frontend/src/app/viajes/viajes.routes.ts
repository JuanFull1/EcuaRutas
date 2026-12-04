import { Routes } from '@angular/router';

export const VIAJES_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'hojas-ruta' },
  {
    path: 'hojas-ruta/nueva',
    loadComponent: () =>
      import('./pages/hoja-ruta-manual/hoja-ruta-manual').then(m => m.HojaRutaManualPagina)
  },
  {
    path: 'hojas-ruta',
    loadComponent: () =>
      import('./pages/hoja-ruta-matriz/hoja-ruta-matriz').then(m => m.HojaRutaMatrizPagina)
  },
  {
    path: 'lista',
    loadComponent: () =>
      import('./pages/viajes-lista/viajes-lista').then(m => m.ViajesLista)
  }
];