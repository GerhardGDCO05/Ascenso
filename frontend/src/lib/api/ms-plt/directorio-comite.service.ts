import { apiPost } from "@/lib/api/client";

export interface PersonaComite {
  subjectId: string;
  nombre: string;
  usuario: string;
  correo: string | null;
  esEvaluador: boolean;
}

export function consultarDirectorioComite(programaId: string, signal: AbortSignal, documento?: string) {
  return apiPost<PersonaComite[]>("plt", "api/v1/directorio-comite/consultar",
    { programaId, documento }, { signal });
}
