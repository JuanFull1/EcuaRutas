const COLOR_VALIDO = /^#[0-9a-fA-F]{6}$/;

export function colorCooperativa(valor: string | null | undefined, predeterminado: string): string {
  const candidato = valor?.trim() ?? '';
  return COLOR_VALIDO.test(candidato) ? candidato.toUpperCase() : predeterminado;
}

export function textoLegible(fondo: string): '#FFFFFF' | '#000000' {
  const hex = colorCooperativa(fondo, '#152F4D');
  const rgb = [1, 3, 5].map(inicio => parseInt(hex.slice(inicio, inicio + 2), 16) / 255);
  const lineal = rgb.map(v => v <= 0.04045 ? v / 12.92 : Math.pow((v + 0.055) / 1.055, 2.4));
  const luminancia = lineal[0] * 0.2126 + lineal[1] * 0.7152 + lineal[2] * 0.0722;
  const contrasteBlanco = 1.05 / (luminancia + 0.05);
  const contrasteNegro = (luminancia + 0.05) / 0.05;
  return contrasteBlanco >= contrasteNegro ? '#FFFFFF' : '#000000';
}

export function acentoLegible(fondo: string): string {
  const hex = colorCooperativa(fondo, '#1769AA');
  const contrasteSobreBlanco = (color: string): number => {
    const rgb = [1, 3, 5].map(i => parseInt(color.slice(i, i + 2), 16) / 255);
    const x = rgb.map(c => c <= 0.04045 ? c / 12.92 : Math.pow((c + 0.055) / 1.055, 2.4));
    return 1.05 / (x[0] * 0.2126 + x[1] * 0.7152 + x[2] * 0.0722 + 0.05);
  };
  if (contrasteSobreBlanco(hex) >= 4.5) return hex;
  const canales = [1, 3, 5].map(i => parseInt(hex.slice(i, i + 2), 16));
  for (let fraccion = 0.95; fraccion >= 0; fraccion -= 0.05) {
    const candidato = '#' + canales.map(c => Math.floor(c * fraccion).toString(16).padStart(2, '0')).join('');
    if (contrasteSobreBlanco(candidato) >= 4.5) return candidato.toUpperCase();
  }
  return '#000000';
}