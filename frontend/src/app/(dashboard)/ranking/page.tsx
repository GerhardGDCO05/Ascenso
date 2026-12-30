import { idDeRuta } from "@/lib/referencia-ruta";
import { RankingView } from "@/components/ranking/ranking-view";

interface RankingPageProps {
  searchParams: Promise<{ programaId?: string | string[]; convocatoriaId?: string | string[]; tab?: string | string[] }>;
}

export default async function RankingPage({ searchParams }: RankingPageProps) {
  const params = await searchParams;
  const programaId = Array.isArray(params.programaId) ? params.programaId[0] : params.programaId;
  const convocatoriaId = Array.isArray(params.convocatoriaId) ? params.convocatoriaId[0] : params.convocatoriaId;
  const tab = Array.isArray(params.tab) ? params.tab[0] : params.tab;
  return <RankingView initialProgramaId={idDeRuta(programaId)} initialConvocatoriaId={idDeRuta(convocatoriaId)} initialTab={tab} />;
}
