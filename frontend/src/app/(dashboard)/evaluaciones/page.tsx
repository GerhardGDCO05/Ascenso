import { idDeRuta } from "@/lib/referencia-ruta";
import { EvaluacionesView } from "@/components/evaluaciones/evaluaciones-view";

interface EvaluacionesPageProps {
  searchParams: Promise<{ asignacionId?: string | string[]; postulacionId?: string | string[] }>;
}

export default async function EvaluacionesPage({ searchParams }: EvaluacionesPageProps) {
  const params = await searchParams;
  const asignacionId = Array.isArray(params.asignacionId) ? params.asignacionId[0] : params.asignacionId;
  const postulacionId = Array.isArray(params.postulacionId) ? params.postulacionId[0] : params.postulacionId;
  return <EvaluacionesView initialAsignacionId={idDeRuta(asignacionId)} initialPostulacionId={idDeRuta(postulacionId)} />;
}
