export interface TipoAsiento {
  id: number;
  cooperativaId: number | null;
  nombre: string;
  recargoPorcentaje: number;
  activo: boolean;
  /** Falso si la cooperativa lo deshabilitó para la venta. */
  habilitado?: boolean;
}

export interface CrearTipoAsientoRequest {
  cooperativaId?: number | null;
  nombre: string;
  recargoPorcentaje: number;
}

export interface ActualizarTipoAsientoRequest {
  nombre: string;
  recargoPorcentaje: number;
}
