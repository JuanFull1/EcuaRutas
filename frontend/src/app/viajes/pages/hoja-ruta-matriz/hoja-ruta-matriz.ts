import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { EMPTY, concatMap, forkJoin, from, map, of, switchMap, toArray } from 'rxjs';

import { AuthService } from '../../../services/auth.service';
import { mensajeError } from '../../../shared/http-error';
import {
  DetalleHojaRutaManual,
  GrupoBus,
  UnidadDisponibilidad
} from '../../models/hoja-ruta-matriz.model';
import {
  DiaMatriz,
  Matriz,
  asignarServicioConIntercambio,
  construirMatriz,
  diasCicloHojaRuta,
  hoyIso,
  rangoFechas,
  sumarDias
} from '../../models/construir-matriz';
import { HojaRutaService } from '../../services/hoja-ruta.service';

interface OpcionUnidad {
  busId: number;
  etiqueta: string;
}

interface OperacionGuardado {
  fecha: string;
  hojaId: number | null;
  detalles: DetalleHojaRutaManual[];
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
  selector: 'app-hoja-ruta-matriz',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './hoja-ruta-matriz.html',
  styleUrl: './hoja-ruta-matriz.css'
})
export class HojaRutaMatrizPagina implements OnInit {
  private readonly api = inject(HojaRutaService);
  private readonly ruta = inject(ActivatedRoute);
  private readonly sesion = inject(AuthService);
  private readonly cdr = inject(ChangeDetectorRef);

  grupos: GrupoBus[] = [];
  grupoBusId = 0;
  cooperativaId = 0;
  cargandoGrupos = false;
  desde = hoyIso();
  hasta = '';
  private busesActivosGrupo = 0;
  private frecuenciasActivas = 0;

  matriz: Matriz | null = null;
  private unidades = new Map<string, UnidadDisponibilidad[]>();
  private firmas = new Map<string, string>();

  cargando = false;
  guardando = false;
  private cargaActual = 0;
  error = '';
  mensaje = '';

  ngOnInit(): void {
    // Cooperativa real desde el usuario logueado (AuthService.usuarioActual()).
    this.cooperativaId = this.sesion.usuarioActual()?.cooperativaId ?? 0;
    const parametros = this.ruta.snapshot.queryParamMap;
    const desdeUrl = Number(parametros.get('grupoBusId') ?? 0);
    if (desdeUrl > 0) {
      this.grupoBusId = desdeUrl;
    }
    const desdeConsulta = parametros.get('desde') ?? parametros.get('fecha');
    if (fechaIsoValida(desdeConsulta)) {
      this.desde = desdeConsulta;
    }

    this.cargarGrupos();
  }

  cargarGrupos(): void {
    if (this.cooperativaId <= 0) {
      this.error = 'No se encontró la cooperativa de la sesión.';
      return;
    }

    this.cargandoGrupos = true;
    this.error = '';
    this.api.grupos(this.cooperativaId).subscribe({
      next: grupos => {
        this.grupos = grupos.filter(g => g.activo);
        this.cargandoGrupos = false;
        if (this.grupos.some(g => g.id === this.grupoBusId)) {
          this.cargar();
        } else if (this.grupos.length === 1) {
          this.grupoBusId = this.grupos[0].id;
          this.cargar();
        } else {
          this.grupoBusId = 0;
          this.matriz = null;
        }
        this.cdr.markForCheck();
      },
      error: e => {
        this.grupos = [];
        this.matriz = null;
        this.cargandoGrupos = false;
        this.error = mensajeError(e, 'No se pudieron cargar los grupos de buses.');
        this.cdr.markForCheck();
      }
    });
  }

  cambiarGrupo(valor: number | null): void {
    this.grupoBusId = valor ?? 0;
    this.matriz = null;
    this.hasta = '';
    this.busesActivosGrupo = 0;
    this.frecuenciasActivas = 0;
    this.mensaje = '';
    this.error = '';

    if (this.grupoBusId > 0) {
      this.cargar();
    } else {
      this.cargaActual++;
      this.cargando = false;
    }
  }

