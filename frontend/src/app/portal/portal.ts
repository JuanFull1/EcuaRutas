// [CAMBIO] ECR-GEN-0004 - V2: portada publica y exploracion de salidas existentes.
// No modifica compra, reservas, pagos ni seleccion de asientos de ECR-GEN-0005.
import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, ViewChild, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { HttpClient } from '@angular/common/http';
import { API_URL } from '../services/api.config';

import { AuthService } from '../services/auth.service';
import { BuscarViajes } from '../cliente/pages/buscar-viajes/buscar-viajes';
import {
  ClienteApiService,
  LugarCliente,
  ViajeCliente
} from '../cliente/services/cliente-api.service';

interface DestinoPortal {
  ciudad: string;
  zona: string;
  descripcion: string;
  imagen: string;
  lugarId: number | null;
}

interface SalidaPortal {
  viaje: ViajeCliente;
  origenId: number;
  destinoId: number;
  origen: string;
  destino: string;
  fecha: string;
  imagen: string;
}

interface CooperativaPortal {
  nombre: string;
  salida: SalidaPortal;
}

// Contrato de consulta publica: solo salidas con tarifa vigente.
interface SalidaPortalApi extends ViajeCliente {
  origenLugarId: number;
  destinoLugarId: number;
  origen: string;
  destino: string;
  fecha: string;
}

interface RespuestaSalidasPortal {
  periodo: 'HOY' | 'SEMANA' | 'SIN_SALIDAS';
  salidas: SalidaPortalApi[];
}

@Component({
  selector: 'app-portal',
  standalone: true,
  imports: [CommonModule, RouterLink, BuscarViajes],
  templateUrl: './portal.html',
  styleUrl: './portal.css'
})
export class Portal implements OnInit {
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly clienteApi = inject(ClienteApiService);
  private readonly http = inject(HttpClient);
  private readonly cdr = inject(ChangeDetectorRef);

  @ViewChild(BuscarViajes) buscador?: BuscarViajes;

  cargandoDestinos = true;
  cargandoSalidas = false;
  lugares: LugarCliente[] = [];
  salidas: SalidaPortal[] = [];
  avisoSalidas = '';
  periodoMostrado: 'HOY' | 'SEMANA' | 'SIN_SALIDAS' = 'HOY';

  readonly catalogo: Array<Omit<DestinoPortal, 'lugarId'>> = [
    { ciudad: 'Quito', zona: 'SIERRA', descripcion: 'Historia y paisajes andinos', imagen: '/images/portal/quito.jpg' },
    { ciudad: 'Baños', zona: 'AVENTURA', descripcion: 'Cascadas y naturaleza', imagen: '/images/portal/banos.jpg' },
    { ciudad: 'Cuenca', zona: 'PATRIMONIO', descripcion: 'Cultura y arquitectura', imagen: '/images/portal/cuenca.jpg' },
    { ciudad: 'Ambato', zona: 'SIERRA CENTRO', descripcion: 'Ciudad de las flores y frutas', imagen: '/images/portal/ambato.jpg' },
    { ciudad: 'Riobamba', zona: 'CHIMBORAZO', descripcion: 'Puerta de los Andes', imagen: '/images/portal/riobamba.jpg' },
    { ciudad: 'Guayaquil', zona: 'COSTA', descripcion: 'Malecón y vida junto al río', imagen: '/images/portal/guayaquil.jpg' }
  ];

  destinos: DestinoPortal[] = this.catalogo.map(item => ({ ...item, lugarId: null }));

  get cooperativas(): CooperativaPortal[] {
    const unicas = new Map<string, CooperativaPortal>();
    for (const salida of this.salidas) {
      const nombre = (salida.viaje.cooperativa ?? '').trim();
      const clave = this.normalizar(nombre);
      if (clave && !unicas.has(clave)) {
        unicas.set(clave, { nombre, salida });
      }
    }
    return [...unicas.values()].slice(0, 3);
  }

  get ciudadesDisponibles(): string[] {
    const unicas = new Map<string, string>();
    for (const lugar of this.lugares) {
      const nombre = (lugar.canton || lugar.nombre || '').trim();
      const clave = this.normalizar(nombre);
      if (clave && !unicas.has(clave)) {
        unicas.set(clave, nombre);
      }
    }
    return [...unicas.values()].sort((a, b) => a.localeCompare(b, 'es')).slice(0, 18);
  }

