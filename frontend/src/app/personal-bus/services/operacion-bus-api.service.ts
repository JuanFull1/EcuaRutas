import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';

import { API_URL } from '../../services/api.config';
import { Ocupacion, PasajeroViaje, ReporteViaje, ViajeChofer } from '../models/operacion-bus.model';

@Injectable({ providedIn: 'root' })
export class OperacionBusApiService {
  private readonly http = inject(HttpClient);
  private readonly url = `${API_URL}/operacion-bus/viajes`;

  /** Todos los viajes asignados al chófer, del más reciente al más antiguo. */
  historial(): Observable<ViajeChofer[]> {
    return this.http.get<ViajeChofer[]>(`${this.url}/historial`);
  }

  pasajeros(viajeId: number): Observable<PasajeroViaje[]> {
    return this.http.get<PasajeroViaje[]>(`${this.url}/${viajeId}/pasajeros`);
  }

  reporte(viajeId: number): Observable<ReporteViaje> {
    return this.http.get<ReporteViaje>(`${this.url}/${viajeId}/reporte`);
  }

  iniciar(viajeId: number): Observable<unknown> {
    return this.http.post(`${this.url}/${viajeId}/iniciar`, {});
  }

  finalizar(viajeId: number): Observable<ReporteViaje> {
    return this.http.post<ReporteViaje>(`${this.url}/${viajeId}/finalizar`, {});
  }

  validarQr(viajeId: number, qrToken: string): Observable<Ocupacion> {
    return this.http.post<Ocupacion>(`${this.url}/${viajeId}/abordar`, { qrToken });
  }

  abordar(viajeId: number, ventaAsientoId: number): Observable<Ocupacion> {
    return this.http.post<Ocupacion>(
      `${this.url}/${viajeId}/venta-asientos/${ventaAsientoId}/abordar`, {});
  }

  noAbordo(viajeId: number, ventaAsientoId: number): Observable<Ocupacion> {
    return this.http.post<Ocupacion>(`${this.url}/${viajeId}/no-presentado`, { ventaAsientoId });
  }

  descenso(viajeId: number, ocupacionId: number, paradaLiberacionId: number): Observable<Ocupacion> {
    return this.http.post<Ocupacion>(
      `${this.url}/${viajeId}/ocupaciones/${ocupacionId}/liberar`, { paradaLiberacionId });
  }
}
