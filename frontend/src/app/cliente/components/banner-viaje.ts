import { Component, signal } from '@angular/core';
import { BusIlustrado } from './ilustraciones';

@Component({
  selector: 'app-banner-viaje',
  standalone: true,
  imports: [BusIlustrado],
  template: `
    <section class="banner" aria-label="Viaja por Ecuador">

      <svg class="banner-fondo" viewBox="0 0 1200 260" preserveAspectRatio="xMidYMid slice" aria-hidden="true" focusable="false">
        <defs>
          <linearGradient id="ban-cielo" x1="0" y1="0" x2="0" y2="1">
            <stop offset="0" stop-color="#2f78c0" />
            <stop offset="1" stop-color="#cfe9f8" />
          </linearGradient>
          <linearGradient id="ban-sombra" x1="0" y1="0" x2="1" y2="0">
            <stop offset="0" stop-color="#0b2545" stop-opacity="0.85" />
            <stop offset="0.55" stop-color="#0b2545" stop-opacity="0.15" />
            <stop offset="1" stop-color="#0b2545" stop-opacity="0" />
          </linearGradient>
        </defs>
        <rect width="1200" height="260" fill="url(#ban-cielo)" />
        <ellipse cx="300" cy="50" rx="90" ry="16" fill="#fff" opacity="0.8" />
        <ellipse cx="880" cy="34" rx="120" ry="18" fill="#fff" opacity="0.8" />
        <ellipse cx="1060" cy="70" rx="80" ry="12" fill="#fff" opacity="0.7" />
        <path d="M430 230 L650 78 Q700 30 750 78 L980 230Z" fill="#6f84a0" />
        <path d="M650 78 Q700 30 750 78 L728 92 L706 70 L684 94Z" fill="#fff" />
        <path d="M0 200 Q200 150 420 196 T860 180 T1200 170 V260 H0Z" fill="#5fa352" />
        <path d="M0 230 Q300 190 700 224 T1200 210 V260 H0Z" fill="#3f8a43" />
        <path d="M520 260 Q860 204 1200 170 V260Z" fill="#4a5360" />
        <path d="M560 252 Q880 204 1200 178" stroke="#fff" stroke-width="3" stroke-dasharray="26 22" fill="none" opacity="0.9" />
        <rect width="1200" height="260" fill="url(#ban-sombra)" />
        <svg app-bus class="banner-bus" color="#1f5fbf" x="800" y="96" width="330" height="138"></svg>
      </svg>

      <!-- Foto real opcional: public/images/banner.jpg (si no existe, se ve el dibujo). -->
      <img
        class="banner-foto"
        [class.banner-foto-visible]="fotoLista()"
        src="/images/banner.jpg"
        alt=""
        (load)="fotoLista.set(true)"
        (error)="fotoLista.set(false)"
      >
      @if (fotoLista()) {
        <div class="banner-velo" aria-hidden="true"></div>
      }

      <div class="banner-texto">
        <h2 class="banner-titulo">Viaja por Ecuador</h2>
        <p class="banner-sub">Conecta tus ciudades y descubre sus paisajes.</p>
      </div>

    </section>
  `,
  styles: [`
    :host { display: block; }

    .banner {
      position: relative;
      overflow: hidden;
      min-height: 11rem;
      margin-bottom: 1.25rem;
      border-radius: 1rem;
      background: #0b2545;
    }

    .banner-fondo {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
    }

    .banner-foto {
      position: absolute;
      inset: 0;
      width: 100%;
      height: 100%;
      object-fit: cover;
      opacity: 0;
    }

    .banner-foto-visible { opacity: 1; }

    .banner-velo {
      position: absolute;
      inset: 0;
      background: linear-gradient(90deg, rgba(11, 37, 69, 0.8), rgba(11, 37, 69, 0) 65%);
    }

    .banner-texto {
      position: relative;
      display: flex;
      flex-direction: column;
      justify-content: center;
      min-height: 11rem;
      padding: 1.5rem 2rem;
      color: #fff;
      text-shadow: 0 2px 10px rgba(0, 0, 0, 0.35);
    }

    .banner-titulo {
      margin: 0 0 0.35rem;
      font-size: clamp(1.7rem, 4vw, 2.6rem);
      font-weight: 800;
      letter-spacing: -0.02em;
      line-height: 1.1;
    }

    @media (max-width: 576px) {
      /* En pantallas angostas el bus taparía el texto. */
      .banner-bus { display: none; }
    }

    .banner-sub {
      margin: 0;
      max-width: 26rem;
      font-size: 1.05rem;
    }
  `]
})
export class BannerViaje {
  readonly fotoLista = signal(false);
}
