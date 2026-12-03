import { Component, ElementRef, OnDestroy, output, signal, viewChild } from '@angular/core';
import jsQR from 'jsqr';

/** Lee un código QR con la cámara. Requiere HTTPS o localhost. */
@Component({
  selector: 'app-escaner-qr',
  standalone: true,
  template: `
    <button type="button" class="btn btn-outline-primary"
            (click)="activa() ? detener() : iniciar()">
      <i class="bi bi-camera me-1"></i>{{ activa() ? 'Cerrar cámara' : 'Escanear con cámara' }}
    </button>
    @if (error()) { <div class="text-danger small mt-2">{{ error() }}</div> }
    <video #video class="w-100 mt-2 rounded" style="max-width: 320px" playsinline muted
           [class.d-none]="!activa()"></video>
  `
})
export class EscanerQr implements OnDestroy {
  readonly leido = output<string>();
  readonly activa = signal(false);
  readonly error = signal('');

  private readonly video = viewChild.required<ElementRef<HTMLVideoElement>>('video');
  private readonly lienzo = document.createElement('canvas');
  private flujo: MediaStream | null = null;
  private cuadro = 0;
  private destruido = false;

  async iniciar(): Promise<void> {
    this.error.set('');
    if (!navigator.mediaDevices?.getUserMedia) {
      this.error.set('La cámara no está disponible. Usa el campo de código.');
      return;
    }
    try {
      const flujo = await navigator.mediaDevices.getUserMedia({ video: { facingMode: 'environment' } });
      if (this.destruido) {
        flujo.getTracks().forEach(t => t.stop());
        return;
      }
      this.flujo = flujo;
      const video = this.video().nativeElement;
      video.srcObject = flujo;
      await video.play();
      this.activa.set(true);
      this.leer();
    } catch {
      this.detener();
      this.error.set('No se pudo abrir la cámara. Revisa el permiso o usa el campo de código.');
    }
  }

  detener(): void {
    cancelAnimationFrame(this.cuadro);
    this.flujo?.getTracks().forEach(t => t.stop());
    this.flujo = null;
    this.activa.set(false);
  }

  ngOnDestroy(): void {
    this.destruido = true;
    this.detener();
  }

  private leer(): void {
    const video = this.video().nativeElement;
    const contexto = this.lienzo.getContext('2d', { willReadFrequently: true });

    if (contexto && video.videoWidth > 0) {
      this.lienzo.width = video.videoWidth;
      this.lienzo.height = video.videoHeight;
      contexto.drawImage(video, 0, 0);
      const imagen = contexto.getImageData(0, 0, this.lienzo.width, this.lienzo.height);
      const qr = jsQR(imagen.data, imagen.width, imagen.height);
      if (qr?.data) {
        // Una lectura por apertura: evita validar dos veces el mismo boleto.
        this.detener();
        this.leido.emit(qr.data);
        return;
      }
    }

    this.cuadro = requestAnimationFrame(() => this.leer());
  }
}
