import { DatePipe, DecimalPipe } from '@angular/common';
import { Component, OnInit, computed, inject, output, signal } from '@angular/core';
import { CooperativasService } from '../../services/cooperativas.service';
import { FrecuenciaDestacada, PublicidadService } from '../../services/publicidad.service';
import { BusIlustrado, EscenaPaisaje } from './ilustraciones';

const COLORES_BUS = ['#d62839', '#1b998b', '#1f5fbf', '#e08a00', '#6a4c93'];
const ESCENAS = ['volcan', 'iglesia', 'cascada', 'costa'] as const;

function indice(texto: string, modulo: number): number {
  let h = 0;
  for (const c of texto) {
    h = (h * 31 + c.charCodeAt(0)) >>> 0;
  }
  return h % modulo;
}

// "Quito (prueba)" -> "quito"; "Baños" -> "banos"
function nombreArchivo(nombre: string): string {
  return nombre
    .replace(/\(.*?\)/g, '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toLowerCase()
    .trim()
    .replace(/[^a-z0-9]+/g, '-')
    .replace(/^-+|-+$/g, '');
}

@Component({
  selector: 'app-rutas-destacadas',
  standalone: true,
  imports: [DatePipe, DecimalPipe, EscenaPaisaje, BusIlustrado],
  template: `
    @if (destacadas().length > 0) {
      <div class="zona">

        <section aria-labelledby="titulo-coops">
          <h2 id="titulo-coops" class="zona-titulo">
            <span class="zona-icono"><i class="bi bi-bus-front" aria-hidden="true"></i></span>
            Cooperativas destacadas
            <span class="zona-etiqueta">Publicidad</span>
          </h2>

          <div class="coops">
            @for (c of cooperativas(); track c.cooperativa) {
              <article class="coop">
                <div class="coop-foto">
                  @if (logo(c); as url) {
                    <img class="coop-fondo" [src]="url" alt="" aria-hidden="true">
                    <img
                      class="coop-img"
                      [class.coop-img-ancha]="esAncha(c.cooperativa)"
                      [src]="url"
                      [alt]="'Imagen de ' + c.cooperativa"
                      (load)="medirImagen(c.cooperativa, $event)"
                      (error)="logoFallido(c.cooperativa)"
                    >
                  } @else {
                    <svg app-bus class="coop-bus" [color]="color(c.cooperativa)"></svg>
                  }
                </div>
                <div class="coop-cuerpo">
                  <h3 class="coop-nombre">{{ c.cooperativa }}</h3>
                  <p class="coop-ruta">
                    <i class="bi bi-geo-alt" aria-hidden="true"></i>
                    {{ c.origenNombre }} → {{ c.destinoNombre }}
                  </p>
                </div>
                <button type="button" class="coop-boton" (click)="elegir.emit(c)">
                  Ver horarios
                </button>
              </article>
            }
          </div>
        </section>

        <section aria-labelledby="titulo-rutas">
          <h2 id="titulo-rutas" class="zona-titulo">
            <span class="zona-icono"><i class="bi bi-megaphone" aria-hidden="true"></i></span>
            Rutas destacadas
            <span class="zona-etiqueta">Publicidad</span>
          </h2>

          <div class="rutas">
            @for (d of destacadas(); track d.frecuenciaId) {
              <button
                type="button"
                class="ruta"
                (click)="elegir.emit(d)"
                [attr.aria-label]="'Ver asientos de ' + d.origenNombre + ' a ' + d.destinoNombre + ', ' + d.cooperativa"
              >
                @if (fotoDestino(d); as foto) {
                  <img
                    class="ruta-foto"
                    [src]="foto"
                    alt=""
                    (error)="fotoFallida(d.destinoNombre)"
                  >
                } @else {
                  <svg app-escena class="ruta-foto" [tipo]="escena(d)"></svg>
                }
                <span class="ruta-datos">
                  <span class="ruta-nombre">{{ d.origenNombre }} → {{ d.destinoNombre }}</span>
                  <span class="ruta-coop">{{ d.cooperativa }}</span>
                  <span class="ruta-salida">
                    <i class="bi bi-calendar3" aria-hidden="true"></i>
                    Sale {{ d.proximaSalida | date: 'd MMM, HH:mm' }}
                  </span>
                </span>
                <span class="ruta-precio">
                  <span class="ruta-desde">Desde</span>
                  <span class="ruta-valor">
                    &#36;{{ d.precioDesde | number: '1.2-2' }}
                  </span>
                </span>
              </button>
            }
          </div>
        </section>

      </div>
    }
  `,
  styles: [`
    :host { display: block; }

    .zona {
      --tinta: #0b2545;
      --suave: #51627a;
      --mar: #13548a;
      --sol: #ffc93c;
      display: grid;
      gap: 1.75rem;
      margin-bottom: 1.5rem;
      color: var(--tinta);
    }

    .zona-titulo {
      display: flex;
      flex-wrap: wrap;
      align-items: center;
      gap: 0.6rem;
      margin: 0 0 0.85rem;
      font-size: 1.25rem;
      font-weight: 800;
      letter-spacing: -0.01em;
    }

    .zona-icono {
      display: inline-flex;
      align-items: center;
      justify-content: center;
      width: 2.1rem;
      height: 2.1rem;
      border-radius: 0.6rem;
      background: #e3eefb;
      color: var(--mar);
      font-size: 1.1rem;
    }

    .zona-etiqueta {
      padding: 0.15rem 0.6rem;
      border-radius: 999px;
      background: var(--sol);
      font-size: 0.75rem;
      font-weight: 700;
    }

    /* Cooperativas */
    .coops {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(15rem, 1fr));
      gap: 1rem;
    }

    .coop {
      display: flex;
      flex-direction: column;
      overflow: hidden;
      border: 1px solid #dbe5f1;
      border-radius: 0.9rem;
      background: #fff;
    }

    .coop-foto {
      position: relative;
      display: flex;
      align-items: flex-end;
      justify-content: center;
      overflow: hidden;
      height: 9rem;
      padding: 0.75rem 1rem 0.5rem;
      background: linear-gradient(#bfe0f5, #eaf5fb 62%, #7e8a96 62%, #5b6671);
    }

    .coop-bus { width: 78%; max-height: 100%; }

    /* Imagen subida por la cooperativa: copia desenfocada de fondo + imagen nítida encima. */
    .coop-fondo {
      position: absolute;
      inset: -12%;
      width: 124%;
      height: 124%;
      object-fit: cover;
      filter: blur(16px) saturate(1.15);
      opacity: 0.85;
    }

    .coop-img {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      padding: 0.6rem;
      object-fit: contain;
    }

    .coop-img-ancha {
      padding: 0;
      object-fit: cover;
    }

    .coop-cuerpo { padding: 0.8rem 1rem 0.4rem; }

    .coop-nombre {
      margin: 0 0 0.25rem;
      font-size: 1.05rem;
      font-weight: 800;
    }

    .coop-ruta {
      margin: 0;
      color: var(--suave);
      font-size: 0.9rem;
    }

    .coop-boton {
      margin: 0.5rem 1rem 1rem;
      align-self: flex-end;
      padding: 0.4rem 0.9rem;
      border: 1.5px solid var(--mar);
      border-radius: 0.5rem;
      background: #fff;
      color: var(--mar);
      font-size: 0.85rem;
      font-weight: 700;
      cursor: pointer;
      transition: background 0.15s ease, color 0.15s ease;
    }

    .coop-boton:hover { background: var(--mar); color: #fff; }

    /* Rutas */
    .rutas {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(20rem, 1fr));
      gap: 1rem;
    }

    .ruta {
      display: flex;
      align-items: center;
      gap: 1rem;
      width: 100%;
      padding: 0.6rem 0.9rem 0.6rem 0.6rem;
      border: 1px solid #dbe5f1;
      border-radius: 0.9rem;
      background: #fff;
      color: inherit;
      text-align: left;
      cursor: pointer;
      transition: transform 0.15s ease, box-shadow 0.15s ease;
    }

    .ruta:hover {
      transform: translateY(-2px);
      box-shadow: 0 8px 20px rgba(11, 37, 69, 0.14);
    }

    .ruta-foto {
      flex: 0 0 7rem;
      width: 7rem;
      height: 5.2rem;
      border-radius: 0.6rem;
      object-fit: cover;
    }

    .ruta-datos {
      display: flex;
      flex: 1 1 auto;
      flex-direction: column;
      gap: 0.15rem;
      min-width: 0;
    }

    .ruta-nombre {
      font-size: 1.05rem;
      font-weight: 800;
      overflow-wrap: anywhere;
    }

    .ruta-coop,
    .ruta-salida {
      color: var(--suave);
      font-size: 0.85rem;
    }

    .ruta-precio {
      display: flex;
      flex: 0 0 auto;
      flex-direction: column;
      align-items: center;
      padding: 0.5rem 0.85rem;
      border-radius: 0.7rem;
      background: #e3eefb;
      color: var(--mar);
    }

    .ruta-desde { font-size: 0.75rem; }

    .ruta-valor {
      font-size: 1.3rem;
      font-weight: 800;
      line-height: 1.1;
      font-variant-numeric: tabular-nums;
    }

    .ruta:focus-visible,
    .coop-boton:focus-visible {
      outline: 3px solid var(--sol);
      outline-offset: 2px;
    }

    @media (max-width: 576px) {
      .rutas { grid-template-columns: 1fr; }
      .ruta { flex-wrap: wrap; }
      .ruta-foto { flex-basis: 100%; width: 100%; height: 6rem; }
    }

    @media (prefers-reduced-motion: reduce) {
      .ruta,
      .coop-boton { transition: none; }
      .ruta:hover { transform: none; }
    }
  `]
})
export class RutasDestacadas implements OnInit {

  private readonly publicidad = inject(PublicidadService);
  private readonly cooperativasApi = inject(CooperativasService);

  readonly destacadas = signal<FrecuenciaDestacada[]>([]);
  private readonly logosFallidos = signal<ReadonlySet<string>>(new Set());

  readonly elegir = output<FrecuenciaDestacada>();

  // Una tarjeta por cooperativa (con su primera frecuencia destacada).
  readonly cooperativas = computed(() => {
    const vistas = new Map<string, FrecuenciaDestacada>();
    for (const d of this.destacadas()) {
      if (!vistas.has(d.cooperativa)) {
        vistas.set(d.cooperativa, d);
      }
    }
    return [...vistas.values()].slice(0, 3);
  });

  color(cooperativa: string): string {
    return COLORES_BUS[indice(cooperativa, COLORES_BUS.length)];
  }

  escena(d: FrecuenciaDestacada) {
    return ESCENAS[indice(d.destinoNombre, ESCENAS.length)];
  }

  // Foto real del destino: public/images/destinos/<ciudad>.jpg (si no existe, se usa el dibujo).
  private readonly fotosFallidas = signal<ReadonlySet<string>>(new Set());

  fotoDestino(d: FrecuenciaDestacada): string {
    const clave = nombreArchivo(d.destinoNombre);
    if (!clave || this.fotosFallidas().has(d.destinoNombre)) {
      return '';
    }
    return `/images/destinos/${clave}.jpg`;
  }

  fotoFallida(destino: string): void {
    this.fotosFallidas.update(f => new Set(f).add(destino));
  }

  // Logo de la cooperativa; vacío si no tiene o si la imagen no carga.
  logo(d: FrecuenciaDestacada): string {
    if (this.logosFallidos().has(d.cooperativa)) {
      return '';
    }
    return this.cooperativasApi.resolverLogoUrl(d.logoUrl);
  }

  // Las fotos anchas (bus, fachada) se muestran a todo el ancho; los logos, completos.
  private readonly fotosAnchas = signal<ReadonlySet<string>>(new Set());

  esAncha(cooperativa: string): boolean {
    return this.fotosAnchas().has(cooperativa);
  }

  medirImagen(cooperativa: string, evento: Event): void {
    const img = evento.target as HTMLImageElement;
    const relacion = img.naturalHeight > 0 ? img.naturalWidth / img.naturalHeight : 1;
    if (relacion >= 1.3) {
      this.fotosAnchas.update(f => new Set(f).add(cooperativa));
    }
  }

  logoFallido(cooperativa: string): void {
    this.logosFallidos.update(f => new Set(f).add(cooperativa));
  }

  ngOnInit(): void {
    this.publicidad.obtenerDestacadas().subscribe({
      next: lista => this.destacadas.set(lista),
      // La publicidad es opcional: si falla, simplemente no se muestra.
      error: () => this.destacadas.set([])
    });
  }
}
