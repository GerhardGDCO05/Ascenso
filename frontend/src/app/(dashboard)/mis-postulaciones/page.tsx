import type { Metadata } from "next";
import { MisPostulacionesView } from "@/components/postulante/mis-postulaciones-view";

export const metadata: Metadata = {
  title: "Mis Postulaciones | ASCENSO",
  description:
    "Retoma tus borradores en curso y haz seguimiento al estado de tus postulaciones enviadas.",
};

export default function MisPostulacionesPage() {
  return <MisPostulacionesView />;
}
