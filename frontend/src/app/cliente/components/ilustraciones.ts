import { Component, input } from '@angular/core';

/** Escenas de paisaje ecuatoriano dibujadas en SVG (miniaturas de las rutas). */
@Component({
  selector: 'svg[app-escena]',
  standalone: true,
  host: {
    viewBox: '0 0 160 110',
    preserveAspectRatio: 'xMidYMid slice',
    'aria-hidden': 'true',
    focusable: 'false'
  },
  template: `
    @switch (tipo()) {

      @case ('iglesia') {
        <svg:defs>
          <svg:linearGradient id="esc-cielo-iglesia" x1="0" y1="0" x2="0" y2="1">
            <svg:stop offset="0" stop-color="#7fb8e6" />
            <svg:stop offset="1" stop-color="#e9f4fb" />
          </svg:linearGradient>
        </svg:defs>
        <svg:rect width="160" height="110" fill="url(#esc-cielo-iglesia)" />
        <svg:path d="M0 78 Q40 50 80 72 T160 60 V110 H0Z" fill="#6aa65a" />
        <svg:path d="M0 92 Q50 70 100 88 T160 80 V110 H0Z" fill="#4f8f48" />
        <svg:rect x="46" y="48" width="68" height="46" fill="#f3e6cf" />
        <svg:rect x="62" y="30" width="36" height="22" fill="#efdcbc" />
        <svg:path d="M62 30 Q80 8 98 30Z" fill="#c9604a" />
        <svg:rect x="78.5" y="4" width="3" height="10" fill="#8a6d3b" />
        <svg:rect x="70" y="34" width="6" height="10" rx="3" fill="#8a6d3b" />
        <svg:rect x="84" y="34" width="6" height="10" rx="3" fill="#8a6d3b" />
        <svg:rect x="72" y="66" width="16" height="28" rx="8" fill="#8a6d3b" />
        <svg:rect x="52" y="60" width="8" height="12" rx="4" fill="#b9a27a" />
        <svg:rect x="100" y="60" width="8" height="12" rx="4" fill="#b9a27a" />
        <svg:rect x="0" y="94" width="160" height="16" fill="#7a7f87" />
      }

      @case ('cascada') {
        <svg:defs>
          <svg:linearGradient id="esc-agua-cascada" x1="0" y1="0" x2="0" y2="1">
            <svg:stop offset="0" stop-color="#ffffff" />
            <svg:stop offset="1" stop-color="#b9e3f2" />
          </svg:linearGradient>
        </svg:defs>
        <svg:rect width="160" height="110" fill="#bfe3d0" />
        <svg:path d="M0 0 H70 Q60 30 66 60 L56 110 H0Z" fill="#2f7d3c" />
        <svg:path d="M160 0 H92 Q104 34 98 62 L110 110 H160Z" fill="#256b34" />
        <svg:path d="M70 0 H92 Q96 40 94 66 L100 110 H62 L66 66 Q68 40 70 0Z" fill="url(#esc-agua-cascada)" />
        <svg:path d="M76 6 V60 M82 4 V64 M88 8 V58" stroke="#ffffff" stroke-width="1.5" opacity="0.8" />
        <svg:ellipse cx="80" cy="100" rx="40" ry="10" fill="#8fd3e8" />
        <svg:ellipse cx="80" cy="96" rx="22" ry="5" fill="#ffffff" opacity="0.75" />
        <svg:circle cx="30" cy="40" r="10" fill="#3f9a4d" />
        <svg:circle cx="132" cy="46" r="12" fill="#348a43" />
      }

      @case ('costa') {
        <svg:defs>
          <svg:linearGradient id="esc-cielo-costa" x1="0" y1="0" x2="0" y2="1">
            <svg:stop offset="0" stop-color="#ffb870" />
            <svg:stop offset="1" stop-color="#fde9c4" />
          </svg:linearGradient>
        </svg:defs>
        <svg:rect width="160" height="110" fill="url(#esc-cielo-costa)" />
        <svg:circle cx="112" cy="40" r="16" fill="#fff3c4" />
        <svg:rect y="52" width="160" height="30" fill="#2a8fb8" />
        <svg:path d="M0 60 Q20 56 40 60 T80 60 T120 60 T160 60" stroke="#8fd3e8" stroke-width="2" fill="none" />
        <svg:path d="M0 80 Q60 70 160 84 V110 H0Z" fill="#f0d9a8" />
        <svg:path d="M36 100 Q38 70 46 52" stroke="#7a5a32" stroke-width="3" fill="none" />
        <svg:path d="M46 52 Q30 44 22 52 M46 52 Q58 40 70 48 M46 52 Q44 36 56 32 M46 52 Q36 40 28 38" stroke="#2f7d3c" stroke-width="4" stroke-linecap="round" fill="none" />
      }

      @default {
        <svg:defs>
          <svg:linearGradient id="esc-cielo-volcan" x1="0" y1="0" x2="0" y2="1">
            <svg:stop offset="0" stop-color="#4f9fdc" />
            <svg:stop offset="1" stop-color="#d6ecf9" />
          </svg:linearGradient>
        </svg:defs>
        <svg:rect width="160" height="110" fill="url(#esc-cielo-volcan)" />
        <svg:ellipse cx="34" cy="26" rx="22" ry="7" fill="#ffffff" opacity="0.85" />
        <svg:ellipse cx="126" cy="18" rx="18" ry="6" fill="#ffffff" opacity="0.8" />
        <svg:path d="M26 84 L70 36 Q80 24 90 36 L138 84Z" fill="#6f84a0" />
        <svg:path d="M70 36 Q80 24 90 36 L86 40 L81 34 L76 41Z" fill="#ffffff" />
        <svg:path d="M0 84 Q40 62 80 80 T160 72 V110 H0Z" fill="#5fa352" />
        <svg:path d="M0 98 Q60 80 160 94 V110 H0Z" fill="#3f8a43" />
      }
    }
  `
})
export class EscenaPaisaje {
  readonly tipo = input<'volcan' | 'iglesia' | 'cascada' | 'costa'>('volcan');
}

