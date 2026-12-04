import {
  ChangeDetectorRef,
  Component,
  ElementRef,
  OnInit,
  inject,
  viewChild
} from '@angular/core';

import {
  CommonModule,
  DatePipe,
  DecimalPipe
} from '@angular/common';

import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../../../services/auth.service';
import { CompraPendienteService } from '../../../services/compra-pendiente.service';

import {
  ClienteApiService,
  LugarCliente,
  ViajeCliente,
  AsientoDisponibleCliente,
  AcompananteReserva,
  ReservaClienteResponse
} from '../../services/cliente-api.service';

import { FrecuenciaDestacada } from '../../../services/publicidad.service';
import { BannerViaje } from '../../components/banner-viaje';
import { RutasDestacadas } from '../../components/rutas-destacadas';

import {
  AsientoMapa,
  MapaAsientos,
  PosicionAsiento
} from '../../../shared/mapa-asientos/mapa-asientos';

@Component({
  selector: 'app-buscar-viajes',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    RouterLink,
    DatePipe,
    DecimalPipe,
    MapaAsientos,
    BannerViaje,
    RutasDestacadas
  ],
  templateUrl: './buscar-viajes.html',
  styleUrl: './buscar-viajes.css'
})
export class BuscarViajes implements OnInit {

  private readonly clienteApi =
    inject(ClienteApiService);

  private readonly cdr =
    inject(ChangeDetectorRef);

  private readonly authService =
    inject(AuthService);

  private readonly router =
    inject(Router);

  private readonly compraPendiente =
    inject(CompraPendienteService);

  private readonly dialogoReserva =
    viewChild.required<ElementRef<HTMLDialogElement>>(
      'dialogoReserva'
    );

  lugares: LugarCliente[] = [];
  viajes: ViajeCliente[] = [];

  origenLugarId: number | null = null;
  destinoLugarId: number | null = null;

  fecha = '';

  cooperativaFiltro = '';
  precioMaximo: number | null = null;

  cargandoLugares = false;
  buscando = false;
  busquedaRealizada = false;

  error = '';

  viajeSeleccionado: ViajeCliente | null = null;

  private detallesAbiertos = new Set<number>();

  detallesVisibles(viajeId: number): boolean {
    return this.detallesAbiertos.has(viajeId);
  }

  alternarDetalles(viajeId: number): void {
    if (this.detallesAbiertos.has(viajeId)) {
      this.detallesAbiertos.delete(viajeId);
    } else {
      this.detallesAbiertos.add(viajeId);
    }
  }

  asientosDisponibles: AsientoDisponibleCliente[] = [];

  // Asientos elegidos: el primero es el del titular; los demás son acompañantes.
  seleccionadosIds: number[] = [];

  acompanantes: AcompananteReserva[] = [];

  readonly maxAsientosPorCompra = 5;

  get asientoSeleccionadoId(): number | null {
    return this.seleccionadosIds[0] ?? null;
  }

  set asientoSeleccionadoId(id: number | null) {
    this.seleccionadosIds = id ? [id] : [];
  }

  get totalSeleccion(): number {
    return this.asientosDisponibles
      .filter(a => this.seleccionadosIds.includes(a.asientoBusId))
      .reduce((suma, a) => suma + a.precioFinal, 0);
  }

  /** Asientos elegidos con su precio, para el desglose previo a la compra. */
  get detalleSeleccion(): AsientoDisponibleCliente[] {
    return this.seleccionadosIds
      .map(id => this.asientosDisponibles.find(a => a.asientoBusId === id))
      .filter((a): a is AsientoDisponibleCliente => !!a);
  }

  numeroAsiento(asientoBusId: number): string {
    return this.asientosDisponibles
      .find(a => a.asientoBusId === asientoBusId)?.numero ?? '';
  }

  documento = '';
  documentoDesdePerfil = false;

  cargandoAsientos = false;
  reservando = false;

  errorReserva = '';

  reservaCreada: ReservaClienteResponse | null = null;

