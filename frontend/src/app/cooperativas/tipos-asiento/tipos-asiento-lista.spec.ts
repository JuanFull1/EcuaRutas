import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { API_URL } from '../../services/api.config';
import { AuthService } from '../../services/auth.service';
import { TiposAsientoLista } from './tipos-asiento-lista';

describe('Tipos de asiento: precio y disponibilidad', () => {
  const tipos = [
    { id: 1, cooperativaId: null, nombre: 'NORMAL', recargoPorcentaje: 0, activo: true, habilitado: true },
    { id: 3, cooperativaId: null, nombre: 'PREFERENCIAL', recargoPorcentaje: -50, activo: true, habilitado: true }
  ];

  it('muestra el descuento y deshabilita solo el asiento especial', () => {
    TestBed.configureTestingModule({
      imports: [TiposAsientoLista],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: AuthService, useValue: { usuarioActual: () => ({ cooperativaId: 5 }) } }
      ]
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(TiposAsientoLista);
    fixture.detectChanges();
    http.expectOne(`${API_URL}/tipos-asiento?cooperativaId=5`).flush(tipos);
    fixture.detectChanges();
    const html: HTMLElement = fixture.nativeElement;

    expect(html.textContent).toContain('-50 % de descuento');
    expect(html.querySelector('[aria-label="Deshabilitar NORMAL"]')).toBeNull();
    html.querySelector<HTMLButtonElement>('[aria-label="Deshabilitar PREFERENCIAL"]')!.click();

    const peticion = http.expectOne(`${API_URL}/tipos-asiento/3/disponibilidad`);
    expect(peticion.request.body).toEqual({ habilitado: false });
  });
});
