import type { Metadata } from "next";
import { MisOfertasView } from "@/components/postulante/mis-ofertas-view";

export const metadata: Metadata = {
  title: "Mis Ofertas | ASCENSO",
  description:
    "Consulta tus ofertas de beca recibidas, revisa sus condiciones y responde dentro del plazo vigente.",
};

export default function MisOfertasPage() {
  return <MisOfertasView />;
}
