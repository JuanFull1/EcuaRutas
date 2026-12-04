import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, DestroyRef, OnInit, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subject, catchError, forkJoin, map, of, switchMap } from 'rxjs';

import { AuthService } from '../../../services/auth.service';
import { mensajeError } from '../../../shared/http-error';
import {
  CrearHojaRutaManual,
  FrecuenciaActiva,
  GrupoBus,
  HojaRuta,
  UnidadDisponibilidad
} from '../../models/hoja-ruta-matriz.model';
import { hoyIso } from '../../models/construir-matriz';
import { HojaRutaService } from '../../services/hoja-ruta.service';

interface ServicioManual {
  frecuencia: FrecuenciaActiva;
  busId: number | null;
  obligatorio: boolean;
}

interface CabeceraHoja {
  grupoBusId: number;
  fecha: string;
}

function fechaIsoValida(value: string | null): value is string {
  if (!value || !/^\d{4}-\d{2}-\d{2}$/.test(value)) {
    return false;
  }

  const [year, month, day] = value.split('-').map(Number);
  const date = new Date(Date.UTC(year, month - 1, day));
  return date.getUTCFullYear() === year
    && date.getUTCMonth() === month - 1
    && date.getUTCDate() === day;
}

@Component({
  selector: 'app-hoja-ruta-manual',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './hoja-ruta-manual.html',
  styleUrl: './hoja-ruta-manual.css'
})
export class HojaRutaManualPagina implements OnInit {
  private readonly api = inject(HojaRutaService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly sesion = inject(AuthService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);
  private readonly cambiosCabecera = new Subject<CabeceraHoja | null>();

  cooperativaId = 0;
  grupos: GrupoBus[] = [];
  grupoBusId = 0;
  fecha = hoyIso();
  frecuencias: FrecuenciaActiva[] = [];
  servicios: ServicioManual[] = [];
  unidades: UnidadDisponibilidad[] = [];
  retenes: (number | null)[] = [null, null];
  hojaExistente: HojaRuta | null = null;
  cargandoGrupos = false;
  cargandoFrecuencias = false;
  cargandoDia = false;
  guardando = false;
  error = '';
  errorGrupos = '';
  errorFrecuencias = '';

  get cargandoCatalogos(): boolean {
    return this.cargandoGrupos || this.cargandoFrecuencias;
  }

  ngOnInit(): void {
    const parametros = this.ruta.snapshot.queryParamMap;
    const grupoSolicitado = Number(parametros.get('grupoBusId') ?? 0);
    const fechaSolicitada = parametros.get('fecha');
    this.cooperativaId = this.sesion.usuarioActual()?.cooperativaId ?? 0;

    if (grupoSolicitado > 0) {
      this.grupoBusId = grupoSolicitado;
    }
    if (fechaIsoValida(fechaSolicitada)) {
      this.fecha = fechaSolicitada;
    }

    this.cambiosCabecera
      .pipe(
        switchMap(seleccion => {
          if (seleccion === null) {
            return of(null);
          }

          return forkJoin({
            unidades: this.api.unidades(seleccion.grupoBusId, seleccion.fecha),
            hojas: this.api.listar(seleccion.grupoBusId, seleccion.fecha, seleccion.fecha)
          }).pipe(
            map(resultado => ({
              seleccion,
              unidades: resultado.unidades,
              hoja: resultado.hojas[0] ?? null
            })),
            catchError(error => of({ seleccion, error }))
          );
        }),
        takeUntilDestroyed(this.destroyRef)
      )
      .subscribe(resultado => {
        this.cargandoDia = false;
        if (resultado === null) {
          this.cdr.markForCheck();
          return;
        }

        if ('error' in resultado) {
          this.error = mensajeError(resultado.error, 'No se pudo cargar la disponibilidad del grupo.');
        } else {
          this.unidades = resultado.unidades;
          const cantidadParadas = Math.max(2, this.unidades.length - this.frecuencias.length);
          this.retenes = Array.from({ length: cantidadParadas }, () => null);
          this.hojaExistente = resultado.hoja;
        }
        this.cdr.markForCheck();
      });

    if (this.cooperativaId <= 0) {
      this.error = 'No se encontró la cooperativa de la sesión.';
      return;
    }

    this.cargarGrupos();
    this.cargarFrecuencias();
  }

  cargarGrupos(): void {
    if (this.cooperativaId <= 0) {
      this.errorGrupos = 'No se encontró la cooperativa de la sesión.';
      return;
    }

    this.errorGrupos = '';
    this.cargandoGrupos = true;
    this.api.grupos(this.cooperativaId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: grupos => {
          this.grupos = grupos.filter(grupo => grupo.activo);
          if (!this.grupos.some(grupo => grupo.id === this.grupoBusId)) {
            this.grupoBusId = this.grupos.length === 1 ? this.grupos[0].id : 0;
          }

          this.cargandoGrupos = false;
          this.recargarDia();
          this.cdr.markForCheck();
        },
        error: error => {
          this.grupos = [];
          this.cargandoGrupos = false;
          this.errorGrupos = mensajeError(error, 'No se pudieron cargar los grupos de buses.');
          this.recargarDia();
          this.cdr.markForCheck();
        }
      });
  }

