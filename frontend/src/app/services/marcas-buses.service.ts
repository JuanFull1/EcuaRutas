import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_URL } from './api.config';

export type TipoMarcaBus = 'CHASIS' | 'CARROCERIA';

export interface MarcaBus {
  id: number;
  tipo: TipoMarcaBus;
  nombre: string;
  activo: boolean;
}

export interface MarcaBusRequest {
  tipo: TipoMarcaBus;
  nombre: string;
  activo: boolean;
}

@Injectable({ providedIn: 'root' })
export class MarcasBusesService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/catalogos/marcas-buses`;

  listar(tipo?: TipoMarcaBus, incluirInactivas = false): Observable<MarcaBus[]> {
    let params = new HttpParams();
    if (tipo) params = params.set('tipo', tipo);
    if (incluirInactivas) params = params.set('incluirInactivas', 'true');
    return this.http.get<MarcaBus[]>(this.url, { params });
  }

  crear(request: MarcaBusRequest): Observable<MarcaBus> {
    return this.http.post<MarcaBus>(this.url, request);
  }

  actualizar(id: number, request: MarcaBusRequest): Observable<MarcaBus> {
    return this.http.put<MarcaBus>(`${this.url}/${id}`, request);
  }

  desactivar(id: number): Observable<void> {
    return this.http.delete<void>(`${this.url}/${id}`);
  }
}
