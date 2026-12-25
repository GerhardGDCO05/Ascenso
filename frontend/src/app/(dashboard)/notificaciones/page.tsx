import { NotificacionesView } from "@/components/notificaciones/notificaciones-view";

interface NotificacionesPageProps {
  searchParams: Promise<{ soloNoLeidas?: string | string[]; pagina?: string | string[] }>;
}

export default async function NotificacionesPage({ searchParams }: NotificacionesPageProps) {
  const params = await searchParams;
  const soloRaw = Array.isArray(params.soloNoLeidas) ? params.soloNoLeidas[0] : params.soloNoLeidas;
  const paginaRaw = Array.isArray(params.pagina) ? params.pagina[0] : params.pagina;
  const paginaNum = Number.parseInt(paginaRaw ?? "1", 10);
  const initialPagina = Number.isFinite(paginaNum) && paginaNum >= 1 ? paginaNum : 1;
  return <NotificacionesView initialSoloNoLeidas={soloRaw === "true"} initialPagina={initialPagina} />;
}
