import {
  validarEmail,
  validarIdentificacionFiscal,
  validarPeriodoAcademico,
  validarTelefono,
} from "@/lib/validation/donantes-form";

const CODIGO_ALFANUM_REGEX = /^[A-Z0-9-]{2,20}$/;
const NUMERO_CONVENIO_REGEX = /^[A-Za-z0-9-]{3,40}$/;
const NOMBRE_ENLACE_REGEX = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü.\s'-]+$/;

export { validarEmail, validarIdentificacionFiscal, validarPeriodoAcademico, validarTelefono };

export function validarCodigoInstitucional(valor: string): string | null {
  const limpio = valor.trim().toUpperCase();
  if (!limpio) return "El código institucional es obligatorio.";
  if (!CODIGO_ALFANUM_REGEX.test(limpio)) {
    return "Usa solo letras, números y guiones (2 a 20 caracteres, ej. UCAB).";
  }
  return null;
}

export function validarNombreUniversidad(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El nombre de la universidad es obligatorio.";
  if (limpio.length < 3) return "Debe tener al menos 3 caracteres.";
  return null;
}

export function validarDireccionUniversidad(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "La dirección es obligatoria.";
  if (limpio.length < 5) return "Ingresa una dirección más completa (mínimo 5 caracteres).";
  return null;
}

export function validarNombreEnlace(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El nombre del contacto de enlace es obligatorio.";
  if (limpio.length < 3) return "Debe tener al menos 3 caracteres.";
  if (!NOMBRE_ENLACE_REGEX.test(limpio)) {
    return "Solo letras, espacios y signos básicos.";
  }
  return null;
}

export function validarBancoCuenta(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El banco es obligatorio.";
  if (limpio.length < 3) return "Debe tener al menos 3 caracteres.";
  return null;
}

export function validarNumeroCuenta(valor: string): string | null {
  const digitos = valor.replace(/\D/g, "");
  if (!digitos) return "El número de cuenta es obligatorio.";
  if (digitos.length < 10 || digitos.length > 24) {
    return "Ingresa un número de cuenta válido (10 a 24 dígitos).";
  }
  return null;
}

export function validarNumeroConvenio(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El número de convenio es obligatorio.";
  if (!NUMERO_CONVENIO_REGEX.test(limpio)) {
    return "Solo letras, números y guiones, sin espacios (ej. CONV-2026-01).";
  }
  return null;
}

export function validarFechaObligatoria(valor: string, etiqueta: string): string | null {
  if (!valor.trim()) return `La ${etiqueta} es obligatoria.`;
  return null;
}

export function validarFechaFinConvenio(fechaInicio: string, fechaFin: string): string | null {
  if (!fechaFin.trim()) return "La fecha de fin es obligatoria.";
  if (fechaInicio && fechaFin <= fechaInicio) {
    return "La fecha de fin debe ser posterior a la fecha de inicio.";
  }
  return null;
}

export function validarTerminosConvenio(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El resumen de términos es obligatorio.";
  if (limpio.length < 10) return "Describe los términos con al menos 10 caracteres.";
  return null;
}

export function validarCodigoCarrera(valor: string): string | null {
  const limpio = valor.trim().toUpperCase();
  if (!limpio) return "El código de carrera es obligatorio.";
  if (!CODIGO_ALFANUM_REGEX.test(limpio)) {
    return "Solo letras, números y guiones (2 a 20 caracteres, ej. ING-INF).";
  }
  return null;
}

export function validarNombreCarrera(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "El nombre de la carrera es obligatorio.";
  if (limpio.length < 3) return "Debe tener al menos 3 caracteres.";
  return null;
}

export function validarDuracionSemestres(valor: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return "La duración es obligatoria.";
  const num = Number.parseInt(limpio, 10);
  if (!Number.isInteger(num) || num < 1 || num > 20) {
    return "Ingresa un número entero entre 1 y 20 semestres.";
  }
  return null;
}