  ngOnInit(): void {
    // Roles de gestion siguen en su panel; visitantes y clientes ven el portal.
    if (this.authService.estaAutenticado()) {
      const rol = this.authService.usuarioActual()?.rol;
      if (rol && rol !== 'CLIENTE') {
        void this.router.navigateByUrl(this.authService.obtenerRutaInicio(rol));
        return;
      }
    }

    this.cargandoDestinos = true;
    this.cargandoSalidas = true;

    this.clienteApi.obtenerLugares().subscribe({
      next: lugares => {
        this.lugares = lugares;
        this.destinos = this.catalogo.map(item => ({
          ...item,
          lugarId: this.encontrarLugar(item.ciudad)?.lugarId ?? null
        }));
        this.cargandoDestinos = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.cargandoDestinos = false;
        this.cdr.markForCheck();
      }
    });

    // Un unico GET para todas las cooperativas. Nunca son datos de ejemplo.
    // Si no hay salidas restantes hoy, la API consulta los 7 dias siguientes.
    this.http.get<RespuestaSalidasPortal>(`${API_URL}/portal/salidas`).subscribe({
      next: respuesta => {
        this.periodoMostrado = respuesta.periodo;
        const unicas = new Map<number, SalidaPortal>();
        for (const item of respuesta.salidas ?? []) {
          if (!unicas.has(item.viajeId)) {
            unicas.set(item.viajeId, {
              viaje: item,
              origenId: item.origenLugarId,
              destinoId: item.destinoLugarId,
              origen: item.origen,
              destino: item.destino,
              fecha: item.fecha,
              imagen: this.imagenCiudad(item.destino)
            });
          }
        }
        this.salidas = [...unicas.values()].sort(
          (a, b) => new Date(a.viaje.salidaProgramada).getTime() -
                    new Date(b.viaje.salidaProgramada).getTime()
        );
        this.cargandoSalidas = false;
        this.avisoSalidas = this.salidas.length
          ? ''
          : 'No hay viajes disponibles hoy ni durante los siguientes 7 dias.';
        this.cdr.markForCheck();
      },
      error: () => {
        this.cargandoSalidas = false;
        this.avisoSalidas = 'No se pudieron cargar las salidas. Puedes buscar por origen, destino y fecha.';
        this.cdr.markForCheck();
      }
    });
  }

  elegirDestino(destino: DestinoPortal): void {
    if (destino.lugarId && this.buscador) {
      this.buscador.destinoLugarId = destino.lugarId;
    }
    document.getElementById('buscar')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  consultarSalida(salida: SalidaPortal): void {
    if (this.buscador) {
      this.buscador.origenLugarId = salida.origenId;
      this.buscador.destinoLugarId = salida.destinoId;
      this.buscador.fecha = salida.fecha;
      this.buscador.buscarViajes();
    }
    document.getElementById('buscar')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  ocultarImagen(evento: Event): void {
    const destino = evento.target;
    if (destino instanceof HTMLImageElement) {
      destino.style.display = 'none';
    }
  }

  irAlBuscador(): void {
    document.getElementById('buscar')?.scrollIntoView({ behavior: 'smooth', block: 'start' });
  }

  private encontrarLugar(ciudad: string): LugarCliente | undefined {
    const buscado = this.normalizar(ciudad);
    return this.lugares.find(lugar => this.normalizar(lugar.canton || '') === buscado)
      ?? this.lugares.find(lugar => this.normalizar(lugar.nombre) === buscado)
      ?? this.lugares.find(lugar => this.normalizar(lugar.nombre).startsWith(buscado + ' '));
  }

  private imagenCiudad(ciudad: string): string {
    const clave = this.normalizar(ciudad);
    const lugar = this.catalogo.find(item => this.normalizar(item.ciudad) === clave);
    return lugar?.imagen ?? '/images/portal/chimborazo.jpg';
  }

  private fechaLocal(fecha: Date): string {
    const year = fecha.getFullYear();
    const month = String(fecha.getMonth() + 1).padStart(2, '0');
    const day = String(fecha.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }

  private normalizar(valor: string): string {
    return (valor ?? '').normalize('NFD').replace(/[\u0300-\u036f]/g, '').trim().toLowerCase();
  }
}
