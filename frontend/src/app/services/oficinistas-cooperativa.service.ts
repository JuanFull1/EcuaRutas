import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import { API_URL } from './api.config';
import {
  OficinistaCooperativa,
  DatosOficinista,
  CrearOficinista
} from '../models/oficinista-cooperativa.model';

@Injectable({ providedIn: 'root' })
export class OficinistasCooperativaService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/cooperativas/oficinistas`;

  listar(busqueda = '', activo: boolean | null = null): Observable<OficinistaCooperativa[]> {
    let params = new HttpParams();
    if (busqueda.trim()) params = params.set('busqueda', busqueda.trim());
    if (activo !== null) params = params.set('activo', String(activo));
    return this.http.get<OficinistaCooperativa[]>(this.url, { params });
  }

  obtener(id: number): Observable<OficinistaCooperativa> {
    return this.http.get<OficinistaCooperativa>(`${this.url}/${id}`);
  }

  crear(datos: CrearOficinista): Observable<OficinistaCooperativa> {
    return this.http.post<OficinistaCooperativa>(this.url, datos);
  }

  actualizar(id: number, datos: DatosOficinista): Observable<OficinistaCooperativa> {
    return this.http.put<OficinistaCooperativa>(`${this.url}/${id}`, datos);
  }

  cambiarEstado(id: number, activo: boolean): Observable<{mensaje: string; activo: boolean}> {
    return this.http.patch<{mensaje: string; activo: boolean}>(
      `${this.url}/${id}/estado`, { activo }
    );
  }

  cambiarPassword(id: number, nuevaPassword: string, confirmarPassword: string): Observable<{mensaje: string}> {
    return this.http.patch<{mensaje: string}>(
      `${this.url}/${id}/password`, { nuevaPassword, confirmarPassword }
    );
  }
}
