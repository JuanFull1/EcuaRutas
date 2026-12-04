import { acentoLegible, colorCooperativa, textoLegible } from './colores-cooperativa';

describe('Colores de cooperativas', () => {
  it('rechaza valores fuera de #RRGGBB', () => {
    expect(colorCooperativa('red', '#152F4D')).toBe('#152F4D');
    expect(colorCooperativa('#ffffff', '#152F4D')).toBe('#FFFFFF');
  });
  it('elige texto negro en fondo blanco y blanco en fondo negro', () => {
    expect(textoLegible('#FFFFFF')).toBe('#000000');
    expect(textoLegible('#000000')).toBe('#FFFFFF');
  });
  it('convierte tonos claros en acentos legibles sobre blanco', () => {
    expect(acentoLegible('#FFFFFF')).not.toBe('#FFFFFF');
  });
});