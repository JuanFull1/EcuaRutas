import {
  ChangeDetectorRef,
  Component,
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
  firstValueFrom
} from 'rxjs';

import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';

import {
  ClienteApiService,
  PagoCliente,
  ResumenCompraCliente
} from '../../services/cliente-api.service';


@Component({
  selector: 'app-historial-compras',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule
  ],
  templateUrl: './historial-compras.html',
  styleUrl: './historial-compras.css'
})
export class HistorialCompras
  implements OnInit, OnDestroy {

  private readonly clienteApi =
    inject(ClienteApiService);

  private readonly cdr =
    inject(ChangeDetectorRef);


  compras:
    ResumenCompraCliente[] = [];

  comprasFiltradas:
    ResumenCompraCliente[] = [];


  cargando = false;

  error = '';

  filtroEstado = 'TODOS';


  modalPagoAbierto = false;

  compraSeleccionada:
    ResumenCompraCliente | null = null;

  pagoActual:
    PagoCliente | null = null;

  pagosHistorial: PagoCliente[] = [];

  get intentosAnteriores(): PagoCliente[] {
    return this.pagosHistorial.filter(p => p.id !== this.pagoActual?.id);
  }

  metodoPago:
    'TRANSFERENCIA' | 'DEPOSITO' =
      'TRANSFERENCIA';

  archivoComprobante:
    File | null = null;

  nombreArchivo = '';

  cargandoPago = false;

  procesandoPago = false;

  errorPago = '';

  mensajePago = '';


  private readonly sanitizador = inject(DomSanitizer);
  private solicitudComprobanteCliente = 0;
  comprobanteClienteUrl: string | null = null;
  comprobanteClientePdf: SafeResourceUrl | null = null;
  comprobanteClienteEsPdf = false;
  comprobanteClienteTipo = '';
  comprobanteClientePagoId: number | null = null;
  cargandoComprobanteCliente = false;
  errorComprobanteCliente = '';

  verComprobanteEnviado(pago?: PagoCliente): void {
    const seleccionado = pago ?? this.pagoActual;
    if (!seleccionado?.comprobanteDisponible || this.cargandoComprobanteCliente) return;
    this.cerrarVistaComprobanteCliente();
    const idPago = seleccionado.id;
    const solicitud = this.solicitudComprobanteCliente;
    this.cargandoComprobanteCliente = true;

    this.clienteApi.obtenerComprobanteEnviado(idPago).subscribe({
      next: archivo => {
        if (solicitud !== this.solicitudComprobanteCliente) return;
        this.cargandoComprobanteCliente = false;
        const tipo = archivo.type.toLowerCase();
        if (!archivo.size || (!tipo.startsWith('image/') && tipo !== 'application/pdf')) {
          this.errorComprobanteCliente = 'No se puede visualizar este comprobante.';
          this.cdr.markForCheck();
          return;
        }
        this.comprobanteClienteUrl = URL.createObjectURL(archivo);
        this.comprobanteClientePagoId = idPago;
        this.comprobanteClienteTipo = tipo;
        this.comprobanteClienteEsPdf = tipo === 'application/pdf';
        this.comprobanteClientePdf = this.comprobanteClienteEsPdf
          ? this.sanitizador.bypassSecurityTrustResourceUrl(this.comprobanteClienteUrl)
          : null;
        this.cdr.markForCheck();
      },
      error: error => {
        if (solicitud !== this.solicitudComprobanteCliente) return;
        this.cargandoComprobanteCliente = false;
        this.errorComprobanteCliente = error?.error?.mensaje ??
          'No se pudo recuperar tu comprobante.';
        this.cdr.markForCheck();
      }
    });
  }

  descargarComprobanteEnviado(): void {
    if (!this.comprobanteClienteUrl || !this.comprobanteClientePagoId) return;
    const extension = this.comprobanteClienteEsPdf ? 'pdf' :
      this.comprobanteClienteTipo === 'image/png' ? 'png' : 'jpg';
    const enlace = document.createElement('a');
    enlace.href = this.comprobanteClienteUrl;
    enlace.download = `comprobante-pago-${this.comprobanteClientePagoId}.${extension}`;
    document.body.appendChild(enlace);
    enlace.click();
    enlace.remove();
  }

  cerrarVistaComprobanteCliente(): void {
    ++this.solicitudComprobanteCliente;
    if (this.comprobanteClienteUrl) URL.revokeObjectURL(this.comprobanteClienteUrl);
    this.comprobanteClienteUrl = null;
    this.comprobanteClientePagoId = null;
    this.comprobanteClientePdf = null;
    this.comprobanteClienteEsPdf = false;
    this.comprobanteClienteTipo = '';
    this.cargandoComprobanteCliente = false;
    this.errorComprobanteCliente = '';
    this.cdr.markForCheck();
  }

  ngOnDestroy(): void {
    ++this.solicitudComprobanteCliente;
    if (this.comprobanteClienteUrl) URL.revokeObjectURL(this.comprobanteClienteUrl);
  }


  ngOnInit(): void {

    this.cargarHistorial();
  }


  cargarHistorial(): void {

    this.cargando = true;

    this.error = '';

    this.clienteApi
      .obtenerHistorial()
      .subscribe({

        next: compras => {

          this.compras =
            compras;

          this.aplicarFiltros();

          this.cargando =
            false;

          this.cdr
            .markForCheck();
        },

        error: () => {

          this.error =
            'No se pudo cargar el historial de compras.';

          this.cargando =
            false;

          this.cdr
            .markForCheck();
        }
      });
  }


  aplicarFiltros(): void {
    this.comprasFiltradas = this.filtroEstado === 'TODOS'
      ? [...this.compras]
      : this.compras.filter(compra =>
          this.filtroEstado === 'PAGO_DEVUELTO'
            ? compra.estadoPago === 'DEVUELTO'
            : compra.estado === this.filtroEstado
        );
  }


  abrirPago(
    compra: ResumenCompraCliente
  ): void {

    this.cerrarVistaComprobanteCliente();

    this.compraSeleccionada =
      compra;

    this.modalPagoAbierto =
      true;

    this.pagoActual =
      null;
    this.pagosHistorial = [];

    this.metodoPago =
      'TRANSFERENCIA';

    this.archivoComprobante =
      null;

    this.nombreArchivo =
      '';

    this.errorPago =
      '';

    this.mensajePago =
      '';

    this.cargarPagoActual();
  }


  cerrarPago(): void {

    if (this.procesandoPago) {
      return;
    }

    this.cerrarVistaComprobanteCliente();

    this.modalPagoAbierto =
      false;

    this.compraSeleccionada =
      null;

    this.pagoActual =
      null;
    this.pagosHistorial = [];

    this.archivoComprobante =
      null;

    this.nombreArchivo =
      '';

    this.errorPago =
      '';

    this.mensajePago =
      '';
  }


  cargarPagoActual(): void {

    if (!this.compraSeleccionada) {
      return;
    }

    this.cargandoPago =
      true;

    this.errorPago =
      '';

    this.clienteApi
      .obtenerPagosVenta(
        this.compraSeleccionada
          .ventaId
      )
      .subscribe({

        next: pagos => {

          this.pagosHistorial = pagos;

          // La venta puede tener varios intentos de pago.
          // Mostrar siempre el registro mas reciente.
          this.pagoActual = pagos.length > 0
            ? pagos.reduce((ultimo, actual) =>
                actual.id > ultimo.id ? actual : ultimo
              )
            : null;

          if (
            this.pagoActual?.metodo ===
              'TRANSFERENCIA' ||
            this.pagoActual?.metodo ===
              'DEPOSITO'
          ) {

            this.metodoPago =
              this.pagoActual.metodo;
          }

          this.cargandoPago =
            false;

          this.cdr
            .markForCheck();
        },

        error: error => {

          this.pagosHistorial = [];
          this.errorPago =
            error?.error?.mensaje ??
            'No se pudo consultar el estado del pago.';

          this.cargandoPago =
            false;

          this.cdr
            .markForCheck();
        }
      });
  }


  seleccionarArchivo(
    event: Event
  ): void {

    this.errorPago =
      '';

    this.mensajePago =
      '';

    const input =
      event.target as
        HTMLInputElement;

    const archivo =
      input.files?.[0] ??
      null;

    if (!archivo) {

      this.archivoComprobante =
        null;

      this.nombreArchivo =
        '';

      return;
    }

    const formatosPermitidos =
      [
        'image/jpeg',
        'image/png',
        'application/pdf'
      ];

    if (
      !formatosPermitidos.includes(
        archivo.type
      )
    ) {

      this.archivoComprobante =
        null;

      this.nombreArchivo =
        '';

      input.value = '';

      this.errorPago =
        'Solo se permiten archivos JPG, JPEG, PNG o PDF.';

      return;
    }

    const cincoMb =
      5 * 1024 * 1024;

    if (
      archivo.size >
      cincoMb
    ) {

      this.archivoComprobante =
        null;

      this.nombreArchivo =
        '';

      input.value = '';

      this.errorPago =
        'El comprobante no puede superar los 5 MB.';

      return;
    }

    this.archivoComprobante =
      archivo;

    this.nombreArchivo =
      archivo.name;
  }


  async enviarComprobante():
    Promise<void> {

    if (
      !this.compraSeleccionada
    ) {
      return;
    }

    if (
      !this.archivoComprobante
    ) {

      this.errorPago =
        'Selecciona la foto o PDF del comprobante.';

      return;
    }

    if (
      this.pagoActual?.estado ===
        'EN_REVISION'
    ) {

      this.errorPago =
        'El comprobante ya está en revisión.';

      return;
    }

    if (
      this.pagoActual?.estado ===
        'APROBADO'
    ) {

      this.errorPago =
        'Este pago ya fue aprobado.';

      return;
    }

    this.procesandoPago =
      true;

    this.errorPago =
      '';

    this.mensajePago =
      '';

    try {

      let pagoId:
        number;

      /*
       * Si ya existe un pago PENDIENTE
       * significa que el usuario registró
       * el método pero todavía no pudo
       * adjuntar el archivo.
       */
      if (
        this.pagoActual?.estado ===
        'PENDIENTE'
      ) {

        pagoId =
          this.pagoActual.id;

      } else {

        const registro =
          await firstValueFrom(
            this.clienteApi
              .registrarPago(
                this.compraSeleccionada
                  .ventaId,
                this.metodoPago
              )
          );

        pagoId =
          registro.pagoId;
      }

      const respuesta =
        await firstValueFrom(
          this.clienteApi
            .subirComprobante(
              pagoId,
              this.archivoComprobante
            )
        );

      this.pagoActual =
        respuesta.pago;
      this.pagosHistorial = [respuesta.pago,
        ...this.pagosHistorial.filter(p => p.id !== respuesta.pago.id)];

      this.mensajePago =
        'Comprobante enviado correctamente. Ahora está pendiente de revisión por la cooperativa.';

      this.archivoComprobante =
        null;

      this.nombreArchivo =
        '';

      this.cargarHistorial();

    } catch (error: any) {

      this.errorPago =
        error?.error?.mensaje ??
        'No se pudo enviar el comprobante.';
    } finally {

      this.procesandoPago =
        false;

      this.cdr
        .markForCheck();
    }
  }


  puedePagar(
    compra: ResumenCompraCliente
  ): boolean {

    return [
      'RESERVADA',
      'PENDIENTE_PAGO'
    ].includes(
      compra.estado
    );
  }


  get totalCompras():
    number {

    return this.compras.length;
  }


  get totalGastado():
    number {

    return this.compras
      .filter(
        compra =>
          [
            'CONFIRMADA',
            'PAGADA'
          ].includes(
            compra.estado
          )
      )
      .reduce(
        (
          total,
          compra
        ) =>
          total +
          compra.total,
        0
      );
  }


  get comprasConfirmadas():
    number {

    return this.compras
      .filter(
        compra =>
          [
            'CONFIRMADA',
            'PAGADA'
          ].includes(
            compra.estado
          )
      )
      .length;
  }


  get estadosDisponibles(): string[] {
    const estados = [...new Set(this.compras.map(c => c.estado))].sort();
    if (this.compras.some(c => c.estadoPago === 'DEVUELTO')) {
      estados.push('PAGO_DEVUELTO');
    }
    return estados;
  }


  get pagoEnRevision():
    boolean {

    return (
      this.pagoActual?.estado ===
      'EN_REVISION'
    );
  }


  get pagoAprobado():
    boolean {

    return (
      this.pagoActual?.estado ===
      'APROBADO'
    );
  }


  get pagoDevuelto(): boolean {
    return this.pagoActual?.estado === 'DEVUELTO';
  }

  get pagoRechazado():
    boolean {

    return (
      this.pagoActual?.estado ===
      'RECHAZADO'
    );
  }
}
