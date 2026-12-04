import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';

import { Bus, EstadoBus } from '../../models/bus.model';
import { AuthService } from '../../services/auth.service';
import { BusService } from '../../services/bus.service';
import { GrupoBusService } from '../../services/grupo-bus.service';

@Component({
  selector: 'app-buses-lista',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './buses-lista.html',
  styleUrls: ['../../shared/formulario/formulario.css', './buses-lista.css']
})
export class BusesLista implements OnInit {

  private readonly authService = inject(AuthService);
  private readonly busService = inject(BusService);
  private readonly grupoBusService = inject(GrupoBusService);

  readonly estados: EstadoBus[] = ['ACTIVO', 'MANTENIMIENTO', 'INACTIVO'];

  readonly buses = signal<Bus[]>([]);
  private readonly grupos = signal<Record<number, string>>({});
  readonly cargando = signal(false);
  readonly error = signal<string | null>(null);
  readonly filtroEstado = signal<EstadoBus | ''>('');
  readonly errorAccion = signal<string | null>(null);

  nombreGrupo(id: number | null): string {
    return id === null ? 'Sin grupo' : this.grupos()[id] ?? '-';
  }

  ngOnInit(): void {
    this.cargarGrupos();
    this.cargar();
  }

  // Si fallan los nombres, la tabla de buses se muestra igual.
  private cargarGrupos(): void {
    const cooperativaId = this.authService.usuarioActual()?.cooperativaId;
    if (cooperativaId == null) return;

    this.grupoBusService.listar(cooperativaId).subscribe({
      next: grupos => this.grupos.set(Object.fromEntries(grupos.map(g => [g.id, g.nombre]))),
      error: () => this.grupos.set({})
    });
  }

  claseEstado(estado: EstadoBus): string {
    switch (estado) {
      case 'ACTIVO':
        return 'text-bg-success';
      case 'MANTENIMIENTO':
        return 'text-bg-warning';
      default:
        return 'text-bg-secondary';
    }
  }

  cambiarFiltro(valor: string): void {
    this.filtroEstado.set(valor as EstadoBus | '');
    this.cargar();
  }

  darDeBaja(bus: Bus): void {
    if (!confirm(`¿Dar de baja el bus ${bus.numeroInterno} (${bus.placa})?`)) {
      return;
    }

    this.errorAccion.set(null);

    this.busService.darDeBaja(bus.id).subscribe({
      next: () => this.cargar(),
      error: (e: HttpErrorResponse) => {
        this.errorAccion.set(this.mensajeBaja(e));
        setTimeout(() => {
          document.getElementById('error-accion-bus')
            ?.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }, 0);
      }
    });
  }

  private mensajeBaja(e: HttpErrorResponse): string {
    const mensajeServidor = typeof e.error?.mensaje === 'string'
      ? e.error.mensaje.trim()
      : '';
    if (mensajeServidor) return mensajeServidor;

    switch (e.status) {
      case 0:
        return 'No se pudo conectar con el servidor. Verifica tu conexión.';
      case 403:
        return 'No puedes dar de baja un bus de otra cooperativa.';
      case 404:
        return 'El bus ya no existe.';
      default:
        return 'No se pudo dar de baja el bus. Inténtalo de nuevo.';
    }
  }

  cargar(): void {
    const cooperativaId = this.authService.usuarioActual()?.cooperativaId;

    if (cooperativaId == null) {
      this.error.set('Tu usuario no está asociado a una cooperativa.');
      return;
    }

    this.error.set(null);
    this.cargando.set(true);

    this.busService
      .listar(cooperativaId, undefined, this.filtroEstado() || undefined)
      .subscribe({
        next: buses => {
          this.buses.set(buses);
          this.cargando.set(false);
        },
        error: () => {
          this.error.set(
            'No se pudieron cargar los buses. Verifica tu conexión e inténtalo de nuevo.'
          );
          this.cargando.set(false);
        }
      });
  }
}
