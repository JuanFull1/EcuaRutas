import { CommonModule } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectorRef, Component, inject } from '@angular/core';
import {
  AbstractControl,
  FormBuilder,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

import { AuthService } from '../../services/auth.service';
import { cedulaEcuadorValidador, contrasenaSeguraValidador, telefonoValidador } from '../../shared/validaciones/validaciones-ecuarutas';

function passwordsIguales(grupo: AbstractControl): ValidationErrors | null {
  const password = grupo.get('password')?.value;
  const confirmar = grupo.get('confirmar')?.value;
  return password === confirmar ? null : { noCoinciden: true };
}

@Component({
  selector: 'app-registro',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, RouterLink],
  templateUrl: './registro.html',
  styleUrl: './registro.css'
})
export class Registro {

  private readonly fb = inject(FormBuilder);
  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly cdr = inject(ChangeDetectorRef);

  error = '';
  cargando = false;

  readonly formulario = this.fb.nonNullable.group(
    {
      cedula: ['', [Validators.required, cedulaEcuadorValidador]],
      nombres: ['', [Validators.required, Validators.maxLength(100)]],
      apellidos: ['', [Validators.required, Validators.maxLength(100)]],
      correo: ['', [Validators.required, Validators.email]],
      telefono: ['', [telefonoValidador]],
      password: [
        '',
        [
          Validators.required,
          Validators.minLength(8),
          contrasenaSeguraValidador
        ]
      ],
      confirmar: ['', Validators.required]
    },
    { validators: passwordsIguales }
  );

  get returnUrl(): string | null {
    const url = this.route.snapshot.queryParamMap.get('returnUrl');
    return url && url.startsWith('/') && !url.startsWith('//') ? url : null;
  }

  registrar(): void {

    this.error = '';

    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    if (this.cargando) {
      return;
    }

    this.cargando = true;

    const datos = this.formulario.getRawValue();

    this.authService
      .registrarCliente({
        cedula: datos.cedula.trim(),
        nombres: datos.nombres.trim(),
        apellidos: datos.apellidos.trim(),
        correo: datos.correo.trim(),
        telefono: datos.telefono.trim() || null,
        password: datos.password
      })
      .subscribe({
        next: () => {
          // Cuenta creada: entra directo para continuar la compra.
          this.authService
            .login(datos.correo.trim(), datos.password)
            .subscribe({
              next: respuesta => {
                this.cargando = false;
                const destino =
                  this.returnUrl ??
                  this.authService.obtenerRutaInicio(respuesta.usuario.rol);
                void this.router.navigateByUrl(destino);
              },
              error: () => {
                this.cargando = false;
                this.cdr.markForCheck();
                void this.router.navigate(['/login']);
              }
            });
        },

        error: (error: HttpErrorResponse) => {
          this.cargando = false;

          if (error.status === 429) {
            this.error = 'Demasiados intentos. Espera unos minutos e inténtalo de nuevo.';
          } else if (error.status === 0) {
            this.error = 'No se pudo conectar con el servidor.';
          } else {
            this.error =
              error.error?.message ??
              Object.values((error.error?.errors ?? {}) as Record<string, string[]>)[0]?.[0] ??
              'No se pudo crear la cuenta. Revisa los datos e inténtalo de nuevo.';
          }

          // Sin zone.js la vista no se actualiza sola tras una respuesta HTTP.
          this.cdr.markForCheck();
        }
      });
  }
}
