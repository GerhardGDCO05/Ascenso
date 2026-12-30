"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { useSession } from "next-auth/react";
import {
  AlertTriangle,
  ArrowRight,
  FileCheck2,
  RefreshCw,
  Search,
  ShieldAlert,
} from "lucide-react";
import { AdmisionSubnav } from "@/components/admision/admision-subnav";
import {
  formatearFechaCorta,
  obtenerEstadoPostulacionMeta,
} from "@/components/postulante/postulante-formatters";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import type { EstadoPostulacionCodigo } from "@/lib/api/ms-pos/postulante.types";
import { listarPostulacionesEquipo } from "@/lib/api/ms-pos/revision-postulaciones.service";
import type {
  ListaPaginadaPostulacionesDto,
  PostulacionEquipoResumenDto,
} from "@/lib/api/ms-pos/revision-postulaciones.types";
import { consultarConvocatorias } from "@/lib/api/ms-prg/convocatorias.service";
import type { ConvocatoriaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { tieneAlgunPermiso, tieneRol } from "@/lib/auth/permissions";

const TAMANO_PAGINA = 10;

const PERMISOS_LECTURA_EQUIPO = [
  "postulaciones:leer_todas",
  "postulaciones:revisar_documentos",
] as const;

type FiltroEstado = "" | EstadoPostulacionCodigo;

const OPCIONES_ESTADO: readonly { valor: FiltroEstado; etiqueta: string }[] = [
  { valor: "", etiqueta: "Todos los estados" },
  { valor: "RECIBIDA", etiqueta: "Recibida" },
  { valor: "EN_VERIFICACION", etiqueta: "En verificación" },
  { valor: "EN_EVALUACION", etiqueta: "En evaluación" },
  { valor: "NO_ELEGIBLE", etiqueta: "No elegible" },
  { valor: "OTORGADA", etiqueta: "Otorgada" },
  { valor: "RECHAZADA", etiqueta: "Rechazada" },
  { valor: "RETIRADA", etiqueta: "Retirada" },
];

function obtenerColorBarraProgreso(item: PostulacionEquipoResumenDto): string {
  if (item.documentosPlazoVencido > 0 || item.documentosRechazados > 0) {
    return "bg-[#B45309]";
  }
  if (item.totalDocumentos > 0 && item.documentosAprobados >= item.totalDocumentos) {
    return "bg-[#10B981]";
  }
  if (item.documentosAprobados > 0) {
    return "bg-[#2563EB]";
  }
  return "bg-[#CBD5E1]";
}

export function PostulacionesBandejaView() {
  const { data: session, status: estadoSesion } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const roles = session?.user?.roles ?? [];
  const puedeVerBandeja = tieneAlgunPermiso(permisos, PERMISOS_LECTURA_EQUIPO);
  const sinAlcanceProgramas =
    estadoSesion !== "loading" &&
    !tieneRol(roles, "DIRECCION") &&
    !tieneRol(roles, "COORDINADOR_PROGRAMA");

  const [busquedaInput, setBusquedaInput] = useState("");
  const [busqueda, setBusqueda] = useState("");
  const [convocatoriaId, setConvocatoriaId] = useState("");
  const [estado, setEstado] = useState<FiltroEstado>("");
  const [pagina, setPagina] = useState(1);

  const [convocatorias, setConvocatorias] = useState<ConvocatoriaResumenDto[]>([]);
  const [avisoCatalogo, setAvisoCatalogo] = useState(false);

  const [listado, setListado] = useState<ListaPaginadaPostulacionesDto | null>(null);
  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setBusqueda(busquedaInput.trim());
      setPagina(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [busquedaInput]);

  const cargarConvocatorias = useCallback(async () => {
    try {
      const resp = await consultarConvocatorias({ pagina: 1, tamanoPagina: 100 });
      setConvocatorias(resp.items ?? []);
      setAvisoCatalogo(false);
    } catch {
      setAvisoCatalogo(true);
    }
  }, []);

  const cargarPostulaciones = useCallback(async () => {
    if (!puedeVerBandeja) {
      setCargando(false);
      return;
    }

    setCargando(true);
    setErrorCarga(null);
    try {
      const respuesta = await listarPostulacionesEquipo({
        convocatoriaId: convocatoriaId || undefined,
        estado: estado || undefined,
        busqueda: busqueda || undefined,
        pagina,
        tamanioPagina: TAMANO_PAGINA,
      });
      setListado(respuesta);
    } catch (error) {
      setErrorCarga(error);
    } finally {
      setCargando(false);
    }
  }, [busqueda, convocatoriaId, estado, pagina, puedeVerBandeja]);

  useEffect(() => {
    if (estadoSesion === "loading") return;
    if (!puedeVerBandeja) {
      setCargando(false);
      return;
    }
    void cargarConvocatorias();
  }, [cargarConvocatorias, estadoSesion, puedeVerBandeja]);

  useEffect(() => {
    if (estadoSesion === "loading") return;
    void cargarPostulaciones();
  }, [cargarPostulaciones, estadoSesion]);

  const mapaNombresConvocatorias = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const conv of convocatorias) {
      mapa.set(conv.id, conv.nombre);
    }
    return mapa;
  }, [convocatorias]);

  const hayFiltrosActivos = Boolean(busquedaInput.trim() || convocatoriaId || estado);
  const elementos = listado?.elementos ?? [];

  function limpiarFiltros() {
    setBusquedaInput("");
    setBusqueda("");
    setConvocatoriaId("");
    setEstado("");
    setPagina(1);
  }

  if (estadoSesion !== "loading" && !puedeVerBandeja) {
    return (
      <div className="space-y-6">
        <AdmisionSubnav />
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-8 text-center shadow-xs">
          <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-[#FEF2F2] text-[#DC2626]">
            <ShieldAlert className="h-6 w-6" />
          </span>
          <h1 className="mt-4 font-display text-xl font-semibold text-[#0F172A]">
            Acceso restringido
          </h1>
          <p className="mx-auto mt-1.5 max-w-md text-sm text-[#475569]">
            Tu perfil no cuenta con autorización para consultar o revisar expedientes de
            postulación. Contacta a Dirección si requieres este acceso.
          </p>
        </div>
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <AdmisionSubnav />

      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[28px]">
            Revisión de Postulaciones
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Verifica los expedientes enviados, revisa documentos y gestiona solicitudes de
            subsanación.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void cargarPostulaciones()}
          disabled={cargando}
          className="inline-flex items-center justify-center gap-1.5 self-start rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-medium text-[#475569] shadow-2xs transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-60 sm:self-auto"
        >
          <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
          Actualizar
        </button>
      </div>

      {avisoCatalogo && (
        <div className="flex flex-wrap items-center justify-between gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
          <div className="flex items-center gap-2">
            <AlertTriangle className="h-4 w-4 shrink-0 text-[#D97706]" />
            <span>
              El catálogo de convocatorias no está disponible en este momento; los filtros y
              nombres se mostrarán cuando vuelva a responder.
            </span>
          </div>
          <button
            type="button"
            onClick={() => void cargarConvocatorias()}
            className="font-semibold underline underline-offset-2 hover:text-[#78350F]"
          >
            Reintentar
          </button>
        </div>
      )}

      <ProblemAlert
        error={humanizarErrorServidor(errorCarga, mapaNombresConvocatorias)}
        ocultarMetadatosTecnicos
        onDismiss={() => setErrorCarga(null)}
      />

      {/* Barra de filtros */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="grid grid-cols-1 gap-3 lg:grid-cols-[minmax(0,1.5fr)_minmax(0,1fr)_minmax(0,0.85fr)_auto] lg:items-end">
          <div>
            <label
              htmlFor="buscar-expediente"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Buscar expediente
            </label>
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
              <input
                id="buscar-expediente"
                type="search"
                value={busquedaInput}
                onChange={(e) => setBusquedaInput(e.target.value)}
                placeholder="Buscar por código, nombre o cédula del postulante..."
                className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
              />
            </div>
          </div>

          <div>
            <label
              htmlFor="filtro-convocatoria"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Convocatoria
            </label>
            <select
              id="filtro-convocatoria"
              value={convocatoriaId}
              onChange={(e) => {
                setConvocatoriaId(e.target.value);
                setPagina(1);
              }}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
            >
              <option value="">Todas las convocatorias</option>
              {convocatorias.map((conv) => (
                <option key={conv.id} value={conv.id}>
                  {conv.nombre}
                </option>
              ))}
            </select>
          </div>

          <div>
            <label
              htmlFor="filtro-estado"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Estado
            </label>
            <select
              id="filtro-estado"
              value={estado}
              onChange={(e) => {
                setEstado(e.target.value as FiltroEstado);
                setPagina(1);
              }}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
            >
              {OPCIONES_ESTADO.map((opcion) => (
                <option key={opcion.valor || "TODOS"} value={opcion.valor}>
                  {opcion.etiqueta}
                </option>
              ))}
            </select>
          </div>

          <button
            type="button"
            onClick={limpiarFiltros}
            disabled={!hayFiltrosActivos}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:cursor-not-allowed disabled:opacity-45"
          >
            Limpiar filtros
          </button>
        </div>
      </section>

      {/* Tabla principal */}
      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        {cargando ? (
          <div className="space-y-3 p-5">
            {Array.from({ length: 5 }).map((_, idx) => (
              <Skeleton key={idx} className="h-14 w-full rounded-lg" />
            ))}
          </div>
        ) : elementos.length === 0 && Boolean(errorCarga) ? null : elementos.length === 0 ? (
          <div className="p-8">
            {!hayFiltrosActivos && sinAlcanceProgramas ? (
              <EmptyState
                icon={<ShieldAlert className="h-5 w-5 text-[#D97706]" />}
                title="Tu cuenta no tiene alcance para consultar expedientes"
                description="Para revisar postulaciones necesitas contar con un rol de Dirección o de Coordinación con programas asignados. Solicita la asignación a un administrador."
              />
            ) : (
              <EmptyState
                icon={<FileCheck2 className="h-5 w-5" />}
                title={
                  hayFiltrosActivos
                    ? "No se encontraron expedientes con esos filtros"
                    : "Aún no hay postulaciones enviadas"
                }
                description={
                  hayFiltrosActivos
                    ? "Prueba ajustando el texto de búsqueda, la convocatoria o el estado seleccionado."
                    : "Cuando los postulantes envíen sus solicitudes formales, aparecerán aquí listas para revisión documental."
                }
                action={
                  hayFiltrosActivos ? (
                    <button
                      type="button"
                      onClick={limpiarFiltros}
                      className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] shadow-2xs transition-colors hover:bg-[#F8FAFC]"
                    >
                      Limpiar filtros
                    </button>
                  ) : undefined
                }
              />
            )}
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[920px] border-collapse text-left">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                    <th className="px-5 py-3.5">Expediente</th>
                    <th className="px-4 py-3.5">Postulante</th>
                    <th className="px-4 py-3.5">Convocatoria</th>
                    <th className="px-4 py-3.5">Fecha de envío</th>
                    <th className="px-4 py-3.5">Documentos</th>
                    <th className="px-4 py-3.5">Estado</th>
                    <th className="px-5 py-3.5 text-right">Acción</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-sm">
                  {elementos.map((item) => {
                    const estadoMeta = obtenerEstadoPostulacionMeta(item.estado);
                    const nombreConvocatoria =
                      mapaNombresConvocatorias.get(item.convocatoriaId) ?? "Convocatoria asignada";
                    const porcentaje =
                      item.totalDocumentos > 0
                        ? Math.round((item.documentosAprobados / item.totalDocumentos) * 100)
                        : 0;
                    const colorBarra = obtenerColorBarraProgreso(item);

                    return (
                      <tr
                        key={item.id}
                        className="transition-colors hover:bg-[#F8FAFC]/80"
                      >
                        <td className="px-5 py-4 align-middle">
                          <span className="font-mono text-xs font-semibold text-[#0F172A]">
                            {textoVisible(item.codigoPostulacion, referenciaVisible(item.id, "Postulación"))}
                          </span>
                        </td>
                        <td className="px-4 py-4 align-middle">
                          <p className="font-semibold text-[#0F172A]">{textoVisible(item.nombrePostulante, "Postulante")}</p>
                          <p className="mt-0.5 text-xs text-[#64748B]">
                            Cédula {item.documentoIdentidad}
                          </p>
                        </td>
                        <td className="px-4 py-4 align-middle">
                          <p className="max-w-[230px] text-sm text-[#334155]">
                            {nombreConvocatoria}
                          </p>
                        </td>
                        <td className="px-4 py-4 align-middle text-xs font-medium text-[#475569] whitespace-nowrap">
                          {formatearFechaCorta(item.fechaEnvio)}
                        </td>
                        <td className="px-4 py-4 align-middle">
                          <div className="w-36 space-y-1.5">
                            <p className="text-xs font-semibold text-[#0F172A]">
                              {item.documentosAprobados} / {item.totalDocumentos} aprobados
                            </p>
                            <div className="h-1.5 w-full overflow-hidden rounded-full bg-[#E2E8F0]">
                              <div
                                className={`h-full rounded-full transition-all duration-300 ${colorBarra}`}
                                style={{ width: `${porcentaje}%` }}
                              />
                            </div>
                            {item.documentosPlazoVencido > 0 ? (
                              <span className="inline-flex items-center rounded-md border border-[#FECACA] bg-[#FEF2F2] px-2 py-0.5 text-[11px] font-semibold text-[#B91C1C]">
                                Plazo vencido
                              </span>
                            ) : item.documentosRechazados > 0 ? (
                              <span className="inline-flex items-center rounded-md border border-[#FECACA] bg-[#FEF2F2] px-2 py-0.5 text-[11px] font-semibold text-[#B91C1C]">
                                Requiere subsanación
                              </span>
                            ) : null}
                          </div>
                        </td>
                        <td className="px-4 py-4 align-middle whitespace-nowrap">
                          <Badge variant={estadoMeta.variant}>{estadoMeta.label}</Badge>
                        </td>
                        <td className="px-5 py-4 text-right align-middle whitespace-nowrap">
                          <Link
                            href={`/postulaciones/${referenciaRuta(item.id)}`}
                            className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-semibold text-[#0F172A] shadow-2xs transition-colors hover:border-[#FED7AA] hover:bg-[#FFF7ED] hover:text-[#EA580C]"
                          >
                            <span>Revisar expediente</span>
                            <ArrowRight className="h-3.5 w-3.5" />
                          </Link>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            <Pagination
              pagina={listado?.pagina ?? pagina}
              tamanoPagina={listado?.tamanioPagina ?? TAMANO_PAGINA}
              totalRegistros={listado?.totalElementos ?? 0}
              onChangePagina={(nuevaPagina) => setPagina(nuevaPagina)}
              etiquetaEntidad="postulaciones"
            />
          </>
        )}
      </section>
    </div>
  );
}
