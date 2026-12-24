import type { Metadata } from "next";
import { ConvocatoriasAbiertasView } from "@/components/postulante/convocatorias-abiertas-view";

export const metadata: Metadata = {
  title: "Convocatorias Abiertas | ASCENSO",
  description:
    "Explora las convocatorias de becas disponibles, revisa los requisitos y comienza tu postulación.",
};

export default function ConvocatoriasAbiertasPage() {
  return <ConvocatoriasAbiertasView />;
}
