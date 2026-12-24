import { apiGet } from "@/lib/api/client";
import type {
  ConvocatoriaAbiertaDto,
  ConvocatoriaPublicaDto,
} from "@/lib/api/ms-pos/postulante.types";

const BASE = "api/v1/convocatorias";

export function consultarConvocatoriasAbiertas(): Promise<ConvocatoriaAbiertaDto[]> {
  return apiGet<ConvocatoriaAbiertaDto[]>("postulaciones", `${BASE}/abiertas`);
}

export function obtenerConvocatoriaPublica(
  convocatoriaId: string,
): Promise<ConvocatoriaPublicaDto> {
  return apiGet<ConvocatoriaPublicaDto>(
    "postulaciones",
    `${BASE}/${encodeURIComponent(convocatoriaId)}`,
  );
}
