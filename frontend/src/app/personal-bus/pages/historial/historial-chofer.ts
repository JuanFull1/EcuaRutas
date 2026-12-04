import { DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { mensajeError } from '../../../shared/http-error';
import { ViajeChofer } from '../../models/operacion-bus.model';
import { OperacionBusApiService } from '../../services/operacion-bus-api.service';

@Component({
  selector: 'app-historial-chofer',
  standalone: true,
  imports: [DatePipe, RouterLink],
  templateUrl: './historial-chofer.html'
})
export class HistorialChofer implements OnInit {
  private readonly api = inject(OperacionBusApiService);

  private readonly viajes = signal<ViajeChofer[]>([]);
  readonly filtroEstado = signal('');
  readonly filtrados = computed(() =>
    this.viajes().filter(v => !this.filtroEstado() || v.estado === this.filtroEstado()));
  readonly cargando = signal(true);
  readonly error = signal('');

  ngOnInit(): void {
    this.api.historial().subscribe({
      next: v => {
        this.viajes.set(v);
        this.cargando.set(false);
      },
      error: e => {
        this.error.set(mensajeError(e, 'No se pudo cargar el historial.'));
        this.cargando.set(false);
      }
    });
  }
}
