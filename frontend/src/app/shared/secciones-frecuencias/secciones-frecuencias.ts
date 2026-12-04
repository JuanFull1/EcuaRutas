import { Component, inject } from '@angular/core';
import { Router } from '@angular/router';

/** Pestañas que agrupan la gestión de frecuencias, paradas y valores base. */
@Component({
  selector: 'app-secciones-frecuencias',
  standalone: true,
  template: `
    <nav class="nav nav-tabs mb-3" aria-label="Gestión de frecuencias">
      @for (s of secciones; track s.ruta) {
        <button type="button" class="nav-link" [class.active]="activa(s.ruta)"
                [attr.aria-current]="activa(s.ruta) ? 'page' : null" (click)="abrir(s.ruta)">
          <i [class]="'bi me-1 ' + s.icono" aria-hidden="true"></i>{{ s.titulo }}
        </button>
      }
    </nav>
  `
})
export class SeccionesFrecuencias {
  private readonly router = inject(Router);

  readonly secciones = [
    { titulo: 'Frecuencias', ruta: '/cooperativas/frecuencias', icono: 'bi-clock' },
    { titulo: 'Paradas', ruta: '/cooperativas/paradas', icono: 'bi-signpost' },
    { titulo: 'Valores base', ruta: '/cooperativas/tarifas', icono: 'bi-cash-coin' }
  ];

  activa(ruta: string): boolean {
    return this.router.url.split('?')[0] === ruta;
  }

  abrir(ruta: string): void {
    void this.router.navigateByUrl(ruta);
  }
}
