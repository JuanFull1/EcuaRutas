import { FrecuenciaActiva, HojaRuta, UnidadDisponibilidad } from './hoja-ruta-matriz.model';

const PARADAS_MINIMAS = 2;

export function diasCicloHojaRuta(busesActivos: number, frecuenciasActivas: number): number {
  return Math.max(busesActivos, frecuenciasActivas + PARADAS_MINIMAS);
}

export interface DiaMatriz {
  fecha: string;
  hojaId: number | null;
  cerrada: boolean;
  tieneViajes: boolean;
  tieneVentasActivas: boolean;
  serviciosPlanificados: number;
  servicio: Map<number, number | null>; // frecuenciaId -> busId
  reten: (number | null)[];             // índice -> busId
  sugerido: Set<string>;                // 'S:<frecuenciaId>' | 'R:<índice>'
}

export interface Matriz {
  frecuencias: FrecuenciaActiva[];
  retenesIdx: number[];
  dias: DiaMatriz[];
  advertencia: string;
}

export function asignarServicioConIntercambio(
  dia: Pick<DiaMatriz, 'servicio' | 'reten' | 'sugerido'>,
  frecuenciaId: number,
  busId: number | null
): void {
  const reservaIndice = busId === null ? -1 : dia.reten.indexOf(busId);
  if (reservaIndice >= 0) {
    dia.reten[reservaIndice] = dia.servicio.get(frecuenciaId) ?? null;
    dia.sugerido.delete(`R:${reservaIndice}`);
  }
  dia.servicio.set(frecuenciaId, busId);
  dia.sugerido.delete(`S:${frecuenciaId}`);
}

function aFecha(iso: string): Date {
  const [y, m, d] = iso.split('-').map(Number);
  return new Date(y, m - 1, d);
}

function formatoIso(d: Date): string {
  const mes = String(d.getMonth() + 1).padStart(2, '0');
  const dia = String(d.getDate()).padStart(2, '0');
  return `${d.getFullYear()}-${mes}-${dia}`;
}

export function hoyIso(): string {
  return formatoIso(new Date());
}

export function sumarDias(iso: string, dias: number): string {
  const d = aFecha(iso);
  d.setDate(d.getDate() + dias);
  return formatoIso(d);
}

export function rangoFechas(desde: string, hasta: string): string[] {
  const fechas: string[] = [];
  const cursor = aFecha(desde);
  const fin = aFecha(hasta);

  while (cursor <= fin) {
    fechas.push(formatoIso(cursor));
    cursor.setDate(cursor.getDate() + 1);
  }

  return fechas;
}

export function construirMatriz(
  fechas: string[],
  hojas: HojaRuta[],
  frecuencias: FrecuenciaActiva[],
  unidades: Map<string, UnidadDisponibilidad[]>
): Matriz {
  const porFecha = new Map<string, HojaRuta>(hojas.map((h): [string, HojaRuta] => [h.fecha, h]));

  const retenesPorDia = fechas.map(f =>
    (porFecha.get(f)?.detalles ?? [])
      .filter(d => d.tipoAsignacion === 'PARADA')
      .sort((a, b) => a.ordenDia - b.ordenDia)
  );

  const busesActivos = Math.max(0, ...[...unidades.values()].map(l => l.length));
  const retenes = Math.max(
    PARADAS_MINIMAS,
    busesActivos - frecuencias.length,
    ...retenesPorDia.map(l => l.length)
  );
  const necesarios = frecuencias.length + retenes;
  let advertencia = busesActivos < frecuencias.length + PARADAS_MINIMAS
    ? `El grupo tiene ${busesActivos} buses activos y necesita al menos ` +
      `${frecuencias.length + PARADAS_MINIMAS} (${frecuencias.length} frecuencias + ${PARADAS_MINIMAS} paradas).`
    : '';

  const dias = fechas.map((fecha, idx): DiaMatriz => {
    const hoja = porFecha.get(fecha) ?? null;
    const serviciosHoja = hoja?.detalles.filter(d => d.tipoAsignacion === 'SERVICIO') ?? [];

    const servicio = new Map<number, number | null>(
      frecuencias.map((f): [number, number | null] => [f.id, null])
    );
    const reten: (number | null)[] = Array.from({ length: retenes }, () => null);
    const sugerido = new Set<string>();

    if (hoja) {
      for (const d of hoja.detalles) {
        if (d.tipoAsignacion === 'SERVICIO' && d.frecuenciaId !== null) {
          servicio.set(d.frecuenciaId, d.busId);
        }
      }
      retenesPorDia[idx].forEach((d, i) => {
        reten[i] = d.busId;
      });
    } else {
      const disponibles = (unidades.get(fecha) ?? [])
        .filter(u => u.situacion !== 'ASIGNADA')
        .map(u => u.busId);

      if (disponibles.length < necesarios && !advertencia) {
        advertencia =
          `El ${fecha} hay ${disponibles.length} buses activos y se necesitan ${necesarios} ` +
          `(${frecuencias.length} frecuencias + ${retenes} paradas).`;
      }

      if (disponibles.length > 0) {
        // El bus de cada fila avanza a la siguiente fila al día siguiente.
        const off = idx % disponibles.length;
        const rot = [
          ...disponibles.slice(disponibles.length - off),
          ...disponibles.slice(0, disponibles.length - off)
        ];

        frecuencias.forEach((f, i) => {
          if (i < rot.length) {
            servicio.set(f.id, rot[i]);
            sugerido.add(`S:${f.id}`);
          }
        });

        for (let r = 0; r < retenes; r++) {
          const pos = frecuencias.length + r;
          if (pos < rot.length) {
            reten[r] = rot[pos];
            sugerido.add(`R:${r}`);
          }
        }
      }
    }

    return {
      fecha,
      hojaId: hoja?.id ?? null,
      cerrada: hoja?.estado === 'CERRADA',
      tieneViajes: hoja?.detalles.some(detalle => detalle.viajeGenerado) ?? false,
      tieneVentasActivas: hoja?.detalles.some(detalle => detalle.tieneVentasActivas) ?? false,
      serviciosPlanificados: serviciosHoja.length,
      servicio,
      reten,
      sugerido
    };
  });

  return {
    frecuencias,
    retenesIdx: Array.from({ length: retenes }, (_, i) => i),
    dias,
    advertencia
  };
}