  ngOnInit(): void {

    this.cargarLugares();

    this.restaurarCompraPendiente();

    this.clienteApi.obtenerCedulaCliente().subscribe({
      next: perfil => {

        const cedulaPerfil =
          perfil.cedula?.trim() ?? '';

        this.documentoDesdePerfil =
          /^\d{10}$/.test(cedulaPerfil);

        this.documento =
          this.documentoDesdePerfil
            ? cedulaPerfil
            : '';

        this.cdr.markForCheck();
      },

      error: () => {
        // Si la cuenta no tiene cédula,
        // el cliente podrá ingresarla al reservar.
      }
    });
  }

  cargarLugares(): void {

    this.cargandoLugares = true;
    this.error = '';

    this.clienteApi.obtenerLugares().subscribe({

      next: lugares => {

        this.lugares = lugares;

        this.cargandoLugares = false;

        this.cdr.markForCheck();
      },

      error: () => {

        this.error =
          'No se pudieron cargar los lugares disponibles.';

        this.cargandoLugares = false;

        this.cdr.markForCheck();
      }
    });
  }

  buscarViajes(): void {

    this.error = '';

    if (
      !this.origenLugarId ||
      !this.destinoLugarId ||
      !this.fecha
    ) {
      this.error =
        'Seleccione origen, destino y fecha.';
      return;
    }

    if (
      this.origenLugarId ===
      this.destinoLugarId
    ) {
      this.error =
        'El origen y destino deben ser diferentes.';
      return;
    }

    this.buscando = true;
    this.busquedaRealizada = false;

    this.viajes = [];

    this.clienteApi.buscarViajes(
      this.origenLugarId,
      this.destinoLugarId,
      this.fecha
    ).subscribe({

      next: viajes => {

        this.viajes = viajes;

        this.busquedaRealizada = true;
        this.buscando = false;

        this.cdr.markForCheck();
      },

      error: () => {

        this.error =
          'No se pudo realizar la búsqueda de viajes.';

        this.buscando = false;

        this.cdr.markForCheck();
      }
    });
  }

  // Al tocar una ruta destacada se llenan origen, destino y fecha y se busca.
  usarRutaDestacada(ruta: FrecuenciaDestacada): void {

    this.origenLugarId = ruta.origenLugarId;
    this.destinoLugarId = ruta.destinoLugarId;

    this.fecha =
      new Date(ruta.proximaSalida).toLocaleDateString(
        'en-CA',
        { timeZone: 'America/Guayaquil' }
      );

    this.buscarViajes();
  }

  get cooperativasDisponibles(): string[] {

    return [
      ...new Set(
        this.viajes.map(
          viaje => viaje.cooperativa
        )
      )
    ].sort();
  }

  get viajesFiltrados(): ViajeCliente[] {

    return this.viajes.filter(viaje => {

      const coincideCooperativa =
        !this.cooperativaFiltro ||
        viaje.cooperativa ===
          this.cooperativaFiltro;

      const coincidePrecio =
        this.precioMaximo === null ||
        viaje.precioBase <=
          this.precioMaximo;

      return (
        coincideCooperativa &&
        coincidePrecio
      );
    });
  }

  get pisosMapa(): number {

    if (
      this.asientosDisponibles.length === 0
    ) {
      return 1;
    }

    return Math.max(
      1,
      ...this.asientosDisponibles.map(
        asiento => asiento.piso
      )
    );
  }

  get filasMapa(): number {

    if (
      this.asientosDisponibles.length === 0
    ) {
      return 1;
    }

    return Math.max(
      1,
      ...this.asientosDisponibles.map(
        asiento => asiento.fila ?? 1
      )
    );
  }

  get columnasMapa(): number {

    if (
      this.asientosDisponibles.length === 0
    ) {
      return 1;
    }

    return Math.max(
      1,
      ...this.asientosDisponibles.map(
        asiento => asiento.columna ?? 1
      )
    );
  }

  get asientoSeleccionado():
    AsientoDisponibleCliente | null {

    if (!this.asientoSeleccionadoId) {
      return null;
    }

    return (
      this.asientosDisponibles.find(
        asiento =>
          asiento.asientoBusId ===
          this.asientoSeleccionadoId
      ) ?? null
    );
  }

  get posicionSeleccionada():
    PosicionAsiento | null {

    const asiento =
      this.asientoSeleccionado;

    if (!asiento) {
      return null;
    }

    return {
      piso: asiento.piso,
      fila: asiento.fila,
      columna: asiento.columna
    };
  }

