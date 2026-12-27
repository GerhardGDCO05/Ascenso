import { apiPost } from "@/lib/api/client";

export interface SolicitarOtpRequest {
  operacion: string;
  recursoTipo: string;
  recursoId: string;
  huellaPayload: string;
}

export interface SolicitarOtpResponse {
  autorizacionOtpId: string;
  fechaExpiracionUtc: string;
}

/**
 * Solicita una autorización OTP transaccional para una operación crítica.
 */
export function solicitarAutorizacionOtp(
  request: SolicitarOtpRequest,
): Promise<SolicitarOtpResponse> {
  return apiPost<SolicitarOtpResponse>("plt", "api/v1/otp/solicitar", request);
}

async function calcularSha256HexMayusculas(entrada: string): Promise<string> {
  if (typeof crypto === "undefined" || !crypto.subtle) {
    throw new Error(
      "El navegador no permite calcular la huella de verificación en este contexto. Usa una conexión segura.",
    );
  }

  const bytes = new TextEncoder().encode(entrada);
  const digest = await crypto.subtle.digest("SHA-256", bytes);

  return Array.from(new Uint8Array(digest))
    .map((byte) => byte.toString(16).padStart(2, "0"))
    .join("")
    .toUpperCase();
}

/**
 * Calcula la huella SHA-256 en hexadecimal en mayúsculas que exige la revocación
 * definitiva de una beca (`{becaId sin guiones en minúsculas}|{justificacion}`).
 */
export function calcularHuellaRevocacionBeca(
  becaId: string,
  justificacion: string,
): Promise<string> {
  const normalizado = `${becaId.replace(/-/g, "").toLowerCase()}|${justificacion.trim()}`;
  return calcularSha256HexMayusculas(normalizado);
}

/**
 * Calcula la huella SHA-256 en hexadecimal en mayúsculas para modificar datos
 * de pago del becario (`{nombreBanco}|{codigoBanco}|{tipoCuenta}|{numeroCuenta}|{documentoTitular}`).
 */
export function calcularHuellaDatosPago(
  nombreBanco: string,
  codigoBanco: string,
  tipoCuenta: string,
  numeroCuenta: string,
  documentoTitular: string,
): Promise<string> {
  const normalizado = `${nombreBanco}|${codigoBanco}|${tipoCuenta}|${numeroCuenta}|${documentoTitular}`;
  return calcularSha256HexMayusculas(normalizado);
}

/**
 * Calcula la huella SHA-256 en hexadecimal en mayúsculas para confirmar un
 * desembolso (`{desembolsoId sin guiones}|{montoEjecutado con 2 decimales}|{referenciaBancaria}`).
 */
export function calcularHuellaConfirmacionDesembolso(
  desembolsoId: string,
  montoEjecutado: number,
  referenciaBancaria: string,
): Promise<string> {
  const normalizado = `${desembolsoId.replace(/-/g, "").toLowerCase()}|${montoEjecutado.toFixed(2)}|${referenciaBancaria}`;
  return calcularSha256HexMayusculas(normalizado);
}
