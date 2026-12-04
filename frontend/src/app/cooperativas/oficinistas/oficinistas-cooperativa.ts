import { CommonModule } from '@angular/common';
import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpErrorResponse } from '@angular/common/http';
import {
  CrearOficinista,
  DatosOficinista,
  OficinistaCooperativa
} from '../../models/oficinista-cooperativa.model';
import { OficinistasCooperativaService } from '../../services/oficinistas-cooperativa.service';

function formularioVacio(): CrearOficinista {
  return { cedula: '', nombres: '', apellidos: '', correo: '', telefono: null,
           password: '', confirmarPassword: '' };
}

@Component({
  selector: 'app-oficinistas-cooperativa',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './oficinistas-cooperativa.html',
  styleUrl: './oficinistas-cooperativa.css'
})
export class OficinistasCooperativa implements OnInit {
  private readonly servicio = inject(OficinistasCooperativaService);
  private readonly cdr = inject(ChangeDetectorRef);

  oficinistas: OficinistaCooperativa[] = [];
  buscando = '';
  estadoFiltro: 'todos' | 'activos' | 'inactivos' = 'todos';
  cargando = false;
  guardando = false;
  mensaje = '';
  error = '';
  errorFormulario = '';
  mostrarFormulario = false;
  editandoId: number | null = null;
  formulario = formularioVacio();
  mostrarPassword = false;
  usuarioPassword: OficinistaCooperativa | null = null;
  nuevaPassword = '';
  confirmarPassword = '';

  ngOnInit(): void { this.cargar(); }

  cargar(): void {
    this.cargando = true;
    this.error = '';
    const estado = this.estadoFiltro === 'todos' ? null : this.estadoFiltro === 'activos';
    this.servicio.listar(this.buscando, estado).subscribe({
      next: datos => {
        this.oficinistas = datos;
        this.cargando = false;
        this.cdr.markForCheck();
      },
      error: err => {
        this.error = this.errorDe(err);
        this.cargando = false;
        this.cdr.markForCheck();
      }
    });
  }

  limpiar(): void {
    this.buscando = '';
    this.estadoFiltro = 'todos';
    this.cargar();
  }

  get activos(): number { return this.oficinistas.filter(u => u.activo).length; }
  get inactivos(): number { return this.oficinistas.filter(u => !u.activo).length; }

  abrirCrear(): void {
    this.editandoId = null;
    this.formulario = formularioVacio();
    this.errorFormulario = '';
    this.mostrarFormulario = true;
  }

  abrirEditar(u: OficinistaCooperativa): void {
    this.editandoId = u.id;
    this.formulario = {
      cedula: u.cedula ?? '', nombres: u.nombres, apellidos: u.apellidos,
      correo: u.correo, telefono: u.telefono, password: '', confirmarPassword: ''
    };
    this.errorFormulario = '';
    this.mostrarFormulario = true;
  }

  cerrarFormulario(): void { if (!this.guardando) this.mostrarFormulario = false; }

  guardar(): void {
    if (this.guardando) return;
    const f = this.formulario;
    const datos: DatosOficinista = {
      cedula: f.cedula.trim(), nombres: f.nombres.trim(), apellidos: f.apellidos.trim(),
      correo: f.correo.trim(), telefono: f.telefono?.trim() || null
    };
    if (!/^\d{10}$/.test(datos.cedula)) {
      this.errorFormulario = 'La cédula debe tener exactamente 10 dígitos.';
      return;
    }
    if (!datos.nombres || !datos.apellidos || !datos.correo) {
      this.errorFormulario = 'Completa los campos obligatorios.';
      return;
    }
    if (this.editandoId === null && f.password !== f.confirmarPassword) {
      this.errorFormulario = 'Las contraseñas no coinciden.';
      return;
    }
    this.errorFormulario = '';
    this.guardando = true;
    const peticion = this.editandoId === null
      ? this.servicio.crear({ ...datos, password: f.password, confirmarPassword: f.confirmarPassword })
      : this.servicio.actualizar(this.editandoId, datos);
    peticion.subscribe({
      next: () => {
        this.guardando = false;
        this.mostrarFormulario = false;
        this.mensaje = this.editandoId === null ? 'Oficinista registrado correctamente.' : 'Datos actualizados.';
        this.cargar();
        this.cdr.markForCheck();
      },
      error: err => {
        this.guardando = false;
        this.errorFormulario = this.errorDe(err);
        this.cdr.markForCheck();
      }
    });
  }

  cambiarEstado(u: OficinistaCooperativa): void {
    const accion = u.activo ? 'desactivar' : 'activar';
    if (!window.confirm(`¿Deseas ${accion} a ${u.nombres} ${u.apellidos}?`)) return;
    this.guardando = true;
    this.error = '';
    this.servicio.cambiarEstado(u.id, !u.activo).subscribe({
      next: () => {
        this.guardando = false;
        this.mensaje = `Oficinista ${u.activo ? 'desactivado' : 'activado'} correctamente.`;
        this.cargar();
        this.cdr.markForCheck();
      },
      error: err => {
        this.guardando = false;
        this.error = this.errorDe(err);
        this.cdr.markForCheck();
      }
    });
  }

  abrirPassword(u: OficinistaCooperativa): void {
    this.usuarioPassword = u;
    this.nuevaPassword = '';
    this.confirmarPassword = '';
    this.errorFormulario = '';
  }

  cerrarPassword(): void { if (!this.guardando) this.usuarioPassword = null; }

  guardarPassword(): void {
    if (!this.usuarioPassword || this.guardando) return;
    if (this.nuevaPassword !== this.confirmarPassword) {
      this.errorFormulario = 'Las contraseñas no coinciden.';
      return;
    }
    this.guardando = true;
    this.errorFormulario = '';
    this.servicio.cambiarPassword(this.usuarioPassword.id, this.nuevaPassword, this.confirmarPassword)
      .subscribe({
        next: () => {
          this.guardando = false;
          this.usuarioPassword = null;
          this.nuevaPassword = '';
          this.confirmarPassword = '';
          this.mensaje = 'Contraseña restablecida correctamente.';
          this.cdr.markForCheck();
        },
        error: err => {
          this.guardando = false;
          this.errorFormulario = this.errorDe(err);
          this.cdr.markForCheck();
        }
      });
  }

  private errorDe(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      const body = error.error as { mensaje?: string; message?: string; errors?: Record<string, string[]> } | null;
      if (body?.mensaje || body?.message) return body.mensaje || body.message || 'Error.';
      if (body?.errors) {
        const detalles = Object.values(body.errors).flat();
        if (detalles.length) return detalles.join(' ');
      }
      if (error.status === 0) return 'No se pudo conectar con el servidor.';
      if (error.status === 403) return 'No tienes autorización para administrar estos oficinistas.';
      if (error.status === 404) return 'Oficinista no encontrado.';
    }
    return 'No se pudo completar la operación.';
  }
}
