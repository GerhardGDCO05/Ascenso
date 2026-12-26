import {
  formatearTelefono,
  sanitizarMontoDecimal,
  validarEmail,
} from "@/lib/validation/donantes-form";

const NOMBRE_PERSONA_REGEX = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü\s'-]+$/;
const CEDULA_VALIDA_REGEX = /^(?:[VE]-?)?\d{6,10}$/i;
const DECIMALES_MAX_REGEX = /^\d+(?:\.\d{1,2})?$/;

export { formatearTelefono, sanitizarMontoDecimal };

/**
 * Permite únicamente letras (incluyendo acentos y ñ), espacios, apóstrofes y guiones.
 */
export function sanitizarNombrePersona(valor: string): string {
  return valor.replace(/[^A-Za-zÁÉÍÓÚáéíóúÑñÜü\s'-]/g, "").slice(0, 100);
}

/**
 * Bloquea letras sueltas (ej. "AAAAAAA") permitiendo solo prefijo opcional V/E
 * seguido de guion opcional y hasta 10 dígitos, o únicamente dígitos.
 */
export function sanitizarCedulaIdentidad(valor: string): string {
  const limpio = valor.toUpperCase().replace(/[^VE0-9-]/g, "");
  if (!limpio) return "";

  const primeraLetra = limpio[0];
  if (primeraLetra === "V" || primeraLetra === "E") {
    const resto = limpio.slice(1);
    const tieneGuion = resto.startsWith("-");
    const digitos = resto.replace(/\D/g, "").slice(0, 10);
    return `${primeraLetra}${tieneGuion ? "-" : ""}${digitos}`;
  }

  return limpio.replace(/\D/g, "").slice(0, 10);
}

/**
 * Permite únicamente dígitos enteros para edades (máximo 3 caracteres).
 */
export function sanitizarEdadEntera(valor: string): string {
  return valor.replace(/\D/g, "").slice(0, 3);
}

export function validarNombrePostulante(valor: string, etiqueta: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return `Ingresa tus ${etiqueta.toLowerCase()}.`;
  if (limpio.length < 2) return `Ingresa tus ${etiqueta.toLowerCase()} (mínimo 2 caracteres).`;
  if (limpio.length > 100) return `No puede superar los 100 caracteres.`;
  if (!NOMBRE_PERSONA_REGEX.test(limpio)) {
    return "Usa únicamente letras, espacios, apóstrofes o guiones.";
  }
  return null;
}

export function validarCedulaPostulante(valor: string): string | null {
  const limpio = valor.trim().toUpperCase();
  if (!limpio) return "Ingresa tu cédula de identidad.";
  if (!CEDULA_VALIDA_REGEX.test(limpio)) {
    return "Formato inválido. Usa solo dígitos (6 a 10) con prefijo V- o E- opcional (ej. V-28451920).";
  }
  return null;
}

export function obtenerFechaLocalIso(): string {
  const ahora = new Date();
  return `${ahora.getFullYear()}-${String(ahora.getMonth() + 1).padStart(2, "0")}-${String(ahora.getDate()).padStart(2, "0")}`;
}

export function validarFechaNacimientoPostulante(valor: string): string | null {
  if (!valor) {
    return "Selecciona tu fecha de nacimiento para verificar el rango de edad.";
  }
  const hoyIso = obtenerFechaLocalIso();
  if (valor < "1900-01-01" || valor > hoyIso) {
    return "Ingresa una fecha de nacimiento válida entre el año 1900 y la fecha actual.";
  }
  return null;
}

export function validarCorreoPostulante(valor: string): string | null {
  return validarEmail(valor);
}

export function validarTelefonoPostulante(valor: string): string | null {
  const digitos = valor.replace(/\D/g, "");
  if (digitos.length === 0) return "Ingresa tu teléfono de contacto.";
  if (digitos.length < 7 || digitos.length > 15) {
    return "Ingresa un teléfono válido entre 7 y 15 dígitos (ej. +58 412 5550194).";
  }
  return null;
}

export function validarPromedioPostulante(valor: string): string | null {
  const limpio = valor.trim().replace(",", ".");
  if (!limpio) return "Ingresa tu promedio en una escala de 0 a 20.";
  if (!DECIMALES_MAX_REGEX.test(limpio)) {
    return "Ingresa un valor numérico con hasta 2 decimales (ej. 17.40).";
  }
  const numero = Number(limpio);
  if (!Number.isFinite(numero) || numero < 0 || numero > 20) {
    return "Ingresa tu promedio en una escala de 0 a 20.";
  }
  return null;
}

export function validarMontoNoNegativo(valor: string, mensajeInvalido: string): string | null {
  const limpio = valor.trim().replace(",", ".");
  if (!limpio) return mensajeInvalido;
  if (!DECIMALES_MAX_REGEX.test(limpio)) {
    return "Ingresa un monto válido con hasta 2 decimales.";
  }
  const numero = Number(limpio);
  if (!Number.isFinite(numero) || numero < 0) {
    return mensajeInvalido;
  }
  return null;
}

export function validarEdadFamiliar(valor: string, indice: number): string | null {
  const limpio = valor.trim();
  if (!limpio) return `Ingresa la edad del integrante #${indice + 1} (0 a 120 años).`;
  const edad = Number.parseInt(limpio, 10);
  if (!Number.isInteger(edad) || edad < 0 || edad > 120) {
    return `Revisa la edad del integrante #${indice + 1} (0 a 120 años).`;
  }
  return null;
}
