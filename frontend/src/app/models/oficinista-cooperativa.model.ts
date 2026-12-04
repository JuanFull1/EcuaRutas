export interface OficinistaCooperativa {
  id: number;
  cedula: string | null;
  nombres: string;
  apellidos: string;
  correo: string;
  telefono: string | null;
  activo: boolean;
  rolId: number;
  rolCodigo: string;
  rolNombre: string;
  cooperativaId: number | null;
  cooperativaNombre: string | null;
  creadoEn: string;
  actualizadoEn: string;
}

export interface DatosOficinista {
  cedula: string;
  nombres: string;
  apellidos: string;
  correo: string;
  telefono: string | null;
}

export interface CrearOficinista extends DatosOficinista {
  password: string;
  confirmarPassword: string;
}