  cambiarFechaInicio(fecha: string): void {
    this.desde = fecha;
    this.matriz = null;
    this.unidades.clear();
    this.firmas.clear();
    this.mensaje = '';
    this.error = '';

    if (fechaIsoValida(fecha) && this.busesActivosGrupo > 0) {
      this.hasta = sumarDias(
        fecha,
        diasCicloHojaRuta(this.busesActivosGrupo, this.frecuenciasActivas) - 1
      );
    } else {
      this.hasta = '';
    }
  }

  cargar(): void {
    const carga = ++this.cargaActual;
    this.error = '';
    this.mensaje = '';
    this.cargando = false;
    this.matriz = null;
    this.hasta = '';
    this.unidades.clear();
    this.firmas.clear();

    if (this.grupoBusId <= 0) {
      return;
    }

    if (!fechaIsoValida(this.desde)) {
      this.error = 'Selecciona una fecha inicial válida.';
      return;
    }

    this.cargando = true;

    const grupoBusId = this.grupoBusId;
    const fechaInicio = this.desde;
    forkJoin({
      frecuencias: this.api.frecuencias(this.cooperativaId),
      unidadesInicio: this.api.unidades(grupoBusId, fechaInicio)
    }).pipe(
      switchMap(({ frecuencias, unidadesInicio }) => {
        this.busesActivosGrupo = unidadesInicio.length;
        this.frecuenciasActivas = frecuencias.length;
        const diasPeriodo = diasCicloHojaRuta(unidadesInicio.length, frecuencias.length);
        if (diasPeriodo > 62) {
          this.error = 'El ciclo calculado supera el máximo de 62 días.';
          this.cargando = false;
          this.cdr.markForCheck();
          return EMPTY;
        }

        this.hasta = sumarDias(fechaInicio, diasPeriodo - 1);
        const fechas = rangoFechas(fechaInicio, this.hasta);
        return forkJoin({
          hojas: this.api.listar(grupoBusId, fechaInicio, this.hasta),
          frecuencias: of(frecuencias),
          unidades: forkJoin(fechas.map(fecha =>
            fecha === fechaInicio
              ? of({ fecha, u: unidadesInicio })
              : this.api.unidades(grupoBusId, fecha).pipe(map(u => ({ fecha, u })))
          ))
        }).pipe(map(resultado => ({ ...resultado, fechas })));
      })
    ).subscribe({
      next: r => {
        if (carga !== this.cargaActual) {
          return;
        }
        this.unidades = new Map<string, UnidadDisponibilidad[]>(
          r.unidades.map((x): [string, UnidadDisponibilidad[]] => [x.fecha, x.u])
        );
        this.matriz = construirMatriz(r.fechas, r.hojas, r.frecuencias, this.unidades);
        this.firmas = new Map<string, string>(
          this.matriz.dias.map((d): [string, string] => [
            d.fecha,
            d.hojaId === null ? this.firmaVacia(d) : this.firma(d)
          ])
        );
        this.cargando = false;
        this.cdr.markForCheck();
      },
      error: e => {
        if (carga !== this.cargaActual) {
          return;
        }
        this.error = mensajeError(e, 'No se pudo cargar la hoja de ruta.');
        this.cargando = false;
        this.cdr.markForCheck();
      }
    });
  }

  etiquetaFecha(iso: string): string {
    const [y, m, d] = iso.split('-').map(Number);
    return new Date(y, m - 1, d).toLocaleDateString('es-EC', {
      weekday: 'short',
      day: '2-digit',
      month: '2-digit'
    });
  }

  formatearHora(hora: string): string {
    const [hora24, minutos] = hora.split(':').map(Number);
    if (!Number.isInteger(hora24) || !Number.isInteger(minutos)
      || hora24 < 0 || hora24 > 23 || minutos < 0 || minutos > 59) {
      return hora;
    }

    const hora12 = hora24 % 12 || 12;
    const periodo = hora24 < 12 ? 'a. m.' : 'p. m.';
    return `${hora12}:${String(minutos).padStart(2, '0')} ${periodo}`;
  }

  setServicio(dia: DiaMatriz, frecuenciaId: number, valor: number | null): void {
    asignarServicioConIntercambio(dia, frecuenciaId, valor);
  }

  setReten(dia: DiaMatriz, indice: number, valor: number | null): void {
    dia.reten[indice] = valor;
    dia.sugerido.delete(`R:${indice}`);
  }

