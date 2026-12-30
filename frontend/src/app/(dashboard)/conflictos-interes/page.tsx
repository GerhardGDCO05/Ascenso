import { idDeRuta } from "@/lib/referencia-ruta";
import { ConflictosInteresView } from "@/components/conflictos-interes/conflictos-interes-view";

interface ConflictosInteresPageProps {
  searchParams: Promise<{ convocatoriaId?: string | string[]; estadoSeguimiento?: string | string[] }>;
}

export default async function ConflictosInteresPage({ searchParams }: ConflictosInteresPageProps) {
  const params = await searchParams;
  const convocatoriaId = Array.isArray(params.convocatoriaId) ? params.convocatoriaId[0] : params.convocatoriaId;
  const estadoSeguimiento = Array.isArray(params.estadoSeguimiento)
    ? params.estadoSeguimiento[0]
    : params.estadoSeguimiento;
  return <ConflictosInteresView initialConvocatoriaId={idDeRuta(convocatoriaId)} initialEstadoSeguimiento={estadoSeguimiento} />;
}
