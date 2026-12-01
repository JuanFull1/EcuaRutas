import { Component, OnInit, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';

import { AuthService } from '../services/auth.service';
import { BuscarViajes } from '../cliente/pages/buscar-viajes/buscar-viajes';

@Component({
  selector: 'app-portal',
  standalone: true,
  imports: [RouterLink, BuscarViajes],
  template: `
    <header class="portal-barra">
      <div class="container d-flex align-items-center justify-content-between py-3">
        <span class="fw-bold fs-5">
          <i class="bi bi-bus-front-fill me-2"></i>EcuaRutas
        </span>
        <nav class="d-flex gap-2">
          <a class="btn btn-outline-primary btn-sm" routerLink="/login">Iniciar sesión</a>
          <a class="btn btn-primary btn-sm" routerLink="/registro">Crear cuenta</a>
        </nav>
      </div>
    </header>

    <main class="container py-4">
      <h1 class="h3 fw-bold">Busca tu pasaje</h1>
      <p class="text-secondary">
        Consulta viajes y asientos sin iniciar sesión. Te pediremos ingresar o
        crear una cuenta solo al momento de pagar.
      </p>
      <app-buscar-viajes />
    </main>
  `,
  styles: [`
    .portal-barra {
      background: #ffffff;
      border-bottom: 1px solid #e3e8ef;
    }
  `]
})
export class Portal implements OnInit {

  private readonly authService = inject(AuthService);
  private readonly router = inject(Router);

  ngOnInit(): void {
    // Quien ya tiene sesión no necesita el portal público.
    if (this.authService.estaAutenticado()) {
      const rol = this.authService.usuarioActual()?.rol;
      if (rol) {
        void this.router.navigateByUrl(
          rol === 'CLIENTE'
            ? '/cliente/buscar-viajes'
            : this.authService.obtenerRutaInicio(rol)
        );
      }
    }
  }
}
