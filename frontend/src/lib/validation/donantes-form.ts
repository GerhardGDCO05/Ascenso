const EMAIL_REGEX = /^[^\s@]+@[^\s@]+\.[^\s@]{2,}$/;
const RIF_CEDULA_REGEX = /^([VEJGPvejgP]-?\d{6,10}(-?\d)?|\d{6,10})$/;
const NOMBRE_PERSONA_REGEX = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü.\s'-]+$/;
const PERIODO_ACADEMICO_REGEX = /^\d{4}-([1-9]\d*|I{1,3}|IV)$/i;
const REFERENCIA_BANCARIA_REGEX = /^[A-Za-z0-9-]{4,40}$/;

/**
 * Formatea un teléfono permitiendo solo dígitos y separando código de país,
 * código de área/operadora (3 dígitos) y resto del número.
 * Ejemplo: "584143042916" -> "+58 414 3042916"
 */
export function formatearTelefono(valor: string): string {
  const digitos = valor.replace(/\D/g, "").slice(0, 15);
  if (digitos.length === 0) {
    return "";
  }
  if (digitos.length <= 2) {
    return `+${digitos}`;
  }
  if (digitos.length <= 5) {
    return `+${digitos.slice(0, 2)} ${digitos.slice(2)}`;
  }
  return `+${digitos.slice(0, 2)} ${digitos.slice(2, 5)} ${digitos.slice(5)}`;
}

/**
 * Sanitiza un monto decimal permitiendo únicamente dígitos y un punto decimal (máx. 2 decimales).
 */
export function sanitizarMontoDecimal(valor: string): string {
  const limpio = valor.replace(/,/g, ".").replace(/[^\d.]/g, "");
  const partes = limpio.split(".");
  const parteEntera = partes[0] ?? "";
  if (partes.length === 1) {
    return parteEntera;
  }
  return `${parteEntera}.${partes.slice(1).join("").slice(0, 2)}`;
}

export function validarRazonSocial(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "La razón social o nombre completo es obligatorio.";
  if (limpio.length < 3) return "Debe tener al menos 3 caracteres.";
  return null;
}

export function validarIdentificacionFiscal(valor: string): string | null {
  const limpio = valor.trim().toUpperCase();
  if (!limpio) return "La identificación fiscal (RIF o cédula) es obligatoria.";
  if (!RIF_CEDULA_REGEX.test(limpio)) {
    return "Formato inválido. Usa RIF (ej. J-00006372-9) o cédula (ej. V-12345678).";
  }
  return null;
}

export function validarEmail(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El correo electrónico es obligatorio.";
  if (!EMAIL_REGEX.test(limpio)) {
    return "Ingresa un correo electrónico válido (ej. nombre@institucion.org).";
  }
  return null;
}

export function validarTelefono(valor: string): string | null {
  const digitos = valor.replace(/\D/g, "");
  if (digitos.length === 0) return "El teléfono es obligatorio.";
  if (digitos.length < 10 || digitos.length > 15) {
    return "Debe incluir código de país, 3 dígitos de área y el número (ej. +58 414 3042916).";
  }
  return null;
}

export function validarDireccionFiscal(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "La dirección fiscal es obligatoria.";
  if (limpio.length < 5) return "Ingresa una dirección más completa (mínimo 5 caracteres).";
  return null;
}

export function validarNombreRepresentante(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El nombre del representante es obligatorio.";
  if (limpio.length < 3) return "Debe tener al menos 3 caracteres.";
  if (!NOMBRE_PERSONA_REGEX.test(limpio)) {
    return "El nombre solo debe contener letras, espacios y signos básicos.";
  }
  return null;
}

export function validarCargo(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El cargo es obligatorio.";
  if (limpio.length < 2) return "Debe tener al menos 2 caracteres.";
  return null;
}

export function validarMontoAporte(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El monto del aporte es obligatorio.";
  const numero = Number.parseFloat(limpio);
  if (!Number.isFinite(numero) || numero <= 0) {
    return "Ingresa un monto numérico mayor a 0.00 USD.";
  }
  return null;
}

export function validarPeriodoAcademico(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El período académico es obligatorio.";
  if (!PERIODO_ACADEMICO_REGEX.test(limpio)) {
    return "Usa el formato AAAA-N (ej. 2026-2 o 2026-I).";
  }
  return null;
}

export function validarFechaAporte(valor: string): string | null {
  if (!valor.trim()) return "La fecha del aporte es obligatoria.";
  return null;
}

export function validarBancoEmisor(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El banco emisor es obligatorio.";
  if (limpio.length < 3) return "Ingresa el nombre del banco (mínimo 3 caracteres).";
  return null;
}

export function validarReferenciaBancaria(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El número de referencia bancaria es obligatorio.";
  if (!REFERENCIA_BANCARIA_REGEX.test(limpio)) {
    return "Solo letras, números y guiones, sin espacios (4 a 40 caracteres, ej. TRF-2026-8849210).";
  }
  return null;
}
