import { idDeRuta } from "@/lib/referencia-ruta";
import { ComitesView } from "@/components/comites/comites-view";

interface ComitesPageProps {
  searchParams: Promise<{ comiteId?: string | string[] }>;
}

export default async function ComitesPage({ searchParams }: ComitesPageProps) {
  const params = await searchParams;
  const comiteId = Array.isArray(params.comiteId) ? params.comiteId[0] : params.comiteId;
  return <ComitesView initialComiteId={idDeRuta(comiteId)} />;
}
