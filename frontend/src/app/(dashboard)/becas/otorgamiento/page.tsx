import { BecaSectionView } from "@/components/becas/beca-section-view";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";

export default function OtorgamientoBecasPage() {
  return <BecaSectionView config={configuracionesBecas.otorgamiento} />;
}
