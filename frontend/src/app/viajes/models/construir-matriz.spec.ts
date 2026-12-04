import { describe, expect, it } from 'vitest';

import {
  asignarServicioConIntercambio,
  construirMatriz,
  diasCicloHojaRuta
} from './construir-matriz';
import { FrecuenciaActiva, UnidadDisponibilidad } from './hoja-ruta-matriz.model';

describe('construirMatriz', () => {
  it('calculates the full roster cycle from buses and active frequencies', () => {
    expect(diasCicloHojaRuta(12, 10)).toBe(12);
    expect(diasCicloHojaRuta(13, 10)).toBe(13);
    expect(diasCicloHojaRuta(11, 10)).toBe(12);
  });

  it('moves the replaced route bus into the selected stop row', () => {
    const dia = {
      servicio: new Map([[1, 11]]),
      reten: [21, 22],
      sugerido: new Set(['S:1', 'R:0'])
    };

    asignarServicioConIntercambio(dia, 1, 21);

    expect(dia.servicio.get(1)).toBe(21);
    expect(dia.reten).toEqual([11, 22]);
    expect(dia.sugerido.has('R:0')).toBe(false);
  });

  it('rota cada bus a la siguiente frecuencia en días consecutivos', () => {
    const fechas = ['2026-11-11', '2026-11-12', '2026-11-13'];
    const frecuencias: FrecuenciaActiva[] = [
      { id: 1, ruta: 'Ambato-Quito', hora: '06:00', codigo: null },
      { id: 2, ruta: 'Latacunga-Quito', hora: '07:00', codigo: null },
      { id: 3, ruta: 'Guayaquil-Quito', hora: '08:00', codigo: null }
    ];
    const unidades: UnidadDisponibilidad[] = Array.from({ length: 5 }, (_, i) => ({
      busId: i + 1,
      numeroInterno: `Bus ${i + 1}`,
      situacion: 'DISPONIBLE'
    }));

    const matriz = construirMatriz(
      fechas,
      [],
      frecuencias,
      new Map(fechas.map(fecha => [fecha, unidades]))
    );

    const busEnFrecuencia = (dia: number, frecuenciaId: number) =>
      matriz.dias[dia].servicio.get(frecuenciaId);

    expect([
      busEnFrecuencia(0, 1),
      busEnFrecuencia(1, 2),
      busEnFrecuencia(2, 3)
    ]).toEqual([1, 1, 1]);
    expect(matriz.dias.every(dia => dia.sugerido.size === 5)).toBe(true);
  });

  it('creates one stop row for each bus beyond the active frequencies, with two as minimum', () => {
    const fechas = ['2026-11-11'];
    const frecuencias: FrecuenciaActiva[] = [
      { id: 1, ruta: 'Ambato-Quito', hora: '06:00', codigo: 'R01' },
      { id: 2, ruta: 'Latacunga-Quito', hora: '07:00', codigo: 'R02' }
    ];
    const unidades: UnidadDisponibilidad[] = Array.from({ length: 5 }, (_, i) => ({
      busId: i + 1,
      numeroInterno: `Bus ${i + 1}`,
      situacion: 'DISPONIBLE'
    }));

    const matriz = construirMatriz(
      fechas,
      [],
      frecuencias,
      new Map([[fechas[0], unidades]])
    );

    expect(matriz.retenesIdx).toEqual([0, 1, 2]);
    expect(matriz.dias[0].reten).toEqual([3, 4, 5]);
  });
});
