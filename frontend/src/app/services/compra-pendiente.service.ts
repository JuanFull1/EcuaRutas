import { Injectable } from '@angular/core';

export interface CompraPendiente {
  origenLugarId: number;
  destinoLugarId: number;
  fecha: string;
  viajeId: number;
  asientoBusId: number;
}

const CLAVE = 'compraPendiente';

/**
 * Guarda en sessionStorage el viaje y el asiento elegidos antes de iniciar
 * sesión, para continuar la compra al volver del login o del registro.
 */
@Injectable({ providedIn: 'root' })
export class CompraPendienteService {

  guardar(compra: CompraPendiente): void {
    try {
      sessionStorage.setItem(CLAVE, JSON.stringify(compra));
    } catch {
      // Sin almacenamiento disponible: el cliente tendrá que volver a elegir.
    }
  }

  obtener(): CompraPendiente | null {
    try {
      const dato = sessionStorage.getItem(CLAVE);
      return dato ? (JSON.parse(dato) as CompraPendiente) : null;
    } catch {
      return null;
    }
  }

  limpiar(): void {
    try {
      sessionStorage.removeItem(CLAVE);
    } catch {
      // Nada que limpiar.
    }
  }
}
