import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_URL } from './api.config';

export interface FrecuenciaDestacada {
  frecuenciaId: number;
  cooperativa: string;
  logoUrl: string | null;
  rutaNombre: string;
  origenLugarId: number;
  origenNombre: string;
  destinoLugarId: number;
  destinoNombre: string;
  proximaSalida: string;
  precioDesde: number;
}

export interface ResumenPublicidad {
  cuposTotales: number;
  cuposUsados: number;
  frecuenciaIdsDestacadas: number[];
}

@Injectable({ providedIn: 'root' })
export class PublicidadService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/frecuencias`;

  // Público: frecuencias promocionadas con un próximo viaje a la venta.
  obtenerDestacadas(): Observable<FrecuenciaDestacada[]> {
    return this.http.get<FrecuenciaDestacada[]>(`${API_URL}/publicidad/destacadas`);
  }

  obtenerResumen(): Observable<ResumenPublicidad> {
    return this.http.get<ResumenPublicidad>(`${this.url}/publicidad`);
  }

  cambiarDestacada(frecuenciaId: number, destacada: boolean): Observable<ResumenPublicidad> {
    return this.http.put<ResumenPublicidad>(`${this.url}/${frecuenciaId}/destacada`, { destacada });
  }
}
