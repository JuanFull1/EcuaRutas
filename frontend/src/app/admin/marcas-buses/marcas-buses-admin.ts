import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, OnInit, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { MarcaBus, MarcasBusesService, TipoMarcaBus } from '../../services/marcas-buses.service';

@Component({
  selector: 'app-marcas-buses-admin',
  standalone: true,
  imports: [ReactiveFormsModule, RouterLink],
  templateUrl: './marcas-buses-admin.html',
  styleUrls: ['./marcas-buses-admin.css']
})
export class MarcasBusesAdmin implements OnInit {
  private readonly fb = inject(FormBuilder);
  private readonly servicio = inject(MarcasBusesService);

  readonly marcas = signal<MarcaBus[]>([]);
  readonly cargando = signal(false);
  readonly guardando = signal(false);
  readonly error = signal<string | null>(null);
  readonly aviso = signal<string | null>(null);
  readonly editandoId = signal<number | null>(null);
  readonly form = this.fb.nonNullable.group({
    tipo: ['CHASIS' as TipoMarcaBus, [Validators.required]],
    nombre: ['', [Validators.required, Validators.minLength(2), Validators.maxLength(100)]]
  });

  ngOnInit(): void { this.cargar(); }

  cargar(): void {
    this.cargando.set(true);
    this.error.set(null);
    this.servicio.listar(undefined, true).subscribe({
      next: marcas => { this.marcas.set(marcas); this.cargando.set(false); },
      error: e => { this.error.set(this.mensaje(e)); this.cargando.set(false); }
    });
  }

  guardar(): void {
    if (this.form.invalid || this.guardando()) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    const nombre = v.nombre.trim();
    if (nombre.length < 2) { this.error.set('Ingrese un nombre valido.'); return; }
    this.guardando.set(true);
    this.error.set(null);
    this.aviso.set(null);
    const id = this.editandoId();
    const peticion = id == null
      ? this.servicio.crear({ tipo: v.tipo, nombre, activo: true })
      : this.servicio.actualizar(id, { tipo: v.tipo, nombre, activo: true });
    peticion.subscribe({
      next: () => {
        this.guardando.set(false);
        this.aviso.set(id == null ? 'Marca registrada.' : 'Marca actualizada.');
        this.cancelar(); this.cargar();
      },
      error: e => { this.guardando.set(false); this.error.set(this.mensaje(e)); }
    });
  }

  editar(m: MarcaBus): void {
    this.editandoId.set(m.id);
    this.form.setValue({ tipo: m.tipo, nombre: m.nombre });
    this.error.set(null);
    this.aviso.set(null);
  }

  cancelar(): void {
    this.editandoId.set(null);
    this.form.setValue({ tipo: 'CHASIS', nombre: '' });
    this.form.markAsPristine();
  }

  cambiarEstado(m: MarcaBus): void {
    this.error.set(null);
    // Ambos servicios devuelven tipos distintos (void y MarcaBus).
    // Unificar el observable evita el TS2349 de suscripcion sobre una union.
    const peticion: Observable<unknown> = m.activo
      ? this.servicio.desactivar(m.id)
      : this.servicio.actualizar(m.id, { tipo: m.tipo, nombre: m.nombre, activo: true });
    this.guardando.set(true);
    peticion.subscribe({
      next: () => { this.guardando.set(false); this.cargar(); },
      error: (e: HttpErrorResponse) => { this.guardando.set(false); this.error.set(this.mensaje(e)); }
    });
  }

  private mensaje(e: HttpErrorResponse): string {
    if (typeof e.error?.mensaje === 'string') return e.error.mensaje;
    if (e.status === 403) return 'No tiene permisos de superadministrador.';
    if (e.status === 409) return 'Ya existe una marca con ese nombre o esta en uso.';
    return 'No se pudieron gestionar las marcas. Compruebe la conexion y la migracion SQL.';
  }
}
