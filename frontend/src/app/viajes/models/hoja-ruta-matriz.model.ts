export interface DetalleHojaRuta {
  id: number;
  hojaRutaId: number;
  busId: number;
  frecuenciaId: number | null;
  tipoAsignacion: 'SERVICIO' | 'PARADA';
  ordenDia: number;
  horaProgramada: string | null;
  observacion: string | null;
  numeroInterno: string | null;
  ruta: string | null;
  hora: string | null;
  codigoFrecuencia: string | null;
  viajeGenerado: boolean;
  tieneVentasActivas: boolean;
}

export interface HojaRuta {
  id: number;
  cooperativaId: number;
  grupoBusId: number;
  grupoBusNombre: string | null;
  fecha: string;
  modoGeneracion: 'MANUAL' | 'AUTOMATICA';
  estado: 'BORRADOR' | 'PUBLICADA' | 'CERRADA';
  creadoEn: string;
  detalles: DetalleHojaRuta[];
}

export type SituacionUnidad = 'DISPONIBLE' | 'ASIGNADA';

export interface UnidadDisponibilidad {
  busId: number;
  numeroInterno: string;
  situacion: SituacionUnidad;
}

export interface FrecuenciaActiva {
  id: number;
  ruta: string;
  hora: string;
  codigo: string | null;
}

export interface DetalleHojaRutaManual {
  busId: number;
  frecuenciaId: number | null;
  tipoAsignacion: 'SERVICIO' | 'PARADA';
  ordenDia: number;
  horaProgramada: string | null;
  observacion: string | null;
}

export interface CrearHojaRutaManual {
  cooperativaId: number | null;
  grupoBusId: number;
  fecha: string;
  detalles: DetalleHojaRutaManual[];
}

export interface ActualizarDetallesHojaRuta {
  detalles: DetalleHojaRutaManual[];
}

export interface GenerarHojasAutomaticas {
  cooperativaId: number | null;
  grupoBusId: number;
  fechaInicio: string;
  fechaFin: string;
  frecuencias: { frecuenciaId: number; horaProgramada: string | null }[];
}

export interface GrupoBus {
  id: number;
  cooperativaId: number;
  nombre: string;
  descripcion: string | null;
  activo: boolean;
}