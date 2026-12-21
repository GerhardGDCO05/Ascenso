import { BecaSectionView } from "@/components/becas/beca-section-view";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";

export default function DesembolsosBecasPage() {
  return <BecaSectionView config={configuracionesBecas.desembolsos} />;
}