  get asientosMapa(): AsientoMapa[] {

    return this.asientosDisponibles.map(
      asiento => {

        const seleccionado =
          this.seleccionadosIds.includes(
            asiento.asientoBusId
          );

        return {
          numero:
            asiento.numero,

          piso:
            asiento.piso,

          fila:
            asiento.fila,

          columna:
            asiento.columna,

          tipoId:
            asiento.tipoAsientoId,

          tipoNombre:
            asiento.tipoAsiento,

          colorIndex:
            this.colorTipo(
              asiento.tipoAsientoId
            ),

          precio:
            asiento.precioFinal,

          estado:
            seleccionado
              ? 'SELECCIONADO'
              : asiento.disponible === false
                ? 'OCUPADO'
                : 'LIBRE'
        };
      }
    );
  }

  // Después de iniciar sesión o registrarse, retoma la compra que quedó pendiente.
  private restaurarCompraPendiente(): void {

    if (!this.authService.tieneRol('CLIENTE')) {
      return;
    }

    const pendiente = this.compraPendiente.obtener();

    if (!pendiente) {
      return;
    }

    this.compraPendiente.limpiar();

    this.origenLugarId = pendiente.origenLugarId;
    this.destinoLugarId = pendiente.destinoLugarId;
    this.fecha = pendiente.fecha;
    this.buscando = true;

    this.clienteApi
      .buscarViajes(
        pendiente.origenLugarId,
        pendiente.destinoLugarId,
        pendiente.fecha
      )
      .subscribe({

        next: viajes => {

          this.viajes = viajes;
          this.busquedaRealizada = true;
          this.buscando = false;

          const viaje = viajes.find(
            v => v.viajeId === pendiente.viajeId
          );

          if (viaje) {
            this.abrirReserva(viaje, pendiente.asientoBusId);
          }

          this.cdr.markForCheck();
        },

        error: () => {
          this.buscando = false;
          this.cdr.markForCheck();
        }
      });
  }

  limpiarFiltros(): void {

    this.cooperativaFiltro = '';
    this.precioMaximo = null;
  }

  abrirReserva(
    viaje: ViajeCliente,
    asientoPreseleccionadoId?: number
  ): void {

    this.viajeSeleccionado =
      viaje;

    this.asientosDisponibles = [];

    this.seleccionadosIds = [];

    this.acompanantes = [];

    this.errorReserva = '';

    this.reservaCreada = null;

    this.cargandoAsientos = true;

    this.dialogoReserva()
      .nativeElement
      .showModal();

    this.clienteApi
      .obtenerAsientosDisponibles(viaje)
      .subscribe({

        next: respuesta => {

          this.asientosDisponibles =
            respuesta.asientos;

          if (
            asientoPreseleccionadoId &&
            respuesta.asientos.some(
              a =>
                a.asientoBusId === asientoPreseleccionadoId &&
                a.disponible !== false
            )
          ) {
            this.asientoSeleccionadoId =
              asientoPreseleccionadoId;
          }

          this.cargandoAsientos = false;

          this.cdr.markForCheck();
        },

        error: () => {

          this.errorReserva =
            'No se pudieron consultar los asientos. Actualiza e inténtalo de nuevo.';

          this.cargandoAsientos = false;

          this.cdr.markForCheck();
        }
      });
  }

  seleccionarCelda(
    posicion: PosicionAsiento
  ): void {

    const asiento =
      this.asientosDisponibles.find(
        item =>
          item.piso === posicion.piso &&
          item.fila === posicion.fila &&
          item.columna === posicion.columna
      );

    if (!asiento) {
      return;
    }

    if (asiento.disponible === false) {
      return;
    }

    const id = asiento.asientoBusId;

    if (this.seleccionadosIds.includes(id)) {
      this.seleccionadosIds =
        this.seleccionadosIds.filter(x => x !== id);
    } else {
      if (this.seleccionadosIds.length >= this.maxAsientosPorCompra) {
        this.errorReserva =
          `Puedes comprar hasta ${this.maxAsientosPorCompra} boletos por operación.`;
        return;
      }
      this.seleccionadosIds = [...this.seleccionadosIds, id];
    }

    // Acompañantes = todos los asientos elegidos menos el del titular.
    this.acompanantes =
      this.seleccionadosIds.slice(1).map(
        asientoBusId =>
          this.acompanantes.find(a => a.asientoBusId === asientoBusId) ?? {
            asientoBusId,
            documento: '',
            nombres: '',
            apellidos: ''
          }
      );

    this.errorReserva = '';
  }

