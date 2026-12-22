import { BecaSectionView } from "@/components/becas/beca-section-view";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";

export default function ReportesBecasPage() {
  return <BecaSectionView config={configuracionesBecas.reportes} />;
}
