import { CurrencyPipe, DatePipe } from '@angular/common';
import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Observable, concat, toArray } from 'rxjs';

import { mensajeError } from '../../../shared/http-error';
import { EscanerQr } from '../../components/escaner-qr/escaner-qr';
import { PasajeroViaje, ReporteViaje, ViajeChofer } from '../../models/operacion-bus.model';
import { OperacionBusApiService } from '../../services/operacion-bus-api.service';

/** Hoja de ruta de un viaje: validación de boletos y control de abordaje. */
@Component({
  selector: 'app-viaje-detalle',
  standalone: true,
  imports: [CurrencyPipe, DatePipe, RouterLink, EscanerQr],
  templateUrl: './viaje-detalle.html'
})
export class ViajeDetalle implements OnInit {
  private readonly api = inject(OperacionBusApiService);
  private readonly id = Number(inject(ActivatedRoute).snapshot.paramMap.get('id'));

  readonly viaje = signal<ViajeChofer | null>(null);
  readonly pasajeros = signal<PasajeroViaje[]>([]);
  readonly reporte = signal<ReporteViaje | null>(null);
  readonly cargando = signal(true);
  readonly ocupado = signal(false);
  readonly error = signal('');
  readonly resultado = signal<{ aceptado: boolean; mensaje: string } | null>(null);

  readonly enCurso = computed(() => this.viaje()?.estado === 'EN_CURSO');
  readonly porIniciar = computed(() => ['PROGRAMADO', 'ABIERTO'].includes(this.viaje()?.estado ?? ''));
  readonly abordados = computed(() =>
    this.pasajeros().filter(p => p.estadoAbordaje === 'ABORDADO' || p.estadoAbordaje === 'LIBERADO').length);
  readonly noAbordaron = computed(() =>
    this.pasajeros().filter(p => p.estadoAbordaje === 'NO_PRESENTADO').length);
  readonly aBordo = computed(() => this.pasajeros().filter(p => p.estadoAbordaje === 'ABORDADO'));

  ngOnInit(): void {
    this.cargar();
  }

  cargar(): void {
    this.api.historial().subscribe({
      next: viajes => {
        const viaje = viajes.find(v => v.viajeId === this.id) ?? null;
        this.viaje.set(viaje);
        if (!viaje) {
          this.error.set('El viaje no existe o no está asignado a tu usuario.');
          this.cargando.set(false);
          return;
        }
        this.cargarPasajeros(viaje);
      },
      error: e => this.fallo(e)
    });
  }

  validar(codigo: string): void {
    const token = codigo.trim();
    if (!token || this.ocupado()) return;

    this.ocupado.set(true);
    this.resultado.set(null);
    this.api.validarQr(this.id, token).subscribe({
      next: ocupacion => {
        const p = this.pasajeros().find(x => x.ventaAsientoId === ocupacion.ventaAsientoId);
        this.resultado.set({
          aceptado: true,
          mensaje: p ? `${p.pasajero}, asiento ${p.numeroAsiento}.` : 'Abordaje registrado.'
        });
        this.ocupado.set(false);
        this.cargar();
      },
      error: e => {
        this.resultado.set({ aceptado: false, mensaje: mensajeError(e, 'No se pudo validar el boleto.') });
        this.ocupado.set(false);
      }
    });
  }

  iniciar(): void {
    if (confirm('¿Iniciar el viaje?')) this.ejecutar(this.api.iniciar(this.id));
  }

  finalizar(): void {
    if (confirm('¿Finalizar el viaje? Los pasajeros sin registro quedarán como "no abordó".')) {
      this.ejecutar(this.api.finalizar(this.id));
    }
  }

  abordar(p: PasajeroViaje): void {
    if (confirm(`¿Confirmas la identidad de ${p.pasajero} (${p.documento}) sin leer su QR?`)) {
      this.ejecutar(this.api.abordar(this.id, p.ventaAsientoId));
    }
  }

  noAbordo(p: PasajeroViaje): void {
    this.ejecutar(this.api.noAbordo(this.id, p.ventaAsientoId));
  }

  descenso(p: PasajeroViaje): void {
    this.ejecutar(this.api.descenso(this.id, p.ocupacionId!, p.destinoRutaParadaId));
  }

  descensoDeTodos(): void {
    if (!confirm('¿Registrar el descenso de todos los pasajeros a bordo en su destino?')) return;
    // En orden y de uno en uno; si uno falla, se detiene y se recarga la lista.
    this.ejecutar(concat(...this.aBordo().map(p =>
      this.api.descenso(this.id, p.ocupacionId!, p.destinoRutaParadaId))).pipe(toArray()));
  }

  private ejecutar(accion: Observable<unknown>): void {
    this.ocupado.set(true);
    this.error.set('');
    this.resultado.set(null);
    accion.subscribe({
      next: () => {
        this.ocupado.set(false);
        this.cargar();
      },
      error: e => {
        this.ocupado.set(false);
        this.error.set(mensajeError(e));
        this.cargar();
      }
    });
  }

  private cargarPasajeros(viaje: ViajeChofer): void {
    this.api.pasajeros(this.id).subscribe({
      next: pasajeros => {
        this.pasajeros.set(pasajeros);
        this.cargando.set(false);
      },
      error: e => this.fallo(e)
    });

    if (viaje.estado === 'FINALIZADO') {
      this.api.reporte(this.id).subscribe({
        next: r => this.reporte.set(r),
        error: e => this.fallo(e)
      });
    }
  }

  private fallo(e: unknown): void {
    this.error.set(mensajeError(e, 'No se pudo cargar el viaje.'));
    this.cargando.set(false);
  }
}