  cerrarReserva(): void {

    if (this.reservando) {
      return;
    }

    this.dialogoReserva()
      .nativeElement
      .close();

    this.viajeSeleccionado = null;

    this.asientosDisponibles = [];

    this.seleccionadosIds = [];

    this.acompanantes = [];

    this.errorReserva = '';

    this.reservaCreada = null;
  }

  reservar(): void {

    if (
      !this.viajeSeleccionado ||
      !this.asientoSeleccionadoId ||
      this.reservando
    ) {
      return;
    }

    // Sin sesión de cliente: guarda la selección y pide iniciar sesión.
    if (!this.authService.tieneRol('CLIENTE')) {

      if (this.authService.estaAutenticado()) {
        this.errorReserva =
          'Para comprar pasajes ingresa con una cuenta de cliente.';
        return;
      }

      if (
        this.origenLugarId &&
        this.destinoLugarId &&
        this.asientoSeleccionadoId
      ) {
        this.compraPendiente.guardar({
          origenLugarId: this.origenLugarId,
          destinoLugarId: this.destinoLugarId,
          fecha: this.fecha,
          viajeId: this.viajeSeleccionado.viajeId,
          asientoBusId: this.asientoSeleccionadoId
        });
      }

      this.dialogoReserva().nativeElement.close();

      void this.router.navigate(['/login'], {
        queryParams: { returnUrl: '/cliente/buscar-viajes' }
      });

      return;
    }

    if (
      !/^\d{10}$/.test(
        this.documento.trim()
      )
    ) {
      this.errorReserva =
        'Ingresa tu cédula de 10 dígitos.';
      return;
    }

    const asiento =
      this.asientoSeleccionado;

    if (
      !asiento ||
      asiento.disponible === false
    ) {
      this.errorReserva =
        'Selecciona un asiento disponible.';
      return;
    }

    for (const acompanante of this.acompanantes) {
      if (!/^\d{10}$/.test(acompanante.documento.trim())) {
        this.errorReserva =
          `Ingresa la cédula de 10 dígitos del pasajero del asiento ${this.numeroAsiento(acompanante.asientoBusId)}.`;
        return;
      }
      if (!acompanante.nombres.trim() || !acompanante.apellidos.trim()) {
        this.errorReserva =
          `Ingresa nombres y apellidos del pasajero del asiento ${this.numeroAsiento(acompanante.asientoBusId)}.`;
        return;
      }
    }

    this.reservando = true;

    this.errorReserva = '';

    this.clienteApi
      .crearReservaCliente({

        viajeId:
          this.viajeSeleccionado.viajeId,

        asientoBusId:
          this.asientoSeleccionadoId,

        origenRutaParadaId:
          this.viajeSeleccionado
            .origenRutaParadaId,

        destinoRutaParadaId:
          this.viajeSeleccionado
            .destinoRutaParadaId,

        documento:
          this.documento.trim(),

        asientos:
          this.acompanantes.map(a => ({
            asientoBusId: a.asientoBusId,
            documento: a.documento.trim(),
            nombres: a.nombres.trim(),
            apellidos: a.apellidos.trim()
          }))

      })
      .subscribe({

        next: reserva => {

          this.reservaCreada =
            reserva;

          this.reservando = false;

          this.cdr.markForCheck();
        },

        error: error => {

          this.errorReserva =
            error?.error?.mensaje ??
            'No se pudo crear la reserva. Puede que el asiento ya no esté disponible.';

          this.reservando = false;

          this.cdr.markForCheck();
        }
      });
  }

  private colorTipo(
    tipoAsientoId: number
  ): number {

    if (
      !Number.isFinite(tipoAsientoId) ||
      tipoAsientoId <= 0
    ) {
      return 0;
    }

    return (
      Math.abs(
        tipoAsientoId - 1
      ) % 6
    );
  }
}