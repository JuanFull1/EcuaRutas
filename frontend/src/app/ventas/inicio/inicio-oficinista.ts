import { CommonModule } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { AuthService } from '../../services/auth.service';
import { MarcaCooperativaService } from '../../services/marca-cooperativa.service';

@Component({
  selector: 'app-inicio-oficinista',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './inicio-oficinista.html',
  styleUrl: './inicio-oficinista.css'
})
export class InicioOficinista {
  private readonly auth = inject(AuthService);
  readonly usuario = this.auth.usuarioActual;
  readonly marca = inject(MarcaCooperativaService);
  readonly logoFallido = signal(false);
}