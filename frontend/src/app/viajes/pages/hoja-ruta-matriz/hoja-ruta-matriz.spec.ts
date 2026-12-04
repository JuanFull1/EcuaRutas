import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap } from '@angular/router';
import { of } from 'rxjs';

import { AuthService } from '../../../services/auth.service';
import { HojaRutaService } from '../../services/hoja-ruta.service';
import { HojaRutaMatrizPagina } from './hoja-ruta-matriz';

describe('HojaRutaMatrizPagina', () => {
  it('selects and loads the only active group returned by the API', async () => {
    const grupo = {
      id: 8,
      cooperativaId: 3,
      nombre: 'Flota principal',
      descripcion: null,
      activo: true
    };
    const api = {
      grupos: vi.fn().mockReturnValue(of([grupo, { ...grupo, id: 9, nombre: 'Inactivo', activo: false }]))
    };

    await TestBed.configureTestingModule({
      imports: [HojaRutaMatrizPagina],
      providers: [
        { provide: HojaRutaService, useValue: api },
        { provide: AuthService, useValue: { usuarioActual: () => ({ cooperativaId: 3 }) } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({}) } }
        }
      ]
    }).compileComponents();

    const fixture = TestBed.createComponent(HojaRutaMatrizPagina);
    const cargar = vi.spyOn(fixture.componentInstance, 'cargar');
    fixture.detectChanges();

    const selector = fixture.nativeElement.querySelector('#grupo') as HTMLSelectElement;
    expect(selector.value).toBe('8');
    expect(selector.textContent).toContain('Flota principal');
    expect(selector.textContent).not.toContain('Inactivo');
    expect(cargar).toHaveBeenCalledOnce();
  });

});
