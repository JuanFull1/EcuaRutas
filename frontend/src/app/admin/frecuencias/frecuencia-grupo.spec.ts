import { TestBed } from '@angular/core/testing';

import { FrecuenciaFormulario, GuardarFrecuencia } from './frecuencia-formulario';

describe('Frecuencia asociada a un grupo de buses', () => {
  function crear() {
    TestBed.configureTestingModule({ imports: [FrecuenciaFormulario] });
    const fixture = TestBed.createComponent(FrecuenciaFormulario);
    fixture.componentRef.setInput('autorizado', true);
    fixture.componentRef.setInput('cooperativas', [{ id: 4, nombre: 'Coop' }]);
    fixture.componentRef.setInput('rutas', [{ id: 2, nombre: 'Quito - Cuenca', activa: true }]);
    fixture.componentRef.setInput('resoluciones', [{ id: 3, cooperativaId: 4, numeroResolucion: 'ANT-1', activa: true }]);
    fixture.componentRef.setInput('grupos', [{ id: 9, cooperativaId: 4, nombre: 'Largas', activo: true }]);
    fixture.detectChanges();
    const emitidas: GuardarFrecuencia[] = [];
    fixture.componentInstance.guardarFrecuencia.subscribe(e => emitidas.push(e));
    fixture.componentInstance.form.patchValue({ cooperativaId: 4, rutaId: 2, resolucionAntId: 3, horaSalida: '08:00' });
    return { componente: fixture.componentInstance, emitidas };
  }

  it('no guarda sin grupo', () => {
    const { componente, emitidas } = crear();
    componente.guardar();
    expect(emitidas.length).toBe(0);
  });

  it('envía el grupo seleccionado', () => {
    const { componente, emitidas } = crear();
    componente.form.controls.grupoBusId.setValue(9);
    componente.guardar();
    expect(emitidas[0].datos.grupoBusId).toBe(9);
  });
});
