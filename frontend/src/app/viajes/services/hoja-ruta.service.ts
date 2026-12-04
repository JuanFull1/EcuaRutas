import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, forkJoin, map } from 'rxjs';

import {
  ActualizarDetallesHojaRuta,
  CrearHojaRutaManual,
  FrecuenciaActiva,
  GenerarHojasAutomaticas,
  GrupoBus,
  HojaRuta,
  UnidadDisponibilidad
} from '../models/hoja-ruta-matriz.model';

const API_URL = 'http://localhost:5268/api';

// Forma REAL de FrecuenciaDto (backend Bryan).
interface FrecuenciaApi {
  id: number;
  cooperativaId: number;
  rutaId: number;
  resolucionAntId: number;
  codigo: string | null;
  horaSalida: string; // "HH:mm:ss"
  activa: boolean;
}

interface RutaApi {
  id: number;
  nombre: string;
}

@Injectable({ providedIn: 'root' })
export class HojaRutaService {
  private readonly http = inject(HttpClient);
  private readonly base = `${API_URL}/hojas-ruta`;

  listar(grupoBusId: number, desde: string, hasta: string): Observable<HojaRuta[]> {
    const params = new HttpParams()
      .set('grupoBusId', grupoBusId)
      .set('desde', desde)
      .set('hasta', hasta);
    return this.http.get<HojaRuta[]>(this.base, { params });
  }

  unidades(grupoBusId: number, fecha: string): Observable<UnidadDisponibilidad[]> {
    const params = new HttpParams()
      .set('grupoBusId', grupoBusId)
      .set('fecha', fecha);
    return this.http.get<UnidadDisponibilidad[]>(`${this.base}/unidades`, { params });
  }

  frecuencias(cooperativaId: number): Observable<FrecuenciaActiva[]> {
    const params = new HttpParams().set('cooperativaId', cooperativaId);
    return forkJoin({
      frecuencias: this.http.get<FrecuenciaApi[]>(`${API_URL}/frecuencias`, { params }),
      rutas: this.http.get<RutaApi[]>(`${API_URL}/rutas`)
    }).pipe(
      map(({ frecuencias, rutas }) => {
        const nombresPorRuta = new Map(rutas.map(ruta => [ruta.id, ruta.nombre]));
        return frecuencias
          .filter(f => f.activa !== false)
          .map(f => ({
            id: f.id,
            ruta: nombresPorRuta.get(f.rutaId) ?? 'Ruta',
            hora: (f.horaSalida ?? '').slice(0, 5),
            codigo: f.codigo ?? null
          }))
          .sort((a, b) => a.hora.localeCompare(b.hora));
      })
    );
  }

  grupos(cooperativaId: number): Observable<GrupoBus[]> {
    const params = new HttpParams().set('cooperativaId', cooperativaId);
    return this.http.get<GrupoBus[]>(`${API_URL}/grupos-buses`, { params });
  }

  crearManual(dto: CrearHojaRutaManual): Observable<HojaRuta> {
    return this.http.post<HojaRuta>(`${this.base}/manual`, dto);
  }

  actualizarDetalles(id: number, dto: ActualizarDetallesHojaRuta): Observable<HojaRuta> {
    return this.http.put<HojaRuta>(`${this.base}/${id}/detalles`, dto);
  }

  generarAutomatica(dto: GenerarHojasAutomaticas): Observable<HojaRuta[]> {
    return this.http.post<HojaRuta[]>(`${this.base}/automatica`, dto);
  }
}