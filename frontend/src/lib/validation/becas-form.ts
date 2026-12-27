import {
  sanitizarMontoDecimal,
  validarReferenciaBancaria,
} from "@/lib/validation/donantes-form";
import {
  sanitizarCedulaIdentidad,
  sanitizarEdadEntera,
  validarCedulaPostulante,
  validarPromedioPostulante,
} from "@/lib/validation/postulante-form";

export {
  sanitizarCedulaIdentidad,
  sanitizarEdadEntera,
  sanitizarMontoDecimal,
  validarCedulaPostulante,
  validarPromedioPostulante,
  validarReferenciaBancaria,
};

/**
 * Permite únicamente dígitos enteros positivos hasta el largo indicado.
 */
export function sanitizarEnteroPositivo(valor: string, maxDigitos = 6): string {
  return valor.replace(/\D/g, "").slice(0, maxDigitos);
}

/**
 * Permite únicamente un código de verificación en dos pasos de hasta 6 dígitos.
 */
export function sanitizarCodigoOtp(valor: string): string {
  return valor.replace(/\D/g, "").slice(0, 6);
}

/**
 * Permite únicamente dígitos para números de cuenta bancaria (hasta 24 dígitos).
 */
export function sanitizarNumeroCuentaBancaria(valor: string): string {
  return valor.replace(/\D/g, "").slice(0, 24);
}

/**
 * Permite únicamente el código numérico bancario de hasta 4 dígitos.
 */
export function sanitizarCodigoBanco(valor: string): string {
  return valor.replace(/\D/g, "").slice(0, 4);
}

export function validarCodigoOtp(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "Ingresa el código de verificación de 6 dígitos.";
  if (!/^\d{6}$/.test(limpio)) {
    return "El código de verificación debe tener exactamente 6 dígitos numéricos.";
  }
  return null;
}

export function validarJustificacion(
  valor: string,
  minimo = 10,
  etiqueta = "La justificación",
  maximo = 500,
): string | null {
  const limpio = valor.trim();
  if (!limpio) return `${etiqueta} es obligatoria.`;
  if (limpio.length < minimo) {
    return `${etiqueta} debe tener al menos ${minimo} caracteres.`;
  }
  if (limpio.length > maximo) {
    return `${etiqueta} no puede superar los ${maximo} caracteres.`;
  }
  return null;
}

export function validarNombreBanco(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El nombre del banco es obligatorio.";
  if (limpio.length < 3) return "Ingresa al menos 3 caracteres para el banco.";
  return null;
}

export function validarCodigoBanco(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El código del banco es obligatorio.";
  if (!/^\d{4}$/.test(limpio)) {
    return "El código bancario debe tener exactamente 4 dígitos (ej. 0105).";
  }
  return null;
}

export function validarNumeroCuentaBancaria(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El número de cuenta es obligatorio.";
  if (!/^\d{10,24}$/.test(limpio)) {
    return "Ingresa solo dígitos entre 10 y 24 caracteres.";
  }
  return null;
}

export function validarMontoMayorACero(valor: string, etiqueta = "El monto"): string | null {
  const limpio = valor.trim();
  if (!limpio) return `${etiqueta} es obligatorio.`;
  const numero = Number(limpio);
  if (!Number.isFinite(numero) || numero <= 0) {
    return `${etiqueta} debe ser mayor a 0.00 USD.`;
  }
  return null;
}

export function validarEnteroEnRango(
  valor: string,
  minimo: number,
  maximo: number,
  etiqueta: string,
): string | null {
  const limpio = valor.trim();
  if (!limpio) return `${etiqueta} es obligatorio.`;
  if (!/^\d+$/.test(limpio)) return `${etiqueta} debe ser un número entero.`;
  const numero = Number.parseInt(limpio, 10);
  if (numero < minimo || numero > maximo) {
    return `${etiqueta} debe estar entre ${minimo} y ${maximo}.`;
  }
  return null;
}
