import { idDeRuta } from "@/lib/referencia-ruta";
import type { Metadata } from "next";
import { DetallePostulacionRouter } from "@/components/postulante/detalle-postulacion-router";

export const metadata: Metadata = {
  title: "Postulación | ASCENSO",
  description:
    "Carga tus documentos requeridos, revisa tu verificación de elegibilidad y gestiona tu postulación.",
};

interface DetallePostulacionPageProps {
  params: Promise<{ id: string }>;
  searchParams: Promise<{ origen?: string }>;
}

export default async function DetallePostulacionPage({
  params,
  searchParams,
}: DetallePostulacionPageProps) {
  const { id } = await params;
  const { origen } = await searchParams;
  return <DetallePostulacionRouter id={idDeRuta(id)} origen={origen} />;
}
