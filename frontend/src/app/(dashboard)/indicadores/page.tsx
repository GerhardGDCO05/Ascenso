import { idDeRuta } from "@/lib/referencia-ruta";
import { IndicadoresView } from "@/components/indicadores/indicadores-view";

interface IndicadoresPageProps {
  searchParams: Promise<{ periodoAcademicoId?: string | string[]; programaBecaId?: string | string[]; moneda?: string | string[] }>;
}

export default async function IndicadoresPage({ searchParams }: IndicadoresPageProps) {
  const params = await searchParams;
  const periodo = Array.isArray(params.periodoAcademicoId) ? params.periodoAcademicoId[0] : params.periodoAcademicoId;
  const programa = Array.isArray(params.programaBecaId) ? params.programaBecaId[0] : params.programaBecaId;
  const moneda = Array.isArray(params.moneda) ? params.moneda[0] : params.moneda;
  return <IndicadoresView initialPeriodoAcademicoId={idDeRuta(periodo)} initialProgramaBecaId={idDeRuta(programa)} initialMoneda={moneda} />;
}
