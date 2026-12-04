/** Texto del ajuste de precio de un tipo de asiento. */
export function textoPorcentaje(porcentaje: number): string {
  if (porcentaje > 0) return `+${porcentaje} % de recargo`;
  if (porcentaje < 0) return `${porcentaje} % de descuento`;
  return 'Tarifa normal';
}
