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

/**
 * Calcula la huella SHA-256 en hexadecimal en mayúsculas que exige la revocación
 * definitiva de una beca (`{becaId sin guiones en minúsculas}|{justificacion}`).
 */
export async function calcularHuellaRevocacionBeca(
  becaId: string,
  justificacion: string,
): Promise<string> {
  if (typeof crypto === "undefined" || !crypto.subtle) {
    throw new Error(
      "El navegador no permite calcular la huella de verificación en este contexto. Usa una conexión segura.",
    );
  }

  const normalizado = `${becaId.replace(/-/g, "").toLowerCase()}|${justificacion.trim()}`;
  const bytes = new TextEncoder().encode(normalizado);
  const digest = await crypto.subtle.digest("SHA-256", bytes);

  return Array.from(new Uint8Array(digest))
    .map((byte) => byte.toString(16).padStart(2, "0"))
    .join("")
    .toUpperCase();
}
