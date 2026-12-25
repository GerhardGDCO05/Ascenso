import { RecordatoriosView } from "@/components/administracion/recordatorios-view";

interface RecordatoriosPageProps {
  searchParams: Promise<{ programaId?: string | string[] }>;
}

export default async function RecordatoriosPage({ searchParams }: RecordatoriosPageProps) {
  const params = await searchParams;
  const programaRaw = Array.isArray(params.programaId) ? params.programaId[0] : params.programaId;
  return <RecordatoriosView initialProgramaId={programaRaw?.trim() || ""} />;
}
