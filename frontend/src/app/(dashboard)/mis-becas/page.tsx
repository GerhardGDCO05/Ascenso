import type { Metadata } from "next";
import { MisBecasView } from "@/components/postulante/mis-becas-view";

export const metadata: Metadata = {
  title: "Mis Becas | ASCENSO",
  description:
    "Consulta el estado de tus becas otorgadas, condiciones de cobertura, historial propio y gestiones del becario.",
};

export default function MisBecasPage() {
  return <MisBecasView />;
}
