import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { mensajeError } from '../../../shared/http-error';
import { ViajeChofer } from '../../models/operacion-bus.model';
import { OperacionBusApiService } from '../../services/operacion-bus-api.service';

const PENDIENTES = ['PROGRAMADO', 'ABIERTO', 'EN_CURSO'];

/** Viajes por realizar. En modo "validar" entra directo al viaje en curso. */
@Component({
  selector: 'app-mis-viajes',
  standalone: true,
  imports: [DatePipe, RouterLink],
  templateUrl: './mis-viajes.html'
})
export class MisViajes implements OnInit {
  private readonly api = inject(OperacionBusApiService);
  private readonly router = inject(Router);
  readonly modoValidar = inject(ActivatedRoute).snapshot.data['modo'] === 'validar';

  readonly viajes = signal<ViajeChofer[]>([]);
  readonly cargando = signal(true);
  readonly error = signal('');

  ngOnInit(): void {
    this.api.historial().subscribe({
      next: todos => {
        const pendientes = todos.filter(v => PENDIENTES.includes(v.estado)).reverse();
        const enCurso = pendientes.filter(v => v.estado === 'EN_CURSO');
        if (this.modoValidar && enCurso.length === 1) {
          this.router.navigate(['/personal-bus/viajes', enCurso[0].viajeId], { replaceUrl: true });
          return;
        }
        this.viajes.set(pendientes);
        this.cargando.set(false);
      },
      error: e => {
        this.error.set(mensajeError(e, 'No se pudieron cargar tus viajes.'));
        this.cargando.set(false);
      }
    });
  }
}
