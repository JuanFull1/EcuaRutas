import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { forkJoin } from 'rxjs';
import { FrecuenciaDto } from '../../admin/frecuencias/frecuencia.model';
import { FrecuenciaService } from '../../admin/frecuencias/frecuencia.service';
import { RutaService } from '../../admin/rutas/ruta.service';
import { PublicidadService, ResumenPublicidad } from '../../services/publicidad.service';
import { mensajeError } from '../../shared/http-error';

@Component({
  selector: 'app-publicidad-frecuencias',
  standalone: true,
  template: `
    <div class="container-fluid px-0">

      <section class="bg-white border rounded-4 p-4 mb-4">
        <span class="badge text-bg-primary mb-3">Cooperativa</span>
        <h1 class="h3 fw-bold">Publicidad de frecuencias</h1>
        <p class="text-secondary mb-0">
          Destaca tus frecuencias activas: aparecerán primero en la búsqueda de
          pasajes con la etiqueta «Publicidad». El número de cupos lo define el
          administrador.
        </p>
      </section>

      @if (error()) {
        <div class="alert alert-danger" role="alert">{{ error() }}</div>
      }

      @if (exito()) {
        <div class="alert alert-success" role="status">{{ exito() }}</div>
      }

      <section class="card border-0 shadow-sm">
        <div class="card-body">

          <div class="d-flex flex-wrap justify-content-between align-items-center gap-2 mb-3">
            <h2 class="h5 mb-0">Mis frecuencias activas</h2>
            @if (resumen(); as r) {
              <span class="badge text-bg-light border fs-6">
                {{ r.cuposUsados }} de {{ r.cuposTotales }} cupos usados
              </span>
            }
          </div>

          @if (cargando()) {
            <p class="text-secondary" role="status">Cargando frecuencias...</p>
          } @else if (activas().length === 0) {
            <p class="text-secondary mb-0">No tienes frecuencias activas para destacar.</p>
          } @else {

            @if (sinCupos()) {
              <p class="text-secondary small">
                Ya usaste todos tus cupos. Para destacar otra frecuencia, desmarca
                primero una de las destacadas.
              </p>
            }

            <div class="table-responsive">
              <table class="table align-middle mb-0">
                <thead class="table-light">
                  <tr>
                    <th scope="col">Código</th>
                    <th scope="col">Ruta</th>
                    <th scope="col">Hora de salida</th>
                    <th scope="col">Destacar</th>
                  </tr>
                </thead>
                <tbody>
                  @for (f of activas(); track f.id) {
                    <tr>
                      <th scope="row">{{ f.codigo || 'Sin código' }}</th>
                      <td>{{ nombreRuta(f.rutaId) }}</td>
                      <td class="text-nowrap">{{ f.horaSalida }}</td>
                      <td>
                        <div class="form-check form-switch">
                          <input
                            class="form-check-input"
                            type="checkbox"
                            role="switch"
                            [id]="'destacar-' + f.id"
                            [checked]="esDestacada(f.id)"
                            [disabled]="guardando() || (!esDestacada(f.id) && sinCupos())"
                            (change)="alternar(f, $event)"
                          >
                          <label class="form-check-label" [for]="'destacar-' + f.id">
                            {{ esDestacada(f.id) ? 'Destacada' : 'Normal' }}
                          </label>
                        </div>
                      </td>
                    </tr>
                  }
                </tbody>
              </table>
            </div>
          }

        </div>
      </section>
    </div>
  `
})
export class PublicidadFrecuencias implements OnInit {

  private readonly frecuenciaService = inject(FrecuenciaService);
  private readonly rutaService = inject(RutaService);
  private readonly publicidadService = inject(PublicidadService);

  readonly frecuencias = signal<FrecuenciaDto[]>([]);
  readonly nombresRutas = signal<Map<number, string>>(new Map());
  readonly resumen = signal<ResumenPublicidad | null>(null);
  readonly cargando = signal(false);
  readonly guardando = signal(false);
  readonly error = signal<string | null>(null);
  readonly exito = signal<string | null>(null);

  readonly activas = computed(() => this.frecuencias().filter(f => f.activa));

  readonly sinCupos = computed(() => {
    const r = this.resumen();
    return !r || r.cuposUsados >= r.cuposTotales;
  });

  ngOnInit(): void {
    this.cargar();
  }

  nombreRuta(id: number): string {
    return this.nombresRutas().get(id) ?? `Ruta #${id}`;
  }

  esDestacada(id: number): boolean {
    return this.resumen()?.frecuenciaIdsDestacadas.includes(id) ?? false;
  }

  cargar(): void {
    this.cargando.set(true);
    this.error.set(null);

    forkJoin({
      frecuencias: this.frecuenciaService.listar(),
      rutas: this.rutaService.listar(),
      resumen: this.publicidadService.obtenerResumen()
    }).subscribe({
      next: datos => {
        this.frecuencias.set(datos.frecuencias);
        this.nombresRutas.set(new Map(datos.rutas.map(r => [r.id, r.nombre])));
        this.resumen.set(datos.resumen);
        this.cargando.set(false);
      },
      error: (e: unknown) => {
        this.error.set(mensajeError(e, 'No se pudo cargar la información de publicidad.'));
        this.cargando.set(false);
      }
    });
  }

  alternar(frecuencia: FrecuenciaDto, evento: Event): void {
    if (this.guardando()) {
      return;
    }

    const casilla = evento.target as HTMLInputElement;
    const destacar = casilla.checked;

    this.guardando.set(true);
    this.error.set(null);
    this.exito.set(null);

    this.publicidadService.cambiarDestacada(frecuencia.id, destacar).subscribe({
      next: resumen => {
        this.resumen.set(resumen);
        this.guardando.set(false);
        this.exito.set(destacar ? 'Frecuencia destacada.' : 'Frecuencia sin destacar.');
      },
      error: (e: unknown) => {
        // Devuelve el interruptor a su estado anterior.
        casilla.checked = !destacar;
        this.error.set(mensajeError(e, 'No se pudo cambiar la publicidad de la frecuencia.'));
        this.guardando.set(false);
      }
    });
  }
}
