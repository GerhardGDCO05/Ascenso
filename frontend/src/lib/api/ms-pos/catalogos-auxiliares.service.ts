import { apiGet } from "@/lib/api/client";
import type {
  ConvocatoriaAuxiliarOption,
  ProgramaAuxiliarOption,
} from "@/lib/api/ms-pos/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { PaginadoResponse } from "@/lib/api/ms-prg/types";

interface ConvocatoriaResumenPrgDto {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
  estado: string;
}

interface ConvocatoriaAbiertaPosDto {
  id: string;
  programaBecaId: string;
  codigo: string;
  nombre: string;
}

/**
 * Carga auxiliar best-effort de Programas de Beca desde `ms-prg`.
 * Ante cualquier error (`403`, `503` o red), devuelve lista vacía para no bloquear la entrada manual de UUID.
 */
export async function cargarProgramasAuxiliares(): Promise<ProgramaAuxiliarOption[]> {
  try {
    const respuesta = await consultarProgramas({ pagina: 1, tamanoPagina: 100 });
    return respuesta.items.map((programa) => ({
      id: programa.id,
      codigo: programa.codigo,
      nombre: programa.nombre,
      estado: programa.estado,
    }));
  } catch {
    return [];
  }
}

/**
 * Carga auxiliar best-effort de Convocatorias combinando `ms-prg` (si el rol cuenta con `convocatorias:leer`)
 * y el respaldo `GET /api/v1/convocatorias/abiertas` de `ms-postulaciones`.
 * Degrada silenciosamente ante `403`/`503` para no bloquear nunca la entrada manual de UUID.
 */
export async function cargarConvocatoriasAuxiliares(
  programaBecaId?: string,
): Promise<ConvocatoriaAuxiliarOption[]> {
  const filtroPrograma = programaBecaId?.trim() || undefined;

  const [resPrg, resPos] = await Promise.allSettled([
    apiGet<PaginadoResponse<ConvocatoriaResumenPrgDto>>("prg", "api/v1/convocatorias", {
      query: {
        pagina: 1,
        tamanoPagina: 100,
        programaBecaId: filtroPrograma,
      },
    }),
    apiGet<ConvocatoriaAbiertaPosDto[]>("postulaciones", "api/v1/convocatorias/abiertas"),
  ]);

  const mapa = new Map<string, ConvocatoriaAuxiliarOption>();

  if (resPrg.status === "fulfilled" && Array.isArray(resPrg.value?.items)) {
    for (const item of resPrg.value.items) {
      mapa.set(item.id, {
        id: item.id,
        programaBecaId: item.programaBecaId,
        codigo: item.codigo,
        nombre: item.nombre,
        estado: item.estado,
        origen: "ms-prg",
      });
    }
  }

  if (resPos.status === "fulfilled" && Array.isArray(resPos.value)) {
    for (const item of resPos.value) {
      if (filtroPrograma && item.programaBecaId !== filtroPrograma) {
        continue;
      }
      if (!mapa.has(item.id)) {
        mapa.set(item.id, {
          id: item.id,
          programaBecaId: item.programaBecaId,
          codigo: item.codigo,
          nombre: item.nombre,
          estado: "ABIERTA",
          origen: "ms-pos",
        });
      }
    }
  }

  return Array.from(mapa.values());
}
