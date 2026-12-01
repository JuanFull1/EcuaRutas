import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_URL } from './api.config';

export interface ResumenPublicidad {
  cuposTotales: number;
  cuposUsados: number;
  frecuenciaIdsDestacadas: number[];
}

@Injectable({ providedIn: 'root' })
export class PublicidadService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/frecuencias`;

  obtenerResumen(): Observable<ResumenPublicidad> {
    return this.http.get<ResumenPublicidad>(`${this.url}/publicidad`);
  }

  cambiarDestacada(frecuenciaId: number, destacada: boolean): Observable<ResumenPublicidad> {
    return this.http.put<ResumenPublicidad>(`${this.url}/${frecuenciaId}/destacada`, { destacada });
  }
}
