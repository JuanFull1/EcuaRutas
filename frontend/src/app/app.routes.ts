import { Routes } from '@angular/router';

import {
  authGuard
} from './guards/auth.guard';

import {
  roleGuard
} from './guards/role.guard';

import {
  Layout
} from './shared/layout/layout';

export const routes: Routes = [

  {
    path: 'login',

    loadComponent: () =>
      import(
        './auth/login/login'
      )
        .then(
          m => m.Login
        )
  },

  {
    path: 'admin',

    component: Layout,

    canActivate: [
      authGuard,
      roleGuard
    ],

    data: {
      roles: ['ADMIN']
    },

    children: [

      {
        path: 'inicio',

        loadComponent: () =>
          import(
            './admin/inicio/inicio-admin'
          )
            .then(
              m => m.InicioAdmin
            )
      },

      {
        path: 'usuarios',

        loadComponent: () =>
          import(
            './admin/usuarios/usuarios-admin'
          )
            .then(
              m => m.UsuariosAdmin
            )
      },

      {
        path: 'cooperativas',

        loadComponent: () =>
          import(
            './admin/cooperativas/cooperativas-admin'
          )
            .then(
              m => m.CooperativasAdmin
            )
      },

      {
        path: 'roles',

        loadComponent: () =>
          import(
            './admin/roles/roles-admin'
          )
            .then(
              m => m.RolesAdmin
            )
      },

      {
        path: 'lugares',
        loadComponent: () =>
          import('./admin/lugares/lugares-lista')
            .then(m => m.LugaresLista)
      },

      {
        path: 'resoluciones-ant',
        loadComponent: () =>
          import('./admin/resoluciones-ant/resoluciones-ant-lista')
            .then(m => m.ResolucionesAntLista)
      },

      {
        path: 'mapas/lugares',
        loadComponent: () =>
          import('./admin/mapas/lugares/lugares-mapa')
            .then(m => m.LugaresMapa)
      },

      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'inicio'
      }

    ]
  },

  {
    path: 'cooperativas',

    component: Layout,

    canActivate: [
      authGuard,
      roleGuard
    ],

    data: {
      roles: ['COOPERATIVA']
    },

    children: [

      {
        path: 'inicio',

        loadComponent: () =>
          import(
            './cooperativas/inicio/inicio-cooperativa'
          )
            .then(
              m => m.InicioCooperativa
            )
      },

      {
        path: 'configuracion',

        loadComponent: () =>
          import(
            './cooperativas/configuracion/mi-cooperativa'
          )
            .then(
              m => m.MiCooperativa
            )
      },

      {
        path: 'gestion-unidades',

        loadComponent: () =>
          import(
            './cooperativas/gestion-unidades/gestion-unidades'
          )
            .then(
              m => m.GestionUnidades
            )
      },

      {
        path: 'buses/nuevo',

        loadComponent: () =>
          import(
            './cooperativas/buses/bus-formulario'
          )
            .then(
              m => m.BusFormulario
            )
      },

      {
        path: 'buses/:id/editar',

        loadComponent: () =>
          import(
            './cooperativas/buses/bus-formulario'
          )
            .then(
              m => m.BusFormulario
            )
      },

      {
        path: 'buses/:id/asientos',

        loadComponent: () =>
          import(
            './cooperativas/buses/bus-asientos'
          )
            .then(
              m => m.BusAsientos
            )
      },

      {
        path: 'buses',

        loadComponent: () =>
          import(
            './cooperativas/buses/buses-lista'
          )
            .then(
              m => m.BusesLista
            )
      },

      {
        path: 'grupos/nuevo',

        loadComponent: () =>
          import(
            './cooperativas/grupos/grupo-formulario'
          )
            .then(
              m => m.GrupoFormulario
            )
      },

      {
        path: 'grupos/:id/editar',

        loadComponent: () =>
          import(
            './cooperativas/grupos/grupo-formulario'
          )
            .then(
              m => m.GrupoFormulario
            )
      },

      {
        path: 'grupos',

        loadComponent: () =>
          import(
            './cooperativas/grupos/grupos-lista'
          )
            .then(
              m => m.GruposLista
            )
      },

      {
        path: 'plantillas/nueva',

        loadComponent: () =>
          import(
            './cooperativas/plantillas/plantilla-formulario'
          )
            .then(
              m => m.PlantillaFormulario
            )
      },

      {
        path: 'plantillas/:id/disposicion',

        loadComponent: () =>
          import(
            './cooperativas/plantillas/plantilla-formulario'
          )
            .then(
              m => m.PlantillaFormulario
            )
      },

      {
        path: 'tipos-asiento/nuevo',

        loadComponent: () =>
          import(
            './cooperativas/tipos-asiento/tipo-asiento-formulario'
          )
            .then(
              m => m.TipoAsientoFormulario
            )
      },

      {
        path: 'tipos-asiento/:id/editar',

        loadComponent: () =>
          import(
            './cooperativas/tipos-asiento/tipo-asiento-formulario'
          )
            .then(
              m => m.TipoAsientoFormulario
            )
      },

      {
        path: 'tipos-asiento',

        loadComponent: () =>
          import(
            './cooperativas/tipos-asiento/tipos-asiento-lista'
          )
            .then(
              m => m.TiposAsientoLista
            )
      },

      {
        path: 'plantillas',

        loadComponent: () =>
          import(
            './cooperativas/plantillas/plantillas-lista'
          )
            .then(
              m => m.PlantillasLista
            )
      },

      {
        path: 'gestion-transito',

        loadComponent: () =>
          import(
            './cooperativas/gestion-transito/gestion-transito'
          )
            .then(
              m => m.GestionTransito
            )
      },

      {
        path: 'lugares',

        loadComponent: () =>
          import(
            './admin/lugares/lugares-lista'
          )
            .then(
              m => m.LugaresLista
            )
      },

      {
        path: 'rutas',

        loadComponent: () =>
          import(
            './admin/rutas/rutas-lista'
          )
            .then(
              m => m.RutasLista
            )
      },

      {
        path: 'paradas',

        loadComponent: () =>
          import(
            './admin/paradas/paradas-lista'
          )
            .then(
              m => m.ParadasLista
            )
      },

      {
        path: 'mapas/lugares',

        loadComponent: () =>
          import(
            './admin/mapas/lugares/lugares-mapa'
          )
            .then(
              m => m.LugaresMapa
            )
      },

      {
        path: 'mapas/rutas',

        loadComponent: () =>
          import(
            './admin/mapas/rutas/rutas-mapa'
          )
            .then(
              m => m.RutasMapa
            )
      },

      {
        path: 'resoluciones-ant',

        loadComponent: () =>
          import(
            './admin/resoluciones-ant/resoluciones-ant-lista'
          )
            .then(
              m => m.ResolucionesAntLista
            )
      },

      {
        path: 'frecuencias',

        loadComponent: () =>
          import(
            './admin/frecuencias/frecuencias-lista'
          )
            .then(
              m => m.FrecuenciasLista
            )
      },

      {
        path: 'tarifas',

        loadComponent: () =>
          import(
            './admin/tarifas-frecuencia/tarifas-frecuencia-lista'
          )
            .then(
              m => m.TarifasFrecuenciaLista
            )
      },

      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'inicio'
      }

    ]
  },

  {
    path: 'viajes',

    component: Layout,

    canActivate: [
      authGuard,
      roleGuard
    ],

    data: {
      roles: ['COOPERATIVA']
    },

    children: [

      {
        path: '',

        loadChildren: () =>
          import(
            './viajes/viajes.routes'
          )
            .then(
              m => m.VIAJES_ROUTES
            )
      }

    ]
  },

  {
    path: 'ventas',

    component: Layout,

    canActivate: [
      authGuard,
      roleGuard
    ],

    data: {
      roles: ['OFICINISTA']
    },

    children: [

      {
        path: '',

        loadChildren: () =>
          import(
            './ventas/ventas.routes'
          )
            .then(
              m => m.VENTAS_ROUTES
            )
      }

    ]
  },

  {
    path: 'cliente',

    component: Layout,

    canActivate: [
      authGuard,
      roleGuard
    ],

    data: {
      roles: ['CLIENTE']
    },

    children: [

      {
        path: '',

        loadChildren: () =>
          import(
            './cliente/cliente.routes'
          )
            .then(
              m => m.CLIENTE_ROUTES
            )
      }

    ]
  },

  {
    path: 'personal-bus',

    component: Layout,

    canActivate: [
      authGuard,
      roleGuard
    ],

    data: {
      roles: ['BUS']
    },

    children: [

      {
        path: 'inicio',

        loadComponent: () =>
          import(
            './personal-bus/inicio/inicio-personal-bus'
          )
            .then(
              m => m.InicioPersonalBus
            )
      },

      {
        path: '',
        pathMatch: 'full',
        redirectTo: 'inicio'
      }

    ]
  },

  {
    path: '',
    pathMatch: 'full',
    redirectTo: 'login'
  },

  {
    path: '**',
    redirectTo: 'login'
  }

];