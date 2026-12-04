import { computed, inject, Injectable, signal } from '@angular/core';
import { Cooperativa } from '../models/cooperativa.model';
import { MarcaCooperativa } from '../models/marca-cooperativa.model';
import { CooperativasService } from './cooperativas.service';
import { acentoLegible, colorCooperativa, textoLegible } from './colores-cooperativa';

@Injectable({ providedIn: 'root' })
export class MarcaCooperativaService {
  private readonly api = inject(CooperativasService);
  private idActual: number | null = null;
  private readonly datos = signal<Cooperativa | MarcaCooperativa | null>(null);

  readonly nombre = computed(() => this.datos()?.nombre?.trim() || 'EcuaRutas');
  readonly logoUrl = computed(() => this.api.resolverLogoUrl(this.datos()?.logoUrl));
  readonly colorPrimario = computed(() => colorCooperativa(this.datos()?.colorPrimario, '#152F4D'));
  readonly colorSecundario = computed(() => colorCooperativa(this.datos()?.colorSecundario, '#1769AA'));
  readonly textoPrimario = computed(() => textoLegible(this.colorPrimario()));
  readonly textoSecundario = computed(() => textoLegible(this.colorSecundario()));
  readonly textoAcento = computed(() => acentoLegible(this.colorPrimario()));

  activar(cooperativaId: number | null | undefined): void {
    const id = cooperativaId ?? null;
    if (id === this.idActual) return;

    this.idActual = id;
    this.datos.set(null);
    if (id === null) return;

    this.api.obtenerMiMarca().subscribe({
      next: cooperativa => {
        if (this.idActual === id && cooperativa.id === id) {
          this.datos.set(cooperativa);
        }
      },
      error: () => {
        if (this.idActual === id) this.datos.set(null);
      }
    });
  }

  actualizar(cooperativa: Cooperativa): void {
    if (this.idActual === cooperativa.id) {
      this.datos.set(cooperativa);
    }
  }
}