"use client";

import { textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useRef, useState } from "react";
import Link from "next/link";
import {
  ArrowRight,
  Bell,
  BellRing,
  Check,
  CheckCircle2,
  Clock,
  Inbox,
  Mail,
  RefreshCw,
  ShieldAlert,
} from "lucide-react";
import {
  debeMostrarBadgeEntidad,
  esErrorSegundoFactorRequerido,
  formatearFechaHoraCaracas,
  limpiarMensajeNotificacion,
  notificarActualizacionNotificaciones,
  obtenerEtiquetaEntidadTipo,
  obtenerMetaEstadoEnvio,
  obtenerMetaPrioridad,
  obtenerMetaTipoHito,
  resolverDestinoNotificacion,
} from "@/components/notificaciones/notificaciones-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  TAMANO_PAGINA_NOTIFICACIONES_DEFECTO,
  contarMisNotificacionesNoLeidas,
  listarMisNotificaciones,
  marcarNotificacionLeida,
} from "@/lib/api/ms-plt/notificaciones.service";
import type { ListaPaginadaPltDto, NotificacionDto } from "@/lib/api/ms-plt/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const MAPA_NOMBRES_VACIO = new Map<string, string>();

export interface NotificacionesViewProps {
  initialSoloNoLeidas?: boolean;
  initialPagina?: number;
}

function construirUrlNotificaciones(soloNoLeidas: boolean, pagina: number): string {
  const params = new URLSearchParams();
  if (soloNoLeidas) {
    params.set("soloNoLeidas", "true");
  }
  if (pagina > 1) {
    params.set("pagina", String(pagina));
  }
  const qs = params.toString();
  return qs ? `/notificaciones?${qs}` : "/notificaciones";
}

export function NotificacionesView({
  initialSoloNoLeidas = false,
  initialPagina = 1,
}: NotificacionesViewProps) {
  const [soloNoLeidas, setSoloNoLeidas] = useState(initialSoloNoLeidas);
  const [pagina, setPagina] = useState(Math.max(1, initialPagina));
  const [datos, setDatos] = useState<ListaPaginadaPltDto<NotificacionDto> | null>(null);
  const [totalNoLeidas, setTotalNoLeidas] = useState<number | null>(null);
  const [totalGeneral, setTotalGeneral] = useState<number | null>(null);
  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [requiereSegundoFactor, setRequiereSegundoFactor] = useState(false);
  const [marcandoIds, setMarcandoIds] = useState<Record<string, boolean>>({});
  const secuenciaCargaRef = useRef(0);

  useEffect(() => {
    if (typeof window === "undefined") {
      return;
    }

    const nuevaUrl = construirUrlNotificaciones(soloNoLeidas, pagina);
    if (`${window.location.pathname}${window.location.search}` !== nuevaUrl) {
      window.history.replaceState(null, "", nuevaUrl);
    }
  }, [soloNoLeidas, pagina]);

  const cargarBandeja = useCallback(
    async (
      filtroSoloNoLeidas: boolean,
      paginaSolicitada: number,
      signal?: AbortSignal,
    ) => {
      const secuencia = ++secuenciaCargaRef.current;
      setCargando(true);
      setErrorCarga(null);

      try {
        if (filtroSoloNoLeidas) {
          const [listaNoLeidas, resumenGeneral] = await Promise.all([
            listarMisNotificaciones({
              soloNoLeidas: true,
              pagina: paginaSolicitada,
              tamanoPagina: TAMANO_PAGINA_NOTIFICACIONES_DEFECTO,
              signal,
            }),
            listarMisNotificaciones({
              soloNoLeidas: false,
              pagina: 1,
              tamanoPagina: 1,
              signal,
            }),
          ]);

          if (secuencia !== secuenciaCargaRef.current || signal?.aborted) {
            return;
          }

          if (
            listaNoLeidas.elementos.length === 0 &&
            paginaSolicitada > 1 &&
            listaNoLeidas.totalPaginas > 0
          ) {
            setPagina(listaNoLeidas.totalPaginas);
            return;
          }

          setRequiereSegundoFactor(false);
          setDatos(listaNoLeidas);
          setTotalNoLeidas(listaNoLeidas.totalRegistros);
          setTotalGeneral(resumenGeneral.totalRegistros);
        } else {
          const [listaTodas, conteoPendientes] = await Promise.all([
            listarMisNotificaciones({
              soloNoLeidas: false,
              pagina: paginaSolicitada,
              tamanoPagina: TAMANO_PAGINA_NOTIFICACIONES_DEFECTO,
              signal,
            }),
            contarMisNotificacionesNoLeidas(signal),
          ]);

          if (secuencia !== secuenciaCargaRef.current || signal?.aborted) {
            return;
          }

          if (
            listaTodas.elementos.length === 0 &&
            paginaSolicitada > 1 &&
            listaTodas.totalPaginas > 0
          ) {
            setPagina(listaTodas.totalPaginas);
            return;
          }

          setRequiereSegundoFactor(false);
          setDatos(listaTodas);
          setTotalNoLeidas(conteoPendientes);
          setTotalGeneral(listaTodas.totalRegistros);
        }
      } catch (error) {
        if (secuencia !== secuenciaCargaRef.current || signal?.aborted) {
          return;
        }

        if (esErrorSegundoFactorRequerido(error)) {
          setRequiereSegundoFactor(true);
          setErrorCarga(null);
          setDatos(null);
          setTotalNoLeidas(null);
          setTotalGeneral(null);
          return;
        }

        setRequiereSegundoFactor(false);
        setErrorCarga(humanizarErrorServidor(error, MAPA_NOMBRES_VACIO));
      } finally {
        if (secuencia === secuenciaCargaRef.current && !signal?.aborted) {
          setCargando(false);
        }
      }
    },
    [],
  );

  useEffect(() => {
    const controller = new AbortController();
    void cargarBandeja(soloNoLeidas, pagina, controller.signal);
    return () => {
      controller.abort();
    };
  }, [soloNoLeidas, pagina, cargarBandeja]);

  function manejarCambioFiltro(nuevoSoloNoLeidas: boolean) {
    if (nuevoSoloNoLeidas === soloNoLeidas) {
      return;
    }
    setErrorAccion(null);
    setSoloNoLeidas(nuevoSoloNoLeidas);
    setPagina(1);
  }

  function manejarCambioPagina(nuevaPagina: number) {
    setErrorAccion(null);
    setPagina(Math.max(1, nuevaPagina));
  }

  function manejarRecargar() {
    setErrorAccion(null);
    notificarActualizacionNotificaciones();
    void cargarBandeja(soloNoLeidas, pagina);
  }

  function manejarAbrirDestino(notificacion: NotificacionDto) {
    if (notificacion.leida || marcandoIds[notificacion.id]) {
      return;
    }

    void marcarNotificacionLeida(notificacion.id)
      .then(() => {
        notificarActualizacionNotificaciones();
      })
      .catch(() => {
        // No bloquear la navegación si falla el marcado en segundo plano.
      });
  }

  async function manejarMarcarComoLeida(notificacion: NotificacionDto) {
    if (notificacion.leida || marcandoIds[notificacion.id]) {
      return;
    }

    setErrorAccion(null);
    setMarcandoIds((prev) => ({ ...prev, [notificacion.id]: true }));

    try {
      await marcarNotificacionLeida(notificacion.id);
      notificarActualizacionNotificaciones();

      setTotalNoLeidas((prev) => (prev !== null ? Math.max(0, prev - 1) : 0));

      if (!datos) {
        return;
      }

      if (soloNoLeidas) {
        const restantes = datos.elementos.filter((item) => item.id !== notificacion.id);
        const nuevoTotal = Math.max(0, datos.totalRegistros - 1);

        if (restantes.length === 0 && pagina > 1) {
          setPagina(pagina - 1);
          return;
        }

        if (nuevoTotal > restantes.length) {
          void cargarBandeja(true, pagina);
          return;
        }

        const nuevasPaginas =
          nuevoTotal === 0
            ? 0
            : Math.ceil(nuevoTotal / Math.max(1, datos.tamanoPagina));

        setDatos({
          ...datos,
          elementos: restantes,
          totalRegistros: nuevoTotal,
          totalPaginas: nuevasPaginas,
        });
      } else {
        const ahoraIso = new Date().toISOString();
        setDatos({
          ...datos,
          elementos: datos.elementos.map((item) =>
            item.id === notificacion.id
              ? { ...item, leida: true, fechaLectura: item.fechaLectura ?? ahoraIso }
              : item,
          ),
        });
      }
    } catch (error) {
      if (esErrorSegundoFactorRequerido(error)) {
        setRequiereSegundoFactor(true);
        setDatos(null);
        setTotalNoLeidas(null);
        setTotalGeneral(null);
        return;
      }

      setErrorAccion(humanizarErrorServidor(error, MAPA_NOMBRES_VACIO));
    } finally {
      setMarcandoIds((prev) => {
        const siguiente = { ...prev };
        delete siguiente[notificacion.id];
        return siguiente;
      });
    }
  }

  const falloCargaInicial = !cargando && !requiereSegundoFactor && errorCarga !== null && datos === null;
  const mostrarContenido = !requiereSegundoFactor && !falloCargaInicial;

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            Comunicaciones
          </span>
          <h1 className="mt-1 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Bandeja de Notificaciones
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Consulta los avisos de tu proceso: hitos de postulaciones y becas, recordatorios antes de
            cada vencimiento, asignaciones del comité y novedades de seguimiento académico.
          </p>
        </div>

        {!requiereSegundoFactor && (
          <button
            type="button"
            onClick={manejarRecargar}
            disabled={cargando}
            className="inline-flex items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2.5 text-sm font-semibold text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <RefreshCw className={`h-4 w-4 text-[#475569] ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>
        )}
      </div>

      {requiereSegundoFactor && (
        <div
          role="alert"
          className="rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-6 text-[#92400E] shadow-xs"
        >
          <div className="flex items-start gap-3.5">
            <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-white text-[#D97706] shadow-2xs">
              <ShieldAlert className="h-5 w-5" />
            </span>
            <div className="space-y-1.5">
              <h2 className="font-display text-base font-semibold text-[#78350F]">
                Verificación en dos pasos requerida
              </h2>
              <p className="text-sm leading-relaxed text-[#92400E]">
                Tu sesión actual no cuenta con una verificación en dos pasos activa. Para consultar
                y gestionar tu bandeja de notificaciones, inicia sesión nuevamente completando la
                verificación en dos pasos de tu cuenta institucional.
              </p>
            </div>
          </div>
        </div>
      )}

      {falloCargaInicial && (
        <div className="space-y-3">
          <ProblemAlert error={errorCarga} ocultarMetadatosTecnicos />
          <div>
            <button
              type="button"
              onClick={manejarRecargar}
              className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C]"
            >
              <RefreshCw className="h-4 w-4" />
              Reintentar
            </button>
          </div>
        </div>
      )}

      {mostrarContenido && (
        <>
          {cargando && datos === null ? (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <Skeleton className="h-28 rounded-xl" />
              <Skeleton className="h-28 rounded-xl" />
            </div>
          ) : datos !== null ? (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <KpiCard
                label="No leídas"
                value={String(totalNoLeidas ?? 0)}
                unit={totalNoLeidas === 1 ? "pendiente" : "pendientes"}
                accentColor="orange"
                icon={
                  <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                    <BellRing className="h-4 w-4" />
                  </span>
                }
                footer={
                  <span className="text-[#64748B]">
                    {totalNoLeidas === 0
                      ? "Todas tus notificaciones están revisadas"
                      : "Avisos pendientes por revisar"}
                  </span>
                }
              />
              <KpiCard
                label="Total en bandeja"
                value={String(totalGeneral ?? datos.totalRegistros)}
                unit={(totalGeneral ?? datos.totalRegistros) === 1 ? "notificación" : "notificaciones"}
                accentColor="slate"
                icon={
                  <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#F1F5F9] text-[#475569]">
                    <Inbox className="h-4 w-4" />
                  </span>
                }
                footer={
                  <span className="text-[#64748B]">
                    Historial completo de comunicaciones recibidas
                  </span>
                }
              />
            </div>
          ) : null}

          {errorCarga !== null && datos !== null && (
            <ProblemAlert
              error={errorCarga}
              onDismiss={() => setErrorCarga(null)}
              ocultarMetadatosTecnicos
            />
          )}

          {errorAccion !== null && (
            <div className="space-y-2">
              <ProblemAlert
                error={errorAccion}
                onDismiss={() => setErrorAccion(null)}
                ocultarMetadatosTecnicos
              />
              <div>
                <button
                  type="button"
                  onClick={manejarRecargar}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                >
                  <RefreshCw className="h-3.5 w-3.5 text-[#475569]" />
                  Actualizar bandeja
                </button>
              </div>
            </div>
          )}

          <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
              <div
                role="group"
                aria-label="Filtrar notificaciones por estado de lectura"
                className="inline-flex w-fit items-center gap-1 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-1"
              >
                <button
                  type="button"
                  onClick={() => manejarCambioFiltro(false)}
                  aria-pressed={!soloNoLeidas}
                  className={`rounded-md px-3.5 py-1.5 text-xs transition-colors ${
                    !soloNoLeidas
                      ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C] shadow-2xs"
                      : "border border-transparent font-medium text-[#475569] hover:text-[#0F172A]"
                  }`}
                >
                  Todas
                  {totalGeneral !== null && (
                    <span className="ml-1.5 tabular-nums text-[11px] opacity-80">
                      ({totalGeneral})
                    </span>
                  )}
                </button>
                <button
                  type="button"
                  onClick={() => manejarCambioFiltro(true)}
                  aria-pressed={soloNoLeidas}
                  className={`rounded-md px-3.5 py-1.5 text-xs transition-colors ${
                    soloNoLeidas
                      ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C] shadow-2xs"
                      : "border border-transparent font-medium text-[#475569] hover:text-[#0F172A]"
                  }`}
                >
                  No leídas
                  {totalNoLeidas !== null && (
                    <span className="ml-1.5 tabular-nums text-[11px] opacity-80">
                      ({totalNoLeidas})
                    </span>
                  )}
                </button>
              </div>

              {datos !== null && (
                <p
                  className="inline-flex items-center gap-1.5 text-xs text-[#64748B]"
                  aria-live="polite"
                >
                  {cargando ? (
                    <>
                      <RefreshCw className="h-3.5 w-3.5 animate-spin text-[#EA580C]" />
                      <span className="font-medium text-[#EA580C]">Actualizando...</span>
                    </>
                  ) : soloNoLeidas ? (
                    "Mostrando únicamente notificaciones sin leer"
                  ) : (
                    "Ordenadas desde la más reciente"
                  )}
                </p>
              )}
            </div>

            {cargando && datos === null ? (
              <div className="space-y-3 p-5">
                <Skeleton className="h-28 rounded-xl" />
                <Skeleton className="h-28 rounded-xl" />
                <Skeleton className="h-28 rounded-xl" />
              </div>
            ) : datos !== null && datos.elementos.length === 0 ? (
              <div
                aria-busy={cargando}
                className={`p-6 transition-opacity ${
                  cargando ? "pointer-events-none opacity-60" : ""
                }`}
              >
                <EmptyState
                  icon={
                    soloNoLeidas ? (
                      <CheckCircle2 className="h-5 w-5 text-[#10B981]" />
                    ) : (
                      <Bell className="h-5 w-5" />
                    )
                  }
                  title={
                    soloNoLeidas
                      ? "No tienes notificaciones sin leer"
                      : "No hay notificaciones en tu bandeja"
                  }
                  description={
                    soloNoLeidas
                      ? "Has revisado todos los avisos pendientes. Puedes cambiar a la vista Todas para consultar tu historial."
                      : "Cuando ocurra un hito en tus postulaciones o becas, se acerque un vencimiento o recibas una asignación, el aviso aparecerá aquí."
                  }
                  action={
                    soloNoLeidas ? (
                      <button
                        type="button"
                        onClick={() => manejarCambioFiltro(false)}
                        className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                      >
                        Ver todas las notificaciones
                      </button>
                    ) : undefined
                  }
                />
              </div>
            ) : datos !== null ? (
              <div
                aria-busy={cargando}
                className={`transition-opacity ${
                  cargando ? "pointer-events-none opacity-60" : ""
                }`}
              >
                <ul className="divide-y divide-[#E2E8F0]" aria-label="Listado de notificaciones">
                  {datos.elementos.map((notificacion) => {
                    const metaHito = obtenerMetaTipoHito(notificacion.tipoHito);
                    const metaPrioridad = obtenerMetaPrioridad(notificacion.prioridad);
                    const metaCorreo = obtenerMetaEstadoEnvio(notificacion.estadoEnvio);
                    const etiquetaEntidad = obtenerEtiquetaEntidadTipo(notificacion.entidadTipo);
                    const mostrarBadgeEntidad = debeMostrarBadgeEntidad(
                      notificacion.tipoHito,
                      notificacion.entidadTipo,
                    );
                    const estadoEnvioNormalizado = notificacion.estadoEnvio.trim().toUpperCase();
                    const mostrarBadgeCorreo =
                      estadoEnvioNormalizado === "PENDIENTE" ||
                      estadoEnvioNormalizado === "FALLIDA";
                    const mensajeLimpio = limpiarMensajeNotificacion(notificacion.mensaje);
                    const destino = resolverDestinoNotificacion(notificacion);
                    const marcando = Boolean(marcandoIds[notificacion.id]);
                    const esPrioridadAlta = notificacion.prioridad.trim().toUpperCase() === "ALTA";

                    return (
                      <li
                        key={notificacion.id}
                        className={`p-5 transition-colors ${
                          !notificacion.leida
                            ? "border-l-4 border-l-[#F97316] bg-[#FFF8F5]/65"
                            : "border-l-4 border-l-transparent bg-white hover:bg-[#F8FAFC]/70"
                        }`}
                      >
                        <div className="flex flex-col gap-4 lg:flex-row lg:items-start lg:justify-between">
                          <div className="min-w-0 flex-1 space-y-2.5">
                            <div className="flex flex-wrap items-center gap-2">
                              {!notificacion.leida ? (
                                <Badge variant="primary" dot>
                                  Sin leer
                                </Badge>
                              ) : (
                                <Badge variant="neutral">Leída</Badge>
                              )}

                              {esPrioridadAlta && (
                                <Badge variant={metaPrioridad.variant} dot>
                                  {metaPrioridad.label}
                                </Badge>
                              )}

                              <Badge variant={metaHito.variant}>{metaHito.label}</Badge>

                              {mostrarBadgeEntidad && (
                                <Badge variant="neutral">{etiquetaEntidad}</Badge>
                              )}

                              {mostrarBadgeCorreo && (
                                <Badge variant={metaCorreo.variant}>
                                  <Mail className="h-3 w-3" />
                                  {metaCorreo.label}
                                </Badge>
                              )}
                            </div>

                            <div>
                              <h2
                                className={`font-display text-base leading-snug text-[#0F172A] ${
                                  !notificacion.leida ? "font-bold" : "font-semibold"
                                }`}
                              >
                                {textoVisible(notificacion.titulo, "Notificación")}
                              </h2>
                              <p className="mt-1.5 text-sm leading-relaxed text-[#475569]">
                                {mensajeLimpio}
                              </p>
                              {notificacion.accionEsperada && (
                                <p className="mt-2 text-xs font-medium text-[#0F172A]">
                                  Acción sugerida:{" "}
                                  <span className="font-normal text-[#475569]">
                                    {notificacion.accionEsperada}
                                  </span>
                                </p>
                              )}
                            </div>

                            <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-xs text-[#64748B]">
                              <span className="inline-flex items-center gap-1.5">
                                <Clock className="h-3.5 w-3.5 text-[#94A3B8]" />
                                Recibida: {formatearFechaHoraCaracas(notificacion.fechaCreacion)}
                              </span>
                              {notificacion.fechaLectura && (
                                <span className="inline-flex items-center gap-1.5">
                                  <CheckCircle2 className="h-3.5 w-3.5 text-[#10B981]" />
                                  Leída: {formatearFechaHoraCaracas(notificacion.fechaLectura)}
                                </span>
                              )}
                              {!mostrarBadgeCorreo && (
                                <span className="inline-flex items-center gap-1.5">
                                  <Mail className="h-3.5 w-3.5 text-[#94A3B8]" />
                                  {metaCorreo.label}
                                </span>
                              )}
                            </div>
                          </div>

                          <div className="flex shrink-0 flex-wrap items-center gap-2 lg:flex-col lg:items-end">
                            {destino && (
                              <Link
                                href={destino.href}
                                onClick={() => manejarAbrirDestino(notificacion)}
                                className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white shadow-2xs transition-colors hover:bg-[#EA580C]"
                              >
                                <span>{destino.etiqueta}</span>
                                <ArrowRight className="h-3.5 w-3.5" />
                              </Link>
                            )}

                            {!notificacion.leida && (
                              <button
                                type="button"
                                onClick={() => void manejarMarcarComoLeida(notificacion)}
                                disabled={marcando}
                                className={
                                  destino
                                    ? "inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
                                    : "inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white shadow-2xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
                                }
                              >
                                <Check className={`h-3.5 w-3.5 ${destino ? "text-[#475569]" : ""}`} />
                                {marcando ? "Marcando..." : "Marcar como leída"}
                              </button>
                            )}
                          </div>
                        </div>
                      </li>
                    );
                  })}
                </ul>

                <Pagination
                  pagina={datos.pagina}
                  tamanoPagina={datos.tamanoPagina}
                  totalRegistros={datos.totalRegistros}
                  onChangePagina={manejarCambioPagina}
                  etiquetaEntidad="notificaciones"
                />
              </div>
            ) : null}
          </div>
        </>
      )}
    </div>
  );
}
