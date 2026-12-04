import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { API_URL } from '../../services/api.config';
import { AuthService } from '../../services/auth.service';
import { BusFormulario } from './bus-formulario';

describe('Registro de unidades: prerrequisitos', () => {
  function crear(grupos: object[], plantillas: object[]) {
    TestBed.configureTestingModule({
      imports: [BusFormulario],
      providers: [
        provideRouter([]), provideHttpClient(), provideHttpClientTesting(),
        { provide: AuthService, useValue: { usuarioActual: () => ({ cooperativaId: 5 }) } }
      ]
    });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(BusFormulario);
    fixture.detectChanges();
    http.expectOne(`${API_URL}/grupos-buses?cooperativaId=5`).flush(grupos);
    http.expectOne(`${API_URL}/plantillas?cooperativaId=5`).flush(plantillas);
    fixture.detectChanges();
    return { fixture, http, componente: fixture.componentInstance };
  }

  const grupo = { id: 1, nombre: 'Largas', activo: true };
  const plantilla = { id: 2, nombre: 'Dos pisos', pisos: 2, activa: true, tieneBanio: false };

  it('muestra solo el anuncio, sin formulario, cuando falta algo', () => {
    const { fixture, componente, http } = crear([], []);
    const texto = fixture.nativeElement.textContent;

    expect(texto).toContain('un grupo de buses');
    expect(texto).toContain('una plantilla de asientos');
    expect(fixture.nativeElement.querySelector('form')).toBeNull();
    componente.guardar();
    http.verify();
  });

  it('muestra el formulario cuando ya hay grupo y plantilla', () => {
    const { fixture } = crear([grupo], [plantilla]);

    expect(fixture.nativeElement.querySelector('form')).not.toBeNull();
  });

  it('toma pisos y capacidad de la plantilla y los envía al crear', () => {
    const { componente, http } = crear([grupo], [plantilla]);
    componente.form.patchValue({ numeroInterno: '1', placa: 'ABC-1234', grupoBusId: 1, plantillaId: 2 });
    http.expectOne(`${API_URL}/plantillas/2`).flush(plantilla);
    http.expectOne(`${API_URL}/plantillas/2/asientos`).flush([
      { piso: 1, activo: true }, { piso: 2, activo: true }, { piso: 2, activo: true }
    ]);

    expect(componente.asientosPorPiso()).toEqual([{ piso: 1, total: 1 }, { piso: 2, total: 2 }]);
    componente.guardar();

    const peticion = http.expectOne(`${API_URL}/buses`);
    expect(peticion.request.body).toMatchObject({ grupoBusId: 1, plantillaId: 2, pisos: 2, capacidad: 3 });
  });
});
