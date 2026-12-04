import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { toSignal, takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { catchError, map, of, switchMap } from 'rxjs';

import { ActualizarBusRequest, CrearBusRequest, EstadoBus } from '../../models/bus.model';
import { GrupoBus } from '../../models/grupo-bus.model';
import { PlantillaBus } from '../../models/plantilla-bus.model';
import { AuthService } from '../../services/auth.service';
import { BusService } from '../../services/bus.service';
import { GrupoBusService } from '../../services/grupo-bus.service';
import { MarcasBusesService, MarcaBus } from '../../services/marcas-buses.service';
import { PlantillaService } from '../../services/plantilla.service';

@Component({
  selector: 'app-bus-formulario',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './bus-formulario.html',
  styleUrls: ['../../shared/formulario/formulario.css', './bus-formulario.css']
})
export class BusFormulario implements OnInit, OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);
  private readonly authService = inject(AuthService);
  private readonly busService = inject(BusService);
  private readonly grupoBusService = inject(GrupoBusService);
  private readonly plantillaService = inject(PlantillaService);
  private readonly marcasService = inject(MarcasBusesService);

  readonly grupos = signal<GrupoBus[]>([]);
  readonly plantillas = signal<PlantillaBus[]>([]);
  readonly marcasChasis = signal<MarcaBus[]>([]);
  readonly marcasCarroceria = signal<MarcaBus[]>([]);
  readonly errorGrupos = signal<string | null>(null);
  readonly errorPlantillas = signal<string | null>(null);
  readonly errorMarcas = signal<string | null>(null);
  readonly errorFoto = signal<string | null>(null);
  readonly plantillaActual = signal<number | null>(null);
  readonly capacidadPlantilla = signal<number | null>(null);
  readonly guardando = signal(false);
  readonly errorGuardar = signal<string | null>(null);
  readonly busId = signal<number | null>(null);
  readonly esEdicion = computed(() => this.busId() !== null);
  readonly cargandoBus = signal(false);
  readonly errorCargar = signal<string | null>(null);
  readonly fotoAnterior = signal<string | null>(null);
  readonly fotoLocal = signal<string | null>(null);
  private archivoFoto: File | null = null;

  readonly form = this.fb.group({
    numeroInterno: ['', [Validators.required, Validators.maxLength(30)]],
    placa: ['', [Validators.required, Validators.maxLength(20)]],
    grupoBusId: [null as number | null],
    plantillaId: [null as number | null, [Validators.required]],
    marcaChasis: ['', [Validators.maxLength(100)]],
    marcaCarroceria: ['', [Validators.maxLength(100)]],
    modelo: ['', [Validators.maxLength(100)]],
    anio: [null as number | null, [Validators.min(1900), Validators.max(2100)]],
    estado: ['ACTIVO' as EstadoBus]
  });

  readonly placaVista = toSignal(this.form.controls.placa.valueChanges, { initialValue: '' });
  private readonly idPlantilla = toSignal(this.form.controls.plantillaId.valueChanges, { initialValue: null });
  private readonly chasis = toSignal(this.form.controls.marcaChasis.valueChanges, { initialValue: '' });
  private readonly carroceria = toSignal(this.form.controls.marcaCarroceria.valueChanges, { initialValue: '' });
  readonly plantillaElegida = computed(() => this.plantillas().find(p => p.id === this.idPlantilla()) ?? null);
  readonly chasisHistorico = computed(() => {
    const valor = this.chasis()?.trim();
    return valor && !this.marcasChasis().some(m => m.nombre === valor) ? valor : null;
  });
  readonly carroceriaHistorica = computed(() => {
    const valor = this.carroceria()?.trim();
    return valor && !this.marcasCarroceria().some(m => m.nombre === valor) ? valor : null;
  });
  readonly fotoVista = computed(() => this.fotoLocal() || this.busService.resolverFoto(this.fotoAnterior()));

  ngOnInit(): void {
    this.cargarGrupos();
    this.cargarPlantillas();
    this.cargarMarcas();
    this.form.controls.plantillaId.valueChanges.pipe(
      switchMap(id => id == null ? of(null) : this.plantillaService.obtenerDisposicion(id).pipe(
        map(asientos => asientos.filter(a => a.activo).length),
        catchError(() => {
          this.errorPlantillas.set('No se pudo consultar la capacidad de la plantilla.');
          return of(null);
        })
      )),
      takeUntilDestroyed(this.destroyRef)
    ).subscribe(cantidad => this.capacidadPlantilla.set(cantidad));
    this.cargarBusSiEdita();
  }

  ngOnDestroy(): void { this.limpiarVistaTemporal(); }

  invalido(campo: string): boolean {
    const control = this.form.get(campo);
    return !!control && control.invalid && (control.dirty || control.touched);
  }

  seleccionarFoto(evento: Event): void {
    const entrada = evento.target as HTMLInputElement;
    const archivo = entrada.files?.[0] ?? null;
    this.errorFoto.set(null);
    if (!archivo) return;
    if (!['image/jpeg', 'image/png', 'image/webp'].includes(archivo.type) || archivo.size < 1 || archivo.size > 5 * 1024 * 1024) {
      this.errorFoto.set('Seleccione JPG, PNG o WebP de hasta 5 MB.');
      entrada.value = '';
      return;
    }
    this.limpiarVistaTemporal();
    this.archivoFoto = archivo;
    this.fotoLocal.set(URL.createObjectURL(archivo));
  }

  private limpiarVistaTemporal(): void {
    const anterior = this.fotoLocal();
    if (anterior) URL.revokeObjectURL(anterior);
    this.fotoLocal.set(null);
  }

  guardar(): void {
    if (this.form.invalid) { this.form.markAllAsTouched(); return; }
    const cooperativaId = this.authService.usuarioActual()?.cooperativaId;
    if (cooperativaId == null) {
      this.errorGuardar.set('Tu usuario no está asociado a una cooperativa.');
      return;
    }
    const plantillaId = this.form.controls.plantillaId.value;
    const plantilla = this.plantillaElegida();
    const capacidad = this.capacidadPlantilla();
    if (!plantillaId || !plantilla || !capacidad || capacidad < 1) {
      this.errorGuardar.set('Seleccione una plantilla activa con asientos definidos.');
      return;
    }
    const v = this.form.getRawValue();
    const request: CrearBusRequest = {
      cooperativaId,
      grupoBusId: v.grupoBusId,
      plantillaId,
      numeroInterno: (v.numeroInterno ?? '').trim(),
      placa: (v.placa ?? '').trim(),
      marcaChasis: this.texto(v.marcaChasis),
      marcaCarroceria: this.texto(v.marcaCarroceria),
      modelo: this.texto(v.modelo),
      anio: v.anio ?? undefined,
      pisos: plantilla.pisos,
      capacidad,
      tieneBanio: plantilla.tieneBanio
    };

    this.errorGuardar.set(null);
    this.guardando.set(true);
    const idOriginal = this.busId();
    let busGuardado = false;
    const peticion$ = idOriginal === null
      ? this.busService.crear(request)
      : this.busService.actualizar(idOriginal, this.aActualizar(request, v.estado ?? 'ACTIVO'));

    peticion$.pipe(
      switchMap(bus => {
        busGuardado = true;
        this.busId.set(bus.id);
        // El backend crea un bus nuevo con su plantilla y asientos en una operacion.
        const asignacion$ = idOriginal !== null && plantillaId !== this.plantillaActual()
          ? this.plantillaService.asignarABus(bus.id, plantillaId)
          : of(void 0);
        return asignacion$.pipe(map(() => bus));
      }),
      switchMap(bus => this.archivoFoto
        ? this.busService.subirFoto(bus.id, this.archivoFoto).pipe(map(() => bus))
        : of(bus))
    ).subscribe({
      next: () => {
        this.guardando.set(false);
        this.archivoFoto = null;
        this.limpiarVistaTemporal();
        this.router.navigate(['/cooperativas/buses']);
      },
      error: (e: HttpErrorResponse) => {
        this.guardando.set(false);
        this.errorGuardar.set(busGuardado
          ? 'El bus se guardó, pero no se completó la plantilla o la fotografía. ' + this.mensajeError(e)
          : this.mensajeError(e));
        setTimeout(() => document.getElementById('error-guardar-bus')
          ?.scrollIntoView({ behavior: 'smooth', block: 'center' }), 0);
      }
    });
  }

  private aActualizar(request: CrearBusRequest, estado: EstadoBus): ActualizarBusRequest {
    const { cooperativaId, ...resto } = request;
    return { ...resto, estado };
  }

  private texto(valor: string | null | undefined): string | undefined {
    const limpio = valor?.trim();
    return limpio ? limpio : undefined;
  }

  private mensajeError(e: HttpErrorResponse): string {
    if (typeof e.error?.mensaje === 'string') return e.error.mensaje;
    switch (e.status) {
      case 0: return 'No se pudo conectar con el servidor.';
      case 400: return 'Revise la información o el archivo de fotografía.';
      case 403: return 'No puede modificar un bus de otra cooperativa.';
      case 404: return 'El bus, grupo o plantilla ya no existe.';
      case 409: return 'Hay un conflicto con la marca, placa, plantilla o boletos vendidos.';
      default: return 'No se pudo guardar el bus.';
    }
  }

  private cargarBusSiEdita(): void {
    const id = Number(this.route.snapshot.paramMap.get('id'));
    if (!id) return;
    this.busId.set(id);
    this.cargandoBus.set(true);
    this.busService.obtener(id).subscribe({
      next: bus => {
        this.form.patchValue({
          numeroInterno: bus.numeroInterno,
          placa: bus.placa,
          grupoBusId: bus.grupoBusId,
          plantillaId: bus.plantillaId,
          marcaChasis: bus.marcaChasis ?? '',
          marcaCarroceria: bus.marcaCarroceria ?? '',
          modelo: bus.modelo ?? '',
          anio: bus.anio,
          estado: bus.estado
        });
        this.plantillaActual.set(bus.plantillaId);
        this.fotoAnterior.set(bus.fotoUrl);
        this.cargandoBus.set(false);
      },
      error: (e: HttpErrorResponse) => {
        this.cargandoBus.set(false);
        this.errorCargar.set(e.status === 404 ? 'El bus no existe.' :
          e.status === 403 ? 'No puede editar un bus de otra cooperativa.' : 'No se pudo cargar el bus.');
      }
    });
  }

  private cargarPlantillas(): void {
    const cooperativaId = this.authService.usuarioActual()?.cooperativaId;
    if (cooperativaId == null) return;
    this.plantillaService.listar(cooperativaId).subscribe({
      next: plantillas => this.plantillas.set(plantillas.filter(p => p.activa)),
      error: () => this.errorPlantillas.set('No se pudieron cargar las plantillas.')
    });
  }

  private cargarGrupos(): void {
    const cooperativaId = this.authService.usuarioActual()?.cooperativaId;
    if (cooperativaId == null) {
      this.errorGrupos.set('Su usuario no está asociado a una cooperativa.');
      return;
    }
    this.grupoBusService.listar(cooperativaId).subscribe({
      next: grupos => this.grupos.set(grupos.filter(g => g.activo)),
      error: () => this.errorGrupos.set('No se pudieron cargar los grupos de buses.')
    });
  }

  private cargarMarcas(): void {
    this.marcasService.listar('CHASIS').subscribe({
      next: marcas => this.marcasChasis.set(marcas),
      error: () => this.errorMarcas.set('No se pudo cargar el catálogo de marcas. Ejecute la migración SQL.')
    });
    this.marcasService.listar('CARROCERIA').subscribe({
      next: marcas => this.marcasCarroceria.set(marcas),
      error: () => this.errorMarcas.set('No se pudo cargar el catálogo de marcas. Ejecute la migración SQL.')
    });
  }
}