  opciones(dia: DiaMatriz, actual: number | null, permiteParada: boolean): OpcionUnidad[] {
    const usados = this.busesUsados(dia, actual);
    const busesEnParada = new Set(dia.reten.filter((busId): busId is number => busId !== null));

    return (this.unidades.get(dia.fecha) ?? [])
      .filter(u => !usados.has(u.busId) || (permiteParada && busesEnParada.has(u.busId)))
      .filter(u => u.situacion !== 'ASIGNADA' || u.busId === actual || busesEnParada.has(u.busId))
      .map(u => ({
        busId: u.busId,
        etiqueta: u.numeroInterno
      }));
  }

  repetido(dia: DiaMatriz, valor: number | null): boolean {
    if (valor === null) {
      return false;
    }
    const todos = [...dia.servicio.values(), ...dia.reten];
    return todos.filter(v => v === valor).length > 1;
  }

  puedeEditarDia(dia: DiaMatriz): boolean {
    return !dia.cerrada && !dia.tieneVentasActivas;
  }

  erroresDia(dia: DiaMatriz): string[] {
    const errores: string[] = [];
    const buses = [...dia.servicio.values(), ...dia.reten].filter(
      (busId): busId is number => busId !== null
    );

    if (new Set(buses).size !== buses.length) {
      errores.push('No repitas una unidad en el mismo día.');
    }

    const retenesAsignados = dia.reten.filter(busId => busId !== null).length;
    const paradasNecesarias = Math.max(2, dia.reten.length);
    if (retenesAsignados < paradasNecesarias) {
      errores.push(`Asigna los ${paradasNecesarias} buses de parada.`);
    }

    const busesActivos = this.unidades.get(dia.fecha)?.length ?? 0;
    const necesarios = (this.matriz?.frecuencias.length ?? 0) + 2;
    if (busesActivos < necesarios) {
      errores.push(`Se necesitan al menos ${necesarios} buses activos; hay ${busesActivos}.`);
    }

    return errores;
  }

  get diasModificados(): DiaMatriz[] {
    return (this.matriz?.dias ?? []).filter(dia =>
      this.puedeEditarDia(dia)
      && this.firma(dia) !== this.firmas.get(dia.fecha)
      && (dia.hojaId !== null || this.detallesDe(dia).length > 0)
    );
  }

  get erroresDeGuardado(): string[] {
    return this.diasModificados.flatMap(dia =>
      this.erroresDia(dia).map(error => `${this.etiquetaFecha(dia.fecha)}: ${error}`)
    );
  }

  get puedeGuardar(): boolean {
    return this.diasModificados.length > 0
      && this.erroresDeGuardado.length === 0
      && !this.cargando
      && !this.guardando;
  }

  guardar(): void {
    if (!this.matriz) {
      return;
    }

    if (this.erroresDeGuardado.length > 0) {
      this.error = 'Corrige las asignaciones indicadas antes de guardar.';
      return;
    }

    const ops: OperacionGuardado[] = this.diasModificados.map(dia => {
      const detalles = this.detallesDe(dia);
      return { fecha: dia.fecha, hojaId: dia.hojaId, detalles };
    });

    if (ops.length === 0) {
      return;
    }

    for (const op of ops) {
      if (op.hojaId === null) {
        continue;
      }

      const firmaAnterior = this.firmas.get(op.fecha);

      if (!firmaAnterior) {
        this.error = 'Recarga la planificacion antes de guardar.';
        return;
      }

      const original = JSON.parse(firmaAnterior) as {
        s: [number, number | null][];
      };

      const anteriores = new Map(original.s);

      const sustituciones = op.detalles.filter(detalle => {
        if (detalle.tipoAsignacion !== 'SERVICIO' ||
            detalle.frecuenciaId === null) {
          return false;
        }

        const busAnterior = anteriores.get(detalle.frecuenciaId);

        return busAnterior !== null &&
          busAnterior !== undefined &&
          busAnterior !== detalle.busId;
      });

      if (sustituciones.length === 0) {
        continue;
      }

      const motivo = window.prompt(
        `Indica el motivo de la sustitucion de buses del ${op.fecha}:`
      )?.trim();

      if (!motivo) {
        this.error = 'Debes indicar el motivo de la sustitucion.';
        return;
      }

      if (motivo.length > 400) {
        this.error = 'El motivo no puede superar 400 caracteres.';
        return;
      }

      sustituciones.forEach(detalle => {
        detalle.observacion = motivo;
      });
    }

    this.guardando = true;
    this.error = '';
    this.mensaje = '';

    from(ops)
      .pipe(
        concatMap(op =>
          op.hojaId === null
            ? this.api.crearManual({
                cooperativaId: null,
                grupoBusId: this.grupoBusId,
                fecha: op.fecha,
                detalles: op.detalles
              })
            : this.api.actualizarDetalles(op.hojaId, { detalles: op.detalles })
        ),
        toArray()
      )
      .subscribe({
        next: () => {
          this.guardando = false;
          this.cargar();
          const servicios = ops.reduce((total, op) =>
            total + op.detalles.filter(detalle => detalle.tipoAsignacion === 'SERVICIO').length, 0);
          this.mensaje = servicios > 0
            ? `Se guardaron ${ops.length} día(s); sus ${servicios} servicio(s) ya están disponibles para boletos.`
            : `Se guardaron ${ops.length} día(s). No había servicios asignados para habilitar boletos.`;
          this.cdr.markForCheck();
        },
        error: e => {
          this.guardando = false;
          // Recarga para mostrar qué días sí quedaron guardados antes del error.
          this.cargar();
          this.error = e.error?.mensaje ?? 'No se pudo guardar. Revisa la planificación.';
          this.cdr.markForCheck();
        }
      });
  }

