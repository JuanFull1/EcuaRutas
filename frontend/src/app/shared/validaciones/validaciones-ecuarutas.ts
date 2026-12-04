import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

// Reglas compartidas de ECR-GEN-0001, alineadas con la API .NET.
export function esCedulaEcuatoriana(valor: string): boolean {
  if (!/^[0-9]{10}$/.test(valor)) return false;
  const provincia = Number(valor.slice(0, 2));
  const tercero = Number(valor[2]);
  const provinciaRegular = provincia >= 1 && provincia <= 24 && tercero <= 5;
  // Serie 30: ecuatorianos inscritos en el exterior (tercer digito 4 o 5).
  const provinciaExterior = provincia === 30 && (tercero === 4 || tercero === 5);
  if (!provinciaRegular && !provinciaExterior) return false;
  let suma = 0;
  for (let i = 0; i < 9; i++) {
    let d = Number(valor[i]);
    if (i % 2 === 0) { d *= 2; if (d > 9) d -= 9; }
    suma += d;
  }
  return (10 - suma % 10) % 10 === Number(valor[9]);
}

export function esRucEcuatoriano(valor: string): boolean {
  if (!/^[0-9]{13}$/.test(valor)) return false;
  const provincia = Number(valor.slice(0, 2));
  if (provincia < 1 || provincia > 24) return false;
  const tercero = Number(valor[2]);
  if (tercero <= 5)
    return esCedulaEcuatoriana(valor.slice(0, 10)) && valor.slice(10) !== '000';
  let pesos: number[];
  let verificador: number;
  let inicio: number;
  if (tercero === 6) {
    pesos = [3, 2, 7, 6, 5, 4, 3, 2]; verificador = 8; inicio = 9;
  } else if (tercero === 9) {
    pesos = [4, 3, 2, 7, 6, 5, 4, 3, 2]; verificador = 9; inicio = 10;
  } else return false;
  const suma = pesos.reduce((acc, peso, i) => acc + Number(valor[i]) * peso, 0);
  const digito = (11 - suma % 11) % 11;
  return digito < 10 && digito === Number(valor[verificador])
    && /[1-9]/.test(valor.slice(inicio));
}

export function esContrasenaSegura(valor: string): boolean {
  return valor.length >= 8 && valor.length <= 100 && !/\s/.test(valor)
    && /[A-Z]/.test(valor) && /[a-z]/.test(valor)
    && /[0-9]/.test(valor) && /[^A-Za-z0-9\s]/.test(valor);
}

export const cedulaEcuadorValidador: ValidatorFn = (
  control: AbstractControl
): ValidationErrors | null => {
  const valor = String(control.value ?? '').trim();
  return !valor || esCedulaEcuatoriana(valor) ? null : { cedulaEcuador: true };
};

export const rucEcuadorValidador: ValidatorFn = (
  control: AbstractControl
): ValidationErrors | null => {
  const valor = String(control.value ?? '').trim();
  return !valor || esRucEcuatoriano(valor) ? null : { rucEcuador: true };
};

export const telefonoValidador: ValidatorFn = (
  control: AbstractControl
): ValidationErrors | null => {
  const valor = String(control.value ?? '').trim();
  return !valor || /^[0-9]{7,15}$/.test(valor) ? null : { telefono: true };
};

export const contrasenaSeguraValidador: ValidatorFn = (
  control: AbstractControl
): ValidationErrors | null => {
  const valor = String(control.value ?? '');
  return !valor || esContrasenaSegura(valor) ? null : { contrasenaSegura: true };
};

export const fechaNacimientoValidador: ValidatorFn = (
  control: AbstractControl
): ValidationErrors | null => {
  const valor = String(control.value ?? '').trim();
  if (!valor) return null;
  if (!/^\d{4}-\d{2}-\d{2}$/.test(valor)) return { fechaNacimiento: true };
  const fecha = new Date(`${valor}T12:00:00Z`);
  if (Number.isNaN(fecha.getTime()) || fecha.toISOString().slice(0, 10) !== valor)
    return { fechaNacimiento: true };
  const hoy = new Date();
  const limite = new Date(Date.UTC(hoy.getUTCFullYear() - 120, hoy.getUTCMonth(), hoy.getUTCDate(), 12));
  return fecha > hoy || fecha < limite ? { fechaNacimiento: true } : null;
};