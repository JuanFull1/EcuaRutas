import { EstadoViaje } from '../../viajes/models/viaje.model';

export type EstadoAbordaje = 'PENDIENTE' | 'ABORDADO' | 'LIBERADO' | 'NO_PRESENTADO';

/** Viaje asignado al chófer, con su frecuencia y totales de abordaje. */
export interface ViajeChofer {
  viajeId: number;
  estado: EstadoViaje;
  salidaProgramada: string;
  iniciadoEn: string | null;
  finalizadoEn: string | null;
  numeroInterno: string;
  placa: string;
  frecuenciaId: number;
  frecuenciaCodigo: string | null;
  horaSalida: string;
  origen: string;
  destino: string;
  totalAbordados: number;
  totalNoPresentados: number;
}

export interface PasajeroViaje {
  ventaAsientoId: number;
  numeroAsiento: string;
  piso: number;
  pasajero: string;
  documento: string;
  origen: string;
  destino: string;
  destinoRutaParadaId: number;
  codigoBoleto: string | null;
  estadoBoleto: string | null;
  estadoAbordaje: EstadoAbordaje;
  ocupacionId: number | null;
  abordadoEn: string | null;
}

export interface Ocupacion {
  id: number;
  ventaAsientoId: number;
  estado: string;
}

export interface ReporteViaje {
  viajeId: number;
  duracionMinutos: number | null;
  totalAbordados: number;
  totalNoPresentados: number;
  totalLiberados: number;
  ingresosGenerados: number;
}
