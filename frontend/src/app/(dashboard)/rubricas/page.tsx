import { idDeRuta } from "@/lib/referencia-ruta";
import { RubricasView } from "@/components/rubricas/rubricas-view";

interface RubricasPageProps {
  searchParams: Promise<{ rubricaId?: string | string[] }>;
}

export default async function RubricasPage({ searchParams }: RubricasPageProps) {
  const params = await searchParams;
  const rubricaId = Array.isArray(params.rubricaId) ? params.rubricaId[0] : params.rubricaId;
  return <RubricasView initialRubricaId={idDeRuta(rubricaId)} />;
}
