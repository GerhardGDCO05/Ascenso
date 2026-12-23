import type { Metadata } from "next";
import { MiPerfilView } from "@/components/postulante/mi-perfil-view";

export const metadata: Metadata = {
  title: "Mi Perfil | ASCENSO",
  description:
    "Completa tus datos personales, académicos y socioeconómicos para postularte a las convocatorias abiertas.",
};

export default function MiPerfilPage() {
  return <MiPerfilView />;
}