  cargarFrecuencias(): void {
    if (this.cooperativaId <= 0) {
      this.errorFrecuencias = 'No se encontró la cooperativa de la sesión.';
      return;
    }

    this.errorFrecuencias = '';
    this.cargandoFrecuencias = true;
    this.api.frecuencias(this.cooperativaId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: frecuencias => {
          this.frecuencias = frecuencias;
          this.servicios = this.frecuencias.map(frecuencia => ({
            frecuencia,
            busId: null,
            obligatorio: false
          }));
          this.cargandoFrecuencias = false;
          this.recargarDia();
          this.cdr.markForCheck();
        },
        error: error => {
          this.frecuencias = [];
          this.servicios = [];
          this.cargandoFrecuencias = false;
          this.errorFrecuencias = mensajeError(error, 'No se pudieron cargar las frecuencias activas.');
          this.recargarDia();
          this.cdr.markForCheck();
        }
      });
  }

  get serviciosAsignados(): number {
    return this.servicios.filter(servicio => servicio.busId !== null).length;
  }

  get retenesAsignados(): number {
    return this.retenes.filter(busId => busId !== null).length;
  }

  get unidadesDisponibles(): number {
    return this.unidades.length;
  }

  get paradasMinimas(): number {
    return Math.max(2, this.unidades.length - this.frecuencias.length);
  }

  get necesarios(): number {
    return this.frecuencias.length + 2;
  }

  get erroresValidacion(): string[] {
    const errores: string[] = [];
    const busesAsignados = [
      ...this.servicios.map(servicio => servicio.busId),
      ...this.retenes
    ].filter((busId): busId is number => busId !== null);

    if (this.retenesAsignados < this.paradasMinimas) {
      errores.push(`Asigna al menos ${this.paradasMinimas} buses de parada.`);
    }
    if (new Set(busesAsignados).size !== busesAsignados.length) {
      errores.push('No se puede repetir un bus entre servicios y paradas.');
    }
    if (this.servicios.some(servicio => servicio.obligatorio && servicio.busId === null)) {
      errores.push('Asigna bus a cada servicio marcado como obligatorio.');
    }
    if (this.unidadesDisponibles < this.necesarios) {
      errores.push(`Se necesitan al menos ${this.necesarios} buses activos; hay ${this.unidadesDisponibles}.`);
    }
    return errores;
  }

  get puedeGuardar(): boolean {
    return this.grupoBusId > 0
      && fechaIsoValida(this.fecha)
      && !this.cargandoCatalogos
      && !this.cargandoDia
      && !this.guardando
      && !this.errorGrupos
      && !this.errorFrecuencias
      && this.grupos.some(grupo => grupo.id === this.grupoBusId)
      && this.hojaExistente === null
      && this.erroresValidacion.length === 0;
  }

  cambiarGrupo(grupoBusId: number): void {
    this.grupoBusId = Number(grupoBusId);
    this.recargarDia();
  }

  cambiarFecha(fecha: string): void {
    this.fecha = fecha;
    this.recargarDia();
  }

  agregarReten(): void {
    this.retenes.push(null);
  }

  quitarReten(indice: number): void {
    if (this.retenes.length > this.paradasMinimas) {
      this.retenes.splice(indice, 1);
    }
  }

  hojaTieneViajes(hoja: HojaRuta): boolean {
    return hoja.detalles.some(detalle => detalle.viajeGenerado);
  }

  opciones(
    actual: number | null,
    tipo: 'servicio' | 'reten',
    indice: number
  ): UnidadDisponibilidad[] {
    const usados = new Set<number>();
    this.servicios.forEach((servicio, i) => {
      if (!(tipo === 'servicio' && i === indice) && servicio.busId !== null) {
        usados.add(servicio.busId);
      }
    });
    this.retenes.forEach((busId, i) => {
      if (!(tipo === 'reten' && i === indice) && busId !== null) {
        usados.add(busId);
      }
    });

    return this.unidades.filter(unidad =>
      (!usados.has(unidad.busId) || unidad.busId === actual)
      && (unidad.situacion !== 'ASIGNADA' || unidad.busId === actual)
    );
  }

  guardar(): void {
    if (!this.puedeGuardar) {
      return;
    }

    const detalles: CrearHojaRutaManual['detalles'] = [
      ...this.servicios
        .flatMap(servicio => servicio.busId === null
          ? []
          : [{
              busId: servicio.busId,
              frecuenciaId: servicio.frecuencia.id,
              tipoAsignacion: 'SERVICIO' as const,
              ordenDia: 1,
              horaProgramada: null,
              observacion: null
            }]),
      ...this.retenes
        .filter((busId): busId is number => busId !== null)
        .map((busId, indice) => ({
          busId,
          frecuenciaId: null,
          tipoAsignacion: 'PARADA' as const,
          ordenDia: indice + 1,
          horaProgramada: null,
          observacion: null
        }))
    ];

    this.guardando = true;
    this.error = '';
    this.api.crearManual({
      cooperativaId: null,
      grupoBusId: this.grupoBusId,
      fecha: this.fecha,
      detalles
    }).subscribe({
      next: hoja => {
        this.hojaExistente = hoja;
        this.guardando = false;
        void this.router.navigate(['/viajes/hojas-ruta'], {
          queryParams: {
            grupoBusId: this.grupoBusId,
            desde: this.fecha,
            hasta: this.fecha
          }
        }).then(navegada => {
          if (!navegada) {
            this.error = 'La hoja se creó, pero no se pudo abrir la matriz. Vuelve a hojas de ruta para consultarla.';
            this.cdr.markForCheck();
          }
        }).catch(() => {
          this.error = 'La hoja se creó, pero no se pudo abrir la matriz. Vuelve a hojas de ruta para consultarla.';
          this.cdr.markForCheck();
        });
        this.cdr.markForCheck();
      },
      error: error => {
        this.guardando = false;
        this.error = mensajeError(error, 'No se pudo guardar la hoja de ruta.');
        this.cdr.markForCheck();
      }
    });
  }

  private recargarDia(): void {
    this.error = '';
    this.unidades = [];
    this.hojaExistente = null;
    this.retenes = [null, null];
    this.servicios = this.frecuencias.map(frecuencia => ({
      frecuencia,
      busId: null,
      obligatorio: false
    }));

    if (this.grupoBusId <= 0 || !fechaIsoValida(this.fecha)) {
      this.cargandoDia = false;
      this.cambiosCabecera.next(null);
      return;
    }

    this.cargandoDia = true;
    this.cambiosCabecera.next({ grupoBusId: this.grupoBusId, fecha: this.fecha });
  }
}
