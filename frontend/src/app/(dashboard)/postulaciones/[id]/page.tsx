import { idDeRuta } from "@/lib/referencia-ruta";
import { ExpedienteRevisionView } from "@/components/admision/expediente-revision-view";

export default async function ExpedienteRevisionPage({
  params,
}: {
  params: Promise<{ id: string }>;
}) {
  const { id } = await params;
  return <ExpedienteRevisionView postulacionId={idDeRuta(id)} />;
}
