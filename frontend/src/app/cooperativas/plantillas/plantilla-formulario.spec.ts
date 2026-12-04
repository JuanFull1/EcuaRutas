import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { PlantillaFormulario } from './plantilla-formulario';

describe('Plantilla de bus por pisos', () => {
  function crear() {
    TestBed.configureTestingModule({
      imports: [PlantillaFormulario],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()]
    });
    const componente = TestBed.createComponent(PlantillaFormulario).componentInstance;
    componente.seleccionarTipo(1);
    componente.cambiarPisos('2');
    return componente;
  }

  it('genera la cantidad de cada piso sin tocar el otro', () => {
    const c = crear();
    c.cambiarCantidad(1, '12');
    c.generar(1);
    c.cambiarCantidad(2, '30');
    c.generar(2);

    expect(c.asientosEnPiso(1)).toBe(12);
    expect(c.asientosEnPiso(2)).toBe(30);
    expect(c.nivel(1).filas).toBe(3);
    expect(c.nivel(2).filas).toBe(8);
  });

  it('recortar filas de un piso no afecta al otro', () => {
    const c = crear();
    c.cambiarCantidad(1, '12');
    c.generar(1);
    c.cambiarCantidad(2, '12');
    c.generar(2);
    c.cambiarFilas(2, '1');

    expect(c.asientosEnPiso(1)).toBe(12);
    expect(c.asientosEnPiso(2)).toBe(4);
  });

  it('no supera el máximo total de asientos', () => {
    const c = crear();
    c.cambiarCantidad(1, '70');
    c.generar(1);
    c.cambiarCantidad(2, '70');
    c.generar(2);

    expect(c.totalAsientos()).toBe(80);
  });

  it('no guarda si un piso quedó sin asientos', () => {
    const c = crear();
    c.form.controls.nombre.setValue('Dos pisos');
    c.cambiarCantidad(1, '8');
    c.generar(1);
    c.guardar();

    expect(c.errorGuardar()).toContain('Piso 2');
    expect(c.guardando()).toBe(false);
  });
});
