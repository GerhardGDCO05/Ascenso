import { idDeRuta } from "@/lib/referencia-ruta";
import { HistorialBecarioDetalleView } from "@/components/becas/historial-becario-detalle-view";

export default async function HistorialBecarioDetallePage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  return <HistorialBecarioDetalleView postulanteId={idDeRuta(id)} />;
}
