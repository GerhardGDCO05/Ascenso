import { idDeRuta } from "@/lib/referencia-ruta";
import { RecordatoriosView } from "@/components/administracion/recordatorios-view";

interface RecordatoriosPageProps {
  searchParams: Promise<{ programaId?: string | string[]; tipoPlazo?: string | string[] }>;
}

function primerValor(valor?: string | string[]): string | undefined {
  return Array.isArray(valor) ? valor[0] : valor;
}

export default async function RecordatoriosPage({ searchParams }: RecordatoriosPageProps) {
  const params = await searchParams;
  return (
    <RecordatoriosView
      initialProgramaId={idDeRuta(primerValor(params.programaId)?.trim() || "")}
      initialTipoPlazo={primerValor(params.tipoPlazo)?.trim()}
    />
  );
}
