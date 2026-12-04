import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';

import { AuthService } from '../../../services/auth.service';
import { HojaRutaService } from '../../services/hoja-ruta.service';
import { HojaRutaManualPagina } from './hoja-ruta-manual';

describe('HojaRutaManualPagina', () => {
  const grupo = {
    id: 8,
    cooperativaId: 3,
    nombre: 'Flota principal',
    descripcion: null,
    activo: true
  };

  it('keeps the group selector available when loading frequencies fails', async () => {
    const api = {
      grupos: vi.fn().mockReturnValue(of([grupo])),
      frecuencias: vi.fn().mockReturnValue(throwError(() => new Error('No response'))),
      unidades: vi.fn().mockReturnValue(of([])),
      listar: vi.fn().mockReturnValue(of([])),
      crearManual: vi.fn()
    };

    await TestBed.configureTestingModule({
      imports: [HojaRutaManualPagina],
      providers: [
        provideRouter([]),
        { provide: HojaRutaService, useValue: api },
        { provide: AuthService, useValue: { usuarioActual: () => ({ cooperativaId: 3 }) } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({}) } }
        }
      ]
    }).compileComponents();

    const fixture = TestBed.createComponent(HojaRutaManualPagina);
    fixture.detectChanges();

    expect(fixture.componentInstance.grupos).toEqual([grupo]);
    expect(fixture.componentInstance.grupoBusId).toBe(8);
    expect(fixture.componentInstance.errorFrecuencias).toContain('No se pudieron cargar');
  });

  it('saves only assigned services and retain units when all assignments are valid', async () => {
    const frecuencias = [
      { id: 11, ruta: 'Norte', hora: '08:00', codigo: 'N-1' },
      { id: 12, ruta: 'Sur', hora: '09:00', codigo: 'S-1' }
    ];
    const unidades = [1, 2, 3, 4].map(busId => ({
      busId,
      numeroInterno: `BUS-${busId}`,
      situacion: 'DISPONIBLE' as const
    }));
    const api = {
      grupos: vi.fn().mockReturnValue(of([grupo])),
      frecuencias: vi.fn().mockReturnValue(of(frecuencias)),
      unidades: vi.fn().mockReturnValue(of(unidades)),
      listar: vi.fn().mockReturnValue(of([])),
      crearManual: vi.fn().mockReturnValue(of({}))
    };

    await TestBed.configureTestingModule({
      imports: [HojaRutaManualPagina],
      providers: [
        provideRouter([]),
        { provide: HojaRutaService, useValue: api },
        { provide: AuthService, useValue: { usuarioActual: () => ({ cooperativaId: 3 }) } },
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { queryParamMap: convertToParamMap({}) } }
        }
      ]
    }).compileComponents();

    const fixture = TestBed.createComponent(HojaRutaManualPagina);
    fixture.detectChanges();
    const pagina = fixture.componentInstance;

    pagina.servicios[0].busId = 1;
    pagina.retenes = [2, 3];

    expect(pagina.erroresValidacion).toEqual([]);
    expect(pagina.puedeGuardar).toBe(true);

    pagina.guardar();

    expect(api.crearManual).toHaveBeenCalledWith(
      expect.objectContaining({
        grupoBusId: 8,
        detalles: [
          expect.objectContaining({ busId: 1, frecuenciaId: 11, tipoAsignacion: 'SERVICIO' }),
          expect.objectContaining({ busId: 2, frecuenciaId: null, tipoAsignacion: 'PARADA' }),
          expect.objectContaining({ busId: 3, frecuenciaId: null, tipoAsignacion: 'PARADA' })
        ]
      })
    );
  });
});
