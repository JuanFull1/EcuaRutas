import {
  ChangeDetectorRef,
  Component,
  Input,
  OnInit,
  OnDestroy,
  inject
} from '@angular/core';

import {
  CommonModule
} from '@angular/common';

import {
  FormsModule
} from '@angular/forms';

import {
  HttpClient,
  HttpParams
} from '@angular/common/http';

import {
  API_URL
} from '../../services/api.config';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';


interface PagoRevisionAsiento {

  documento: string;

  pasajero: string;

  numeroAsiento: string;

  precioFinal: number;
}


interface PagoRevision {

  pagoId: number;

  ventaId: number;

  codigoVenta: string;

  metodo: string;

  monto: number;

  estado: string;

  comprobanteDisponible: boolean;

  observacion: string | null;

  creadoEn: string;

  validadoEn: string | null;

  viajeId: number;

  rutaNombre: string;

  salidaProgramada: string;

  origen: string;

  destino: string;

  asientos:
    PagoRevisionAsiento[];
}


@Component({
  selector:
    'app-validacion-pagos',

  standalone: true,

  imports: [
    CommonModule,
    FormsModule
  ],

  templateUrl:
    './validacion-pagos.html',

  styleUrl:
    './validacion-pagos.css'
})
export class ValidacionPagos
  implements OnInit, OnDestroy {

  private readonly http =
    inject(HttpClient);

  private readonly sanitizador =
    inject(DomSanitizer);

  vistaPreviaUrl: string | null = null;
  vistaPreviaPdf: SafeResourceUrl | null = null;
  vistaPreviaEsPdf = false;

  private readonly cdr =
    inject(ChangeDetectorRef);


  @Input() ventaIdFiltro: number | null = null;
  @Input() modoDetalle = false;

  pagos:
    PagoRevision[] = [];


  estadoFiltro =
    'EN_REVISION';


  cargando =
    false;

  error =
    '';

  mensaje =
    '';


  procesandoId:
    number | null =
      null;


  abriendoId:
    number | null =
      null;


  pagoSeleccionado:
    PagoRevision | null =
      null;


  accion:
    'APROBAR' |
    'RECHAZAR' |
    'DEVOLVER' |
    null =
      null;


  observacion =
    '';

  errorModal =
    '';


  ngOnDestroy(): void {
    if (this.vistaPreviaUrl) {
      URL.revokeObjectURL(this.vistaPreviaUrl);
    }
  }

  cerrarVistaPrevia(): void {
    if (this.vistaPreviaUrl) {
      URL.revokeObjectURL(this.vistaPreviaUrl);
    }

    this.vistaPreviaUrl = null;
    this.vistaPreviaPdf = null;
    this.vistaPreviaEsPdf = false;
    this.cdr.markForCheck();
  }

  paginaPagos = 1;
  readonly tamanoPaginaPagos = 10;

  get pagosFiltrados(): PagoRevision[] {
    return this.ventaIdFiltro === null
      ? this.pagos
      : this.pagos.filter(pago => pago.ventaId === this.ventaIdFiltro);
  }

  get totalPaginasPagos(): number {
    return Math.max(1, Math.ceil(this.pagosFiltrados.length / this.tamanoPaginaPagos));
  }

  get pagosVisibles(): PagoRevision[] {
    const inicio = (this.paginaPagos - 1) * this.tamanoPaginaPagos;
    return this.pagosFiltrados.slice(inicio, inicio + this.tamanoPaginaPagos);
  }

  cambiarPaginaPagos(pagina: number): void {
    if (pagina < 1 || pagina > this.totalPaginasPagos) return;
    this.paginaPagos = pagina;
    this.cdr.markForCheck();
  }

  ngOnInit(): void {
    if (this.ventaIdFiltro !== null) {
      this.estadoFiltro = '';
    }
    this.cargar();
  }


  cargar(): void {
    this.paginaPagos = 1;

    this.cargando =
      true;

    this.error =
      '';

    this.mensaje =
      '';

    let params =
      new HttpParams();

    if (
      this.estadoFiltro
    ) {

      params =
        params.set(
          'estado',
          this.estadoFiltro
        );
    }

    this.http.get<
      PagoRevision[]
    >(
      `${API_URL}/pagos/oficina`,
      {
        params
      }
    ).subscribe({

      next: pagos => {

        this.pagos =
          pagos;

        this.cargando =
          false;

        this.cdr
          .markForCheck();
      },

      error: error => {

        this.error =
          error?.error?.mensaje ??
          'No se pudieron cargar los pagos.';

        this.cargando =
          false;

        this.cdr
          .markForCheck();
      }
    });
  }


  verComprobante(
    pago: PagoRevision
  ): void {

    if (this.abriendoId !== null) {
      return;
    }

    this.cerrarVistaPrevia();

    this.abriendoId = pago.pagoId;
    this.error = '';

    this.http.get(
      `${API_URL}/pagos/oficina/${pago.pagoId}/comprobante`,
      {
        responseType: 'blob'
      }
    ).subscribe({

      next: archivo => {

        this.abriendoId = null;

        if (!archivo.size) {
          this.error = 'El comprobante está vacío.';
          this.cdr.markForCheck();
          return;
        }

        const tipo = archivo.type.toLowerCase();

        const esPdf =
          tipo.includes('application/pdf');

        const esImagen =
          tipo.startsWith('image/');

        if (!esPdf && !esImagen) {
          this.error =
            'No se puede mostrar este formato. Utiliza la opción Descargar.';
          this.cdr.markForCheck();
          return;
        }

        const url = URL.createObjectURL(archivo);

        this.vistaPreviaUrl = url;
        this.vistaPreviaEsPdf = esPdf;

        this.vistaPreviaPdf = esPdf
          ? this.sanitizador.bypassSecurityTrustResourceUrl(url)
          : null;

        this.cdr.markForCheck();
      },

      error: error => {

        this.error =
          error?.error?.mensaje ??
          'No se pudo visualizar el comprobante.';

        this.abriendoId = null;

        this.cdr.markForCheck();
      }
    });
  }


  descargarComprobante(
    pago: PagoRevision
  ): void {

    if (
      this.abriendoId !==
      null
    ) {
      return;
    }

    this.abriendoId =
      pago.pagoId;

    this.error =
      '';

    this.http.get(
      `${API_URL}/pagos/oficina/${pago.pagoId}/comprobante`,
      {
        params:
          new HttpParams()
            .set(
              'descargar',
              'true'
            ),

        responseType:
          'blob',

        observe:
          'response'
      }
    ).subscribe({

      next: respuesta => {

        if (
          !respuesta.body
        ) {

          this.error =
            'El comprobante está vacío.';

          this.abriendoId =
            null;

          return;
        }

        const disposicion =
          respuesta.headers.get(
            'content-disposition'
          );

        let nombre =
          `comprobante-pago-${pago.pagoId}`;

        if (disposicion) {

          const coincidencia =
            disposicion.match(
              /filename\*?=(?:UTF-8''|")?([^";]+)/i
            );

          if (
            coincidencia?.[1]
          ) {

            try {

              nombre =
                decodeURIComponent(
                  coincidencia[1]
                    .replaceAll(
                      '"',
                      ''
                    )
                    .trim()
                );

            } catch {

              nombre =
                coincidencia[1]
                  .replaceAll(
                    '"',
                    ''
                  )
                  .trim();
            }
          }
        }

        const url =
          URL.createObjectURL(
            respuesta.body
          );

        const enlace =
          document.createElement(
            'a'
          );

        enlace.href =
          url;

        enlace.download =
          nombre;

        document.body
          .appendChild(
            enlace
          );

        enlace.click();

        enlace.remove();

        URL.revokeObjectURL(
          url
        );

        this.abriendoId =
          null;

        this.cdr
          .markForCheck();
      },

      error: error => {

        this.error =
          error?.error?.mensaje ??
          'No se pudo descargar el comprobante.';

        this.abriendoId =
          null;

        this.cdr
          .markForCheck();
      }
    });
  }


  abrirAprobar(
    pago: PagoRevision
  ): void {

    this.pagoSeleccionado =
      pago;

    this.accion =
      'APROBAR';

    this.observacion =
      '';

    this.errorModal =
      '';
  }


  abrirDevolver(pago: PagoRevision): void {
    this.pagoSeleccionado = pago;
    this.accion = 'DEVOLVER';
    this.observacion = '';
    this.errorModal = '';
  }

  abrirRechazar(
    pago: PagoRevision
  ): void {

    this.pagoSeleccionado =
      pago;

    this.accion =
      'RECHAZAR';

    this.observacion =
      '';

    this.errorModal =
      '';
  }


  cerrarModal(): void {

    if (
      this.procesandoId !==
      null
    ) {
      return;
    }

    this.pagoSeleccionado =
      null;

    this.accion =
      null;

    this.observacion =
      '';

    this.errorModal =
      '';
  }


  confirmarAccion(): void {

    if (
      !this.pagoSeleccionado ||
      !this.accion
    ) {
      return;
    }

    if (
      (this.accion === 'RECHAZAR' || this.accion === 'DEVOLVER') &&
      !this.observacion.trim()
    ) {

      this.errorModal =
        'Debes indicar el motivo o la corrección solicitada.';

      return;
    }

    this.procesandoId =
      this.pagoSeleccionado
        .pagoId;

    this.errorModal =
      '';

    const endpoint =
      this.accion === 'APROBAR'
        ? 'aprobar'
        : this.accion === 'DEVOLVER'
          ? 'devolver'
          : 'rechazar';

    const pagoId =
      this.pagoSeleccionado
        .pagoId;

    this.http.post(
      `${API_URL}/pagos/oficina/${pagoId}/${endpoint}`,
      {
        observacion:
          this.observacion
            .trim() ||
          null
      }
    ).subscribe({

      next: () => {

        const fueAprobado =
          this.accion ===
          'APROBAR';

        const mensajeResultado = fueAprobado
          ? 'Pago aprobado. Los boletos fueron emitidos correctamente.'
          : this.accion === 'DEVOLVER'
            ? 'Comprobante devuelto para correccion. Cliente notificado.'
            : 'Pago rechazado y cliente notificado.';

        this.procesandoId =
          null;

        this.pagoSeleccionado =
          null;

        this.accion =
          null;

        this.observacion =
          '';

        this.cargar();
        this.mensaje = mensajeResultado;
        this.cdr.markForCheck();
      },

      error: error => {

        const detalle = typeof error?.error?.mensaje === 'string'
          ? error.error.mensaje.trim()
          : '';
        const codigo = Number(error?.status ?? 0);

        this.errorModal = detalle || (
          codigo === 404
            ? 'La API no reconoce esta accion (404). Reinicia el backend .NET para cargar la ruta de devolucion.'
            : codigo === 403
              ? 'No tienes permisos para revisar este pago (403). Comprueba la cooperativa del oficinista.'
              : codigo === 409
                ? 'El pago ya no esta EN_REVISION o la venta no permite esta accion (409). Actualiza la lista.'
                : codigo === 500
                  ? 'El servidor devolvio un error interno (500). Comprueba las restricciones de la BD y la consola de la API.'
                  : codigo === 0
                    ? 'No se pudo conectar con la API. Comprueba que el backend este ejecutandose.'
                    : `No se pudo procesar el pago (HTTP ${codigo}).`
        );

        this.procesandoId =
          null;

        this.cdr
          .markForCheck();
      }
    });
  }


  get tituloModal():
    string {

    return this.accion === 'APROBAR'
      ? 'Aprobar comprobante'
      : this.accion === 'DEVOLVER'
        ? 'Devolver comprobante para correccion'
        : 'Rechazar comprobante';
  }
}
