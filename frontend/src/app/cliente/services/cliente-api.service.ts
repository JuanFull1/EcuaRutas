import {
  Injectable,
  inject
} from '@angular/core';

import {
  HttpClient,
  HttpParams
} from '@angular/common/http';

import {
  Observable
} from 'rxjs';

import {
  API_URL
} from '../../services/api.config';


export interface LugarCliente {
  lugarId: number;
  nombre: string;
  provincia?: string;
  canton?: string;
}


export interface ViajeCliente {
  viajeId: number;
  frecuenciaId: number;
  rutaId: number;
  rutaNombre: string;
  codigoFrecuencia?: string;
  salidaProgramada: string;
  estado: string;
  busId: number;
  numeroInternoBus: string;
  placaBus: string;
  capacidadBus: number;
  origenRutaParadaId: number;
  destinoRutaParadaId: number;
  precioBase: number;
  cooperativa: string;

  esDestacada?: boolean;
}


export interface AsientoDisponibleCliente {
  asientoBusId: number;
  numero: string;
  piso: number;
  fila: number;
  columna: number;
  tipoAsientoId: number;
  tipoAsiento: string;
  recargoPorcentaje: number;
  precioBase: number;
  recargoAsiento: number;
  precioFinal: number;
  disponible?: boolean;
}


export interface DisponibilidadClienteResponse {
  viajeId: number;
  origenRutaParadaId: number;
  destinoRutaParadaId: number;
  asientos: AsientoDisponibleCliente[];
}


export interface ReservaClienteRequest {
  viajeId: number;
  asientoBusId: number;
  origenRutaParadaId: number;
  destinoRutaParadaId: number;
  documento: string;

  /** Acompañantes: un asiento y los datos del pasajero de cada uno. */
  asientos?: AcompananteReserva[];
}


export interface AcompananteReserva {

  asientoBusId: number;

  documento: string;

  nombres: string;

  apellidos: string;
}


export interface ReservaClienteResponse {
  codigo: string;
  estado: string;
  total: number;
  expiraEn: string;
}


export interface ResumenCompraCliente {
  ventaId: number;
  codigo: string;
  viajeId: number;
  estado: string;
  estadoPago?: string | null;
  canal: string;
  subtotal: number;
  descuentoTotal: number;
  total: number;
  creadoEn: string;
  expiraEn: string | null;
}


export interface DetalleBoletoCliente {
  boletoId: number;
  ventaId: number;
  codigoVenta: string;
  codigoBoleto: string;
  estadoBoleto: string;
  generadoEn: string;
  archivoUrl: string | null;
  qrToken: string;
  viajeId: number;
  rutaNombre: string;
  origen: string;
  destino: string;
  salidaProgramada: string;
  pasajeroId: number;
  pasajero: string;
  asientoBusId: number;
  numeroAsiento: string;
  precioFinal: number;
}


export interface NotificacionCliente {
  id: number;
  ventaId: number | null;
  tipo: string;
  asunto: string;
  estado: string;
  creadoEn: string;
  enviadoEn: string | null;
}


export interface PagoCliente {
  id: number;
  ventaId: number;
  metodo: string;
  monto: number;
  estado: string;
  comprobanteDisponible: boolean;
  observacion: string | null;
  creadoEn: string;
  validadoEn: string | null;
}


export interface RegistrarPagoResponse {
  mensaje: string;
  pagoId: number;
  ventaId: number;
  metodo: string;
  monto: number;
  estado: string;
}


export interface SubirComprobanteResponse {
  mensaje: string;
  pago: PagoCliente;
}


@Injectable({
  providedIn: 'root'
})
export class ClienteApiService {

  private readonly http =
    inject(HttpClient);

  private readonly clienteUrl =
    `${API_URL}/cliente`;

  private readonly disponibilidadUrl =
    `${API_URL}/Disponibilidad`;

  private readonly pagosUrl =
    `${API_URL}/pagos`;


  obtenerLugares():
    Observable<LugarCliente[]> {

    return this.http.get<
      LugarCliente[]
    >(
      `${this.disponibilidadUrl}/lugares`
    );
  }


  buscarViajes(
    origenLugarId: number,
    destinoLugarId: number,
    fecha: string
  ): Observable<ViajeCliente[]> {

    const params =
      new HttpParams()
        .set(
          'OrigenLugarId',
          origenLugarId.toString()
        )
        .set(
          'DestinoLugarId',
          destinoLugarId.toString()
        )
        .set(
          'Fecha',
          fecha
        );

    return this.http.get<
      ViajeCliente[]
    >(
      `${this.clienteUrl}/viajes`,
      {
        params
      }
    );
  }


  obtenerAsientosDisponibles(
    viaje: ViajeCliente
  ): Observable<
    DisponibilidadClienteResponse
  > {

    const params =
      new HttpParams()
        .set(
          'viajeId',
          viaje.viajeId.toString()
        )
        .set(
          'origenRutaParadaId',
          viaje
            .origenRutaParadaId
            .toString()
        )
        .set(
          'destinoRutaParadaId',
          viaje
            .destinoRutaParadaId
            .toString()
        )
        .set('incluirOcupados', 'true');

    return this.http.get<
      DisponibilidadClienteResponse
    >(
      this.disponibilidadUrl,
      {
        params
      }
    );
  }


  crearReservaCliente(
    request: ReservaClienteRequest
  ): Observable<
    ReservaClienteResponse
  > {

    return this.http.post<
      ReservaClienteResponse
    >(
      `${this.clienteUrl}/reservas`,
      request
    );
  }


  obtenerCedulaCliente():
    Observable<{
      cedula: string | null;
    }> {

    return this.http.get<{
      cedula: string | null;
    }>(
      `${this.clienteUrl}/perfil`
    );
  }


  obtenerHistorial():
    Observable<
      ResumenCompraCliente[]
    > {

    return this.http.get<
      ResumenCompraCliente[]
    >(
      `${this.clienteUrl}/historial`
    );
  }


  obtenerBoletos():
    Observable<
      DetalleBoletoCliente[]
    > {

    return this.http.get<
      DetalleBoletoCliente[]
    >(
      `${this.clienteUrl}/boletos`
    );
  }


  obtenerNotificaciones():
    Observable<
      NotificacionCliente[]
    > {

    return this.http.get<
      NotificacionCliente[]
    >(
      `${API_URL}/notificaciones`
    );
  }


  registrarPago(
    ventaId: number,
    metodo: 'TRANSFERENCIA' | 'DEPOSITO'
  ): Observable<
    RegistrarPagoResponse
  > {

    return this.http.post<
      RegistrarPagoResponse
    >(
      this.pagosUrl,
      {
        ventaId,
        metodo
      }
    );
  }


  obtenerPagosVenta(
    ventaId: number
  ): Observable<
    PagoCliente[]
  > {

    return this.http.get<
      PagoCliente[]
    >(
      `${this.pagosUrl}/venta/${ventaId}`
    );
  }


  obtenerComprobanteEnviado(pagoId: number): Observable<Blob> {
    return this.http.get(
      `${this.pagosUrl}/${pagoId}/comprobante`,
      { responseType: 'blob' }
    );
  }


  subirComprobante(
    pagoId: number,
    archivo: File
  ): Observable<
    SubirComprobanteResponse
  > {

    const formData =
      new FormData();

    formData.append(
      'archivo',
      archivo
    );

    return this.http.post<
      SubirComprobanteResponse
    >(
      `${this.pagosUrl}/${pagoId}/comprobante`,
      formData
    );
  }
}