/** Bus interprovincial de perfil, con el color de la cooperativa. */
@Component({
  selector: 'svg[app-bus]',
  standalone: true,
  host: {
    viewBox: '0 0 240 100',
    'aria-hidden': 'true',
    focusable: 'false'
  },
  template: `
    <svg:ellipse cx="120" cy="92" rx="104" ry="5" fill="#000000" opacity="0.16" />
    <svg:rect x="10" y="14" width="214" height="62" rx="14" fill="#ffffff" />
    <svg:path d="M10 56 H224 V62 Q224 76 210 76 H24 Q10 76 10 62Z" [attr.fill]="color()" />
    <svg:path d="M10 48 H224" [attr.stroke]="color()" stroke-width="4" />
    <svg:rect x="26" y="24" width="30" height="20" rx="4" fill="#27445f" />
    <svg:rect x="62" y="24" width="30" height="20" rx="4" fill="#27445f" />
    <svg:rect x="98" y="24" width="30" height="20" rx="4" fill="#27445f" />
    <svg:rect x="134" y="24" width="30" height="20" rx="4" fill="#27445f" />
    <svg:path d="M172 24 H208 Q220 24 220 38 V44 H172Z" fill="#27445f" />
    <svg:rect x="26" y="24" width="30" height="5" rx="2" fill="#ffffff" opacity="0.35" />
    <svg:rect x="62" y="24" width="30" height="5" rx="2" fill="#ffffff" opacity="0.35" />
    <svg:circle cx="214" cy="64" r="3.5" fill="#ffd35c" />
    <svg:circle cx="64" cy="78" r="13" fill="#232b33" />
    <svg:circle cx="64" cy="78" r="6" fill="#b9c3cd" />
    <svg:circle cx="178" cy="78" r="13" fill="#232b33" />
    <svg:circle cx="178" cy="78" r="6" fill="#b9c3cd" />
  `
})
export class BusIlustrado {
  readonly color = input('#1f5fbf');
}
