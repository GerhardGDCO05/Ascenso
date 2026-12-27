import { apiGet, apiPost } from "@/lib/api/client";
import type { ConsentimientoDto, OtorgarConsentimientoRequest } from "@/lib/api/ms-aud/types";

const BASE = "api/v1/consentimientos";

/** HU-33A (`RF-33`): consentimientos del becario en sesión, vigentes y revocados (`ms-aud`). */
export function listarMisConsentimientos(signal?: AbortSignal): Promise<ConsentimientoDto[]> {
  return apiGet<ConsentimientoDto[]>("aud", `${BASE}/mios`, { signal });
}

/** HU-33A (`RF-33`): otorga el consentimiento para una beca propia y un donante. */
export function otorgarConsentimiento(payload: OtorgarConsentimientoRequest): Promise<{ id: string }> {
  return apiPost<{ id: string }>("aud", BASE, payload);
}

/** HU-33A (`RF-33`): revoca un consentimiento propio; deja de aparecer en reportes futuros. */
export function revocarConsentimiento(consentimientoId: string): Promise<void> {
  return apiPost<void>("aud", `${BASE}/${encodeURIComponent(consentimientoId)}/revocacion`);
}
