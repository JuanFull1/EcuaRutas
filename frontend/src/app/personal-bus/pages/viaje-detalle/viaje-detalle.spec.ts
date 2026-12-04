import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';

import { API_URL } from '../../../services/api.config';
import { ViajeDetalle } from './viaje-detalle';

const URL_VIAJES = `${API_URL}/operacion-bus/viajes`;

describe('Hoja de ruta del chófer', () => {
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      imports: [ViajeDetalle],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: ActivatedRoute, useValue: { snapshot: { paramMap: convertToParamMap({ id: '7' }) } } }
      ]
    });
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  function abrir(viajeId = 7) {
    const fixture = TestBed.createComponent(ViajeDetalle);
    fixture.detectChanges();
    http.expectOne(`${URL_VIAJES}/historial`).flush([{
      viajeId, estado: 'EN_CURSO', salidaProgramada: '2026-12-02T12:00:00Z', iniciadoEn: null,
      finalizadoEn: null, numeroInterno: '12', placa: 'TBA-1234', frecuenciaId: 3,
      frecuenciaCodigo: 'F-03', horaSalida: '07:00:00', origen: 'Ambato', destino: 'Quito',
      totalAbordados: 0, totalNoPresentados: 0
    }]);
    return fixture;
  }

  const pasajero = {
    ventaAsientoId: 40, numeroAsiento: '5', piso: 1, pasajero: 'Ana Prueba', documento: '0000000000',
    origen: 'Ambato', destino: 'Quito', destinoRutaParadaId: 9, codigoBoleto: 'V-5', estadoBoleto: 'ACTIVO',
    estadoAbordaje: 'PENDIENTE', ocupacionId: null, abordadoEn: null
  };

  it('no consulta pasajeros de un viaje que no está asignado', () => {
    const fixture = abrir(99);
    fixture.detectChanges();
    expect(fixture.nativeElement.textContent).toContain('no está asignado');
  });

  it('muestra el motivo cuando el boleto es rechazado', () => {
    const fixture = abrir();
    http.expectOne(`${URL_VIAJES}/7/pasajeros`).flush([pasajero]);

    fixture.componentInstance.validar('  TOKEN  ');
    const peticion = http.expectOne(`${URL_VIAJES}/7/abordar`);
    expect(peticion.request.body).toEqual({ qrToken: 'TOKEN' });
    peticion.flush({ mensaje: 'El boleto no corresponde a este viaje.' }, { status: 409, statusText: 'Conflict' });
    fixture.detectChanges();

    expect(fixture.nativeElement.textContent).toContain('BOLETO RECHAZADO');
    expect(fixture.nativeElement.textContent).toContain('no corresponde a este viaje');
  });

  it('confirma el boleto aceptado y recarga la hoja de ruta', () => {
    const fixture = abrir();
    http.expectOne(`${URL_VIAJES}/7/pasajeros`).flush([pasajero]);

    fixture.componentInstance.validar('TOKEN');
    http.expectOne(`${URL_VIAJES}/7/abordar`).flush({ id: 1, ventaAsientoId: 40, estado: 'ABORDADO' });
    http.expectOne(`${URL_VIAJES}/historial`).flush([]);
    fixture.detectChanges();

    expect(fixture.componentInstance.resultado()).toEqual({ aceptado: true, mensaje: 'Ana Prueba, asiento 5.' });
  });
});