  crearPeriodoConBoletos(): void {
    if (!this.matriz) {
      return;
    }

    if (this.matriz.frecuencias.length === 0) {
      this.error = 'No hay frecuencias activas en la cooperativa.';
      return;
    }

    if (!confirm('Se crearán las hojas y sus viajes para habilitar la venta de boletos en todo el ciclo. ¿Continuar?')) {
      return;
    }

    this.guardando = true;
    this.error = '';
    this.mensaje = '';

    this.api
      .generarAutomatica({
        cooperativaId: null,
        grupoBusId: this.grupoBusId,
        fechaInicio: this.desde,
        fechaFin: this.hasta,
        frecuencias: this.matriz.frecuencias.map(f => ({
          frecuenciaId: f.id,
          horaProgramada: null
        }))
      })
      .subscribe({
        next: hojas => {
          this.guardando = false;
          this.cargar();
          this.mensaje = `Se crearon ${hojas.length} hojas y sus viajes; los boletos ya están disponibles.`;
          this.cdr.markForCheck();
        },
        error: e => {
          this.guardando = false;
          this.error = mensajeError(e, 'No se pudo generar la planificación.');
          this.cdr.markForCheck();
        }
      });
  }

  private busesUsados(dia: DiaMatriz, actual: number | null): Set<number> {
    const usados = new Set<number>();
    for (const v of [...dia.servicio.values(), ...dia.reten]) {
      if (v !== null && v !== actual) {
        usados.add(v);
      }
    }
    return usados;
  }

  private firma(dia: DiaMatriz): string {
    return JSON.stringify({ s: [...dia.servicio.entries()], r: dia.reten });
  }

  private firmaVacia(dia: DiaMatriz): string {
    const frecuencias = this.matriz?.frecuencias ?? [];
    return JSON.stringify({
      s: frecuencias.map(frecuencia => [frecuencia.id, null]),
      r: dia.reten.map(() => null)
    });
  }

  private detallesDe(dia: DiaMatriz): DetalleHojaRutaManual[] {
    const detalles: DetalleHojaRutaManual[] = [];

    for (const f of this.matriz?.frecuencias ?? []) {
      const busId = dia.servicio.get(f.id) ?? null;
      if (busId !== null) {
        detalles.push({
          busId,
          frecuenciaId: f.id,
          tipoAsignacion: 'SERVICIO',
          ordenDia: 1,
          horaProgramada: null,
          observacion: null
        });
      }
    }

    dia.reten.forEach((busId, i) => {
      if (busId !== null) {
        detalles.push({
          busId,
          frecuenciaId: null,
          tipoAsignacion: 'PARADA',
          ordenDia: i + 1,
          horaProgramada: null,
          observacion: null
        });
      }
    });

    return detalles;
  }
}