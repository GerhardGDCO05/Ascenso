"use client";

import { codigoVisible, recordarBeca } from "@/lib/api/ms-becas/presentacion-beca";

import { enlaceCartaOferta } from "@/lib/api/ms-becas/ofertas.service";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import {
  ArrowRight,
  Award,
  Check,
  CheckCircle2,
  ChevronDown,
  ChevronUp,
  Clock,
  Download,
  Eye,
  GraduationCap,
  HeartHandshake,
  Info,
  Loader2,
  RefreshCw,
  SlidersHorizontal,
  X,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_ETIQUETA_BECA,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  estaOfertaVencida,
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
  obtenerDiasRestantes,
} from "@/lib/api/ms-becas/formatters";
import { textoVisibleBeca } from "@/lib/api/ms-becas/http";
import {
  aceptarOferta,
  consultarOfertas,
  rechazarOferta,
} from "@/lib/api/ms-becas/ofertas.service";
import type { OfertaResumenDto } from "@/lib/api/ms-becas/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

type FiltroOfertas = "TODAS" | "PENDIENTES" | "ACEPTADAS" | "OTRAS";

const MAX_MOTIVO_RECHAZO = 1000;

function esPendiente(oferta: OfertaResumenDto): boolean {
  return oferta.estado === "PENDIENTE_RESPUESTA";
}

function esAceptada(oferta: OfertaResumenDto): boolean {
  return oferta.estado === "ACEPTADA";
}

function etiquetaVencimiento(fechaIso: string): {
  texto: string;
  clase: string;
} {
  const fechaCorta = formatearFecha(fechaIso);
  if (estaOfertaVencida(fechaIso)) {
    return {
      texto: `Plazo vencido · ${fechaCorta}`,
      clase: "border-[#FECACA] bg-[#FEF2F2] text-[#B91C1C]",
    };
  }

  const dias = obtenerDiasRestantes(fechaIso);

  if (dias === null) {
    return {
      texto: `Vence ${fechaCorta}`,
      clase: "border-[#E2E8F0] bg-[#F8FAFC] text-[#475569]",
    };
  }
  if (dias < 0) {
    return {
      texto: `Plazo vencido · ${fechaCorta}`,
      clase: "border-[#FECACA] bg-[#FEF2F2] text-[#B91C1C]",
    };
  }
  if (dias === 0) {
    return {
      texto: `Vence hoy · ${fechaCorta}`,
      clase: "border-[#FECACA] bg-[#FEF2F2] text-[#B91C1C]",
    };
  }
  if (dias <= 5) {
    return {
      texto: `Vence en ${dias} ${dias === 1 ? "día" : "días"} · ${fechaCorta}`,
      clase: "border-[#FECACA] bg-[#FEF2F2] text-[#B91C1C]",
    };
  }
  return {
    texto: `Vence en ${dias} días · ${fechaCorta}`,
    clase: "border-[#FED7AA] bg-[#FFF7ED] text-[#C2410C]",
  };
}

function etiquetaFechaHistorial(oferta: OfertaResumenDto): string {
  if (oferta.estado === "ACEPTADA") {
    return oferta.fechaRespuesta
      ? `Respondida el ${formatearFecha(oferta.fechaRespuesta)}`
      : `Emitida el ${formatearFecha(oferta.fechaEmision)}`;
  }
  if (oferta.estado === "RECHAZADA_POR_POSTULANTE") {
    return oferta.fechaRespuesta
      ? `Rechazada el ${formatearFecha(oferta.fechaRespuesta)}`
      : `Respondida el ${formatearFecha(oferta.fechaEmision)}`;
  }
  if (oferta.estado === "ANULADA_POR_COORDINACION") {
    return oferta.fechaRespuesta
      ? `Anulada el ${formatearFecha(oferta.fechaRespuesta)}`
      : `Emitida el ${formatearFecha(oferta.fechaEmision)}`;
  }
  return `Venció el ${formatearFecha(oferta.fechaVencimientoAceptacion)}`;
}

export function MisOfertasView() {
  const { esPostulante, cargandoSesion } = usePermisosBeca();

  const [ofertas, setOfertas] = useState<OfertaResumenDto[]>([]);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [filtro, setFiltro] = useState<FiltroOfertas>("TODAS");
  const [expandidas, setExpandidas] = useState<Record<string, boolean>>({});

  const [ofertaDetalle, setOfertaDetalle] = useState<OfertaResumenDto | null>(null);
  const [ofertaAceptar, setOfertaAceptar] = useState<OfertaResumenDto | null>(null);
  const [ofertaRechazar, setOfertaRechazar] = useState<OfertaResumenDto | null>(null);

  const [motivoRechazo, setMotivoRechazo] = useState("");
  const [motivoTocado, setMotivoTocado] = useState(false);
  const [procesando, setProcesando] = useState(false);
  const [errorModal, setErrorModal] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<{
    texto: string;
    becaId?: string;
  } | null>(null);

  const mapaNombres = useMemo(() => {
    const mapa = new Map<string, string>();
    ofertas.forEach((o) => {
      mapa.set(o.ofertaId, codigoVisible(o.codigoBeca) || o.nombrePrograma || "tu oferta");
      mapa.set(o.becaId, codigoVisible(o.codigoBeca) || o.nombrePrograma || "tu oferta");
      if (o.nombrePrograma) {
        mapa.set(o.programaBecaId, o.nombrePrograma);
      }
    });
    return mapa;
  }, [ofertas]);

  const cargarOfertas = useCallback(async () => {
    setCargando(true);
    setError(null);
    try {
      const respuesta = await consultarOfertas({ pagina: 1, tamanoPagina: 50 });
      setOfertas(respuesta.items);
    } catch (err) {
      setOfertas([]);
      setError(err);
    } finally {
      setCargando(false);
    }
  }, []);

  useEffect(() => {
    void cargarOfertas();
  }, [cargarOfertas]);

  const contadores = useMemo(() => {
    const pendientes = ofertas.filter(esPendiente).length;
    const aceptadas = ofertas.filter(esAceptada).length;
    const otras = ofertas.length - pendientes - aceptadas;
    return {
      todas: ofertas.length,
      pendientes,
      aceptadas,
      otras,
    };
  }, [ofertas]);

  const ofertasFiltradas = useMemo(() => {
    if (filtro === "PENDIENTES") return ofertas.filter(esPendiente);
    if (filtro === "ACEPTADAS") return ofertas.filter(esAceptada);
    if (filtro === "OTRAS") return ofertas.filter((o) => !esPendiente(o) && !esAceptada(o));
    return ofertas;
  }, [ofertas, filtro]);

  const pendientesOrdenadas = useMemo(
    () =>
      ofertasFiltradas
        .filter(esPendiente)
        .sort(
          (a, b) =>
            new Date(a.fechaVencimientoAceptacion).getTime() -
            new Date(b.fechaVencimientoAceptacion).getTime(),
        ),
    [ofertasFiltradas],
  );

  const historialOrdenado = useMemo(
    () =>
      ofertasFiltradas
        .filter((o) => !esPendiente(o))
        .sort(
          (a, b) =>
            new Date(b.fechaRespuesta ?? b.fechaEmision).getTime() -
            new Date(a.fechaRespuesta ?? a.fechaEmision).getTime(),
        ),
    [ofertasFiltradas],
  );

  const errorMotivoEnVivo = useMemo(() => {
    if (!motivoTocado) return null;
    if (motivoRechazo.trim().length > MAX_MOTIVO_RECHAZO) {
      return `El motivo del rechazo no puede superar ${MAX_MOTIVO_RECHAZO} caracteres.`;
    }
    return null;
  }, [motivoRechazo, motivoTocado]);

  const errorListaHumanizado = useMemo(
    () => (error ? humanizarErrorServidor(error, mapaNombres) : null),
    [error, mapaNombres],
  );
  const errorModalHumanizado = useMemo(
    () => (errorModal ? humanizarErrorServidor(errorModal, mapaNombres) : null),
    [errorModal, mapaNombres],
  );

  function alternarCondiciones(ofertaId: string) {
    setExpandidas((prev) => ({ ...prev, [ofertaId]: !prev[ofertaId] }));
  }

  function abrirModalAceptar(oferta: OfertaResumenDto) {
    setErrorModal(null);
    setOfertaAceptar(oferta);
  }

  function abrirModalRechazar(oferta: OfertaResumenDto) {
    setMotivoRechazo("");
    setMotivoTocado(false);
    setErrorModal(null);
    setOfertaRechazar(oferta);
  }

  async function manejarAceptar() {
    if (!ofertaAceptar) return;
    setProcesando(true);
    setErrorModal(null);
    try {
      await aceptarOferta(ofertaAceptar.ofertaId);
      const codigo = codigoVisible(ofertaAceptar.codigoBeca) || ofertaAceptar.nombrePrograma || "de beca";
      const becaId = ofertaAceptar.becaId;
      setOfertaAceptar(null);
      setMensajeExito({
        texto: `Aceptaste la oferta ${codigo}. Tu beca ya está activa y puedes gestionarla en Mis Becas.`,
        becaId,
      });
      await cargarOfertas();
    } catch (err) {
      setErrorModal(err);
    } finally {
      setProcesando(false);
    }
  }

  async function manejarRechazar(event: FormEvent) {
    event.preventDefault();
    if (!ofertaRechazar) return;
    setMotivoTocado(true);

    const limpio = motivoRechazo.trim();
    if (limpio.length > MAX_MOTIVO_RECHAZO) {
      return;
    }

    setProcesando(true);
    setErrorModal(null);
    try {
      await rechazarOferta(ofertaRechazar.ofertaId, { motivo: limpio || null });
      const codigo = codigoVisible(ofertaRechazar.codigoBeca) || ofertaRechazar.nombrePrograma || "de beca";
      setOfertaRechazar(null);
      setMensajeExito({
        texto: `Rechazaste la oferta ${codigo}. Esta respuesta ha quedado registrada en tu historial.`,
      });
      await cargarOfertas();
    } catch (err) {
      setErrorModal(err);
    } finally {
      setProcesando(false);
    }
  }

  const tabsFiltro: Array<{ id: FiltroOfertas; label: string; count: number }> = [
    { id: "TODAS", label: "Todas", count: contadores.todas },
    { id: "PENDIENTES", label: "Pendientes", count: contadores.pendientes },
    { id: "ACEPTADAS", label: "Aceptadas", count: contadores.aceptadas },
    { id: "OTRAS", label: "Otras", count: contadores.otras },
  ];

  return (
    <div className="space-y-6">
      <section className="flex flex-col justify-between gap-4 lg:flex-row lg:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mis Ofertas de Beca
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Compara las condiciones de tus ofertas otorgadas, descarga tus cartas oficiales y
            responde antes de su fecha límite.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <div
            className="flex flex-wrap items-center gap-1.5"
            role="tablist"
            aria-label="Filtrar ofertas por estado"
          >
            {tabsFiltro.map((tab) => {
              const activo = filtro === tab.id;
              return (
                <button
                  key={tab.id}
                  type="button"
                  role="tab"
                  aria-selected={activo}
                  onClick={() => setFiltro(tab.id)}
                  className={`inline-flex items-center gap-1.5 rounded-full border px-3 py-1.5 text-xs font-semibold transition-colors ${
                    activo
                      ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                      : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                  }`}
                >
                  <span>{tab.label}</span>
                  <span
                    className={`rounded-full px-1.5 py-0.5 text-[10px] font-bold tabular-nums ${
                      activo ? "bg-[#F97316] text-white" : "bg-[#F1F5F9] text-[#64748B]"
                    }`}
                  >
                    {tab.count}
                  </span>
                </button>
              );
            })}
          </div>

          <button
            type="button"
            onClick={() => void cargarOfertas()}
            disabled={cargando}
            className="inline-flex h-8 items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-60"
            title="Actualizar ofertas"
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>
        </div>
      </section>

      {mensajeExito && (
        <div className="space-y-2">
          <AvisoExitoBeca
            mensaje={mensajeExito.texto}
            onCerrar={() => setMensajeExito(null)}
          />
          {mensajeExito.becaId && (
            <div>
              <Link
                href="/mis-becas"
                onClick={() => recordarBeca(mensajeExito.becaId!)}
                className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
              >
                Ir a gestionar mi beca
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            </div>
          )}
        </div>
      )}

      {!cargandoSesion && !esPostulante && (
        <div className="flex items-start gap-2.5 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E3A8A]">
          <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
          <p className="leading-relaxed">
            Estás viendo tus ofertas en modo solo lectura. Las respuestas de aceptación o rechazo
            solo están disponibles para la cuenta de postulante titular.
          </p>
        </div>
      )}

      {Boolean(errorListaHumanizado) && (
        <ProblemAlert
          error={errorListaHumanizado}
          onDismiss={() => setError(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {cargando ? (
        <div className="space-y-4">
          <Skeleton className="h-56 w-full rounded-xl" />
          <Skeleton className="h-24 w-full rounded-xl" />
          <Skeleton className="h-24 w-full rounded-xl" />
        </div>
      ) : ofertas.length === 0 && Boolean(error) ? null : ofertas.length === 0 ? (
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <EmptyState
            icon={<Award className="h-5 w-5" />}
            title="Aún no tienes ofertas de beca registradas"
            description="Cuando alguna de tus postulaciones sea seleccionada para otorgamiento, encontrarás aquí la carta oficial y podrás aceptar o rechazar la oferta."
          />
          <div className="mt-4 flex justify-center">
            <Link href="/mis-postulaciones" className={CLASE_BOTON_SECUNDARIO}>
              Ver mis postulaciones
            </Link>
          </div>
        </div>
      ) : ofertasFiltradas.length === 0 ? (
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <EmptyState
            icon={<Award className="h-5 w-5" />}
            title="No hay ofertas en esta categoría"
            description="Prueba cambiando el filtro superior para revisar tus otras ofertas."
          />
        </div>
      ) : (
        <div className="space-y-8">
          {pendientesOrdenadas.length > 0 && (
            <section className="space-y-4" aria-label="Ofertas pendientes de respuesta">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <h2 className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                  Ofertas pendientes de respuesta ({pendientesOrdenadas.length})
                </h2>
                <span className="text-xs text-[#64748B]">
                  Ordenadas por fecha de vencimiento más próxima
                </span>
              </div>

              <div className="space-y-4">
                {pendientesOrdenadas.map((oferta, indice) => {
                  const esMasProxima = indice === 0;
                  const vencimiento = etiquetaVencimiento(oferta.fechaVencimientoAceptacion);
                  const mostrarDetalleCompleto =
                    esMasProxima || Boolean(expandidas[oferta.ofertaId]);
                  const c = oferta.condicionesSnapshot;
                  const plazoVencido = estaOfertaVencida(
                    oferta.fechaVencimientoAceptacion,
                  );

                  return (
                    <article
                      key={oferta.ofertaId}
                      className={`overflow-hidden rounded-2xl border bg-white shadow-xs transition-shadow ${
                        esMasProxima
                          ? "border-[#FED7AA] ring-1 ring-[#FED7AA]/60"
                          : "border-[#E2E8F0]"
                      }`}
                    >
                      <div className="space-y-5 p-5 sm:p-6">
                        <div className="flex flex-col justify-between gap-3 sm:flex-row sm:items-start">
                          <div className="min-w-0">
                            <div className="flex flex-wrap items-center gap-2 text-xs">
                              <span className="font-bold text-[#EA580C]">
                                {codigoVisible(oferta.codigoBeca) || "Oferta de beca"}
                              </span>
                              <span className="text-[#CBD5E1]">·</span>
                              <span className="text-[#64748B]">
                                Emitida el {formatearFecha(oferta.fechaEmision)}
                              </span>
                            </div>
                            <h3 className="mt-1 font-display text-lg font-bold text-[#0F172A] sm:text-xl">
                              {oferta.nombrePrograma ?? "Programa de beca"}
                            </h3>
                          </div>

                          <div className="flex flex-wrap items-center gap-2">
                            <Badge variant={varianteEstado(oferta.estado)} dot>
                              {etiquetaCodigo(oferta.estado)}
                            </Badge>
                            <span
                              className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-1 text-xs font-semibold ${vencimiento.clase}`}
                            >
                              <Clock className="h-3.5 w-3.5 shrink-0" />
                              {vencimiento.texto}
                            </span>
                          </div>
                        </div>

                        <div className="grid gap-3 sm:grid-cols-3">
                          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                            <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                              Monto por periodo
                            </p>
                            <p className="mt-1 text-base font-bold text-[#0F172A] tabular-nums">
                              {formatearMonedaUsd(oferta.montoOfertaPorPeriodo)}
                            </p>
                          </div>
                          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                            <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                              Duración
                            </p>
                            <p className="mt-1 text-base font-bold text-[#0F172A] tabular-nums">
                              {oferta.duracionPeriodos}{" "}
                              {oferta.duracionPeriodos === 1
                                ? "periodo académico"
                                : "periodos académicos"}
                            </p>
                          </div>
                          <div className="rounded-xl border border-[#FED7AA] bg-[#FFF7ED] px-4 py-3">
                            <p className="text-[10px] font-bold uppercase tracking-wider text-[#C2410C]">
                              Total estimado
                            </p>
                            <p className="mt-1 text-base font-bold text-[#EA580C] tabular-nums">
                              {formatearMonedaUsd(oferta.montoTotalEstimadoDuracion)}
                            </p>
                          </div>
                        </div>

                        {mostrarDetalleCompleto ? (
                          <div className="space-y-2.5">
                            <div className="flex items-center justify-between gap-2">
                              <p className="text-xs font-semibold text-[#475569]">
                                Condiciones de permanencia y renovación
                              </p>
                              {!esMasProxima && (
                                <button
                                  type="button"
                                  onClick={() => alternarCondiciones(oferta.ofertaId)}
                                  className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
                                >
                                  Ocultar condiciones
                                  <ChevronUp className="h-3.5 w-3.5" />
                                </button>
                              )}
                            </div>
                            <div className="grid gap-2.5 sm:grid-cols-2">
                              <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#334155]">
                                <GraduationCap className="h-4 w-4 shrink-0 text-[#EA580C]" />
                                <span>
                                  Promedio mínimo{" "}
                                  <strong className="font-semibold text-[#0F172A]">
                                    {c.promedioMinimoRenovacion.toFixed(2)} / 20
                                  </strong>
                                </span>
                              </div>
                              <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#334155]">
                                <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
                                <span>
                                  Mínimo{" "}
                                  <strong className="font-semibold text-[#0F172A]">
                                    {c.materiasMinimasAprobadas} materias aprobadas
                                  </strong>{" "}
                                  por periodo
                                </span>
                              </div>
                              <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#334155]">
                                <SlidersHorizontal className="h-4 w-4 shrink-0 text-[#D97706]" />
                                <span>
                                  Máximo{" "}
                                  <strong className="font-semibold text-[#0F172A]">
                                    {c.maximoMateriasReprobadas}{" "}
                                    {c.maximoMateriasReprobadas === 1
                                      ? "materia reprobada"
                                      : "materias reprobadas"}
                                  </strong>
                                </span>
                              </div>
                              <div className="flex items-center gap-2.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#334155]">
                                <HeartHandshake className="h-4 w-4 shrink-0 text-[#2563EB]" />
                                <span>
                                  <strong className="font-semibold text-[#0F172A]">
                                    {c.horasServicioPorPeriodo} horas
                                  </strong>{" "}
                                  de servicio comunitario por periodo
                                </span>
                              </div>
                            </div>
                          </div>
                        ) : (
                          <div className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#475569]">
                            <span className="inline-flex items-center gap-2">
                              <Info className="h-4 w-4 shrink-0 text-[#EA580C]" />
                              <span>
                                Condiciones: Promedio mín. {c.promedioMinimoRenovacion.toFixed(2)} /
                                20 · Mín. {c.materiasMinimasAprobadas} aprobadas · Máx.{" "}
                                {c.maximoMateriasReprobadas} reprobadas
                              </span>
                            </span>
                            <button
                              type="button"
                              onClick={() => alternarCondiciones(oferta.ofertaId)}
                              className="inline-flex items-center gap-1 font-semibold text-[#EA580C] hover:underline"
                            >
                              Ver condiciones completas
                              <ChevronDown className="h-3.5 w-3.5" />
                            </button>
                          </div>
                        )}
                      </div>

                      <div className="flex flex-col justify-between gap-3 border-t border-[#F1F5F9] bg-[#F8FAFC]/60 px-5 py-3.5 sm:flex-row sm:items-center sm:px-6">
                        <div className="flex flex-wrap items-center gap-3">
                          {oferta.urlCartaPdf ? (
                            <a
                              href={enlaceCartaOferta(oferta.urlCartaPdf)}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#0F172A] transition-colors hover:text-[#EA580C]"
                            >
                              <Download className="h-4 w-4" />
                              Descargar carta oficial (PDF)
                            </a>
                          ) : (
                            <span className="text-xs text-[#64748B]">
                              Carta oficial no disponible
                            </span>
                          )}
                        </div>

                        {esPostulante && (
                          <div className="flex flex-wrap items-center gap-2">
                            <button
                              type="button"
                              onClick={() => abrirModalRechazar(oferta)}
                              className={`${CLASE_BOTON_PELIGRO} h-9 px-3.5 text-xs`}
                            >
                              <X className="h-3.5 w-3.5" />
                              Rechazar oferta
                            </button>
                            <button
                              type="button"
                              onClick={() => abrirModalAceptar(oferta)}
                              disabled={plazoVencido}
                              title={
                                plazoVencido
                                  ? "El plazo límite de aceptación ha vencido."
                                  : "Aceptar esta oferta y activar tu beca"
                              }
                              className={`${CLASE_BOTON_PRIMARIO} h-9 px-4 text-xs`}
                            >
                              <Check className="h-3.5 w-3.5" />
                              Aceptar oferta
                            </button>
                          </div>
                        )}
                      </div>
                    </article>
                  );
                })}
              </div>
            </section>
          )}

          {historialOrdenado.length > 0 && (
            <section className="space-y-3" aria-label="Historial de ofertas anteriores">
              <h2 className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                Historial de ofertas anteriores ({historialOrdenado.length})
              </h2>

              <div className="space-y-3">
                {historialOrdenado.map((oferta) => (
                  <article
                    key={oferta.ofertaId}
                    className="flex flex-col justify-between gap-4 rounded-xl border border-[#E2E8F0] bg-white px-5 py-4 shadow-xs sm:flex-row sm:items-center"
                  >
                    <div className="min-w-0 space-y-1">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="text-xs font-semibold text-[#64748B]">
                          {codigoVisible(oferta.codigoBeca) || "Oferta de beca"}
                        </span>
                        <Badge variant={varianteEstado(oferta.estado)}>
                          {etiquetaCodigo(oferta.estado)}
                        </Badge>
                      </div>
                      <h3 className="font-display text-base font-semibold text-[#0F172A]">
                        {oferta.nombrePrograma ?? "Programa de beca"}
                      </h3>
                      <p className="text-xs text-[#64748B]">
                        {etiquetaFechaHistorial(oferta)} ·{" "}
                        {formatearMonedaUsd(oferta.montoOfertaPorPeriodo)} / periodo
                      </p>
                      {oferta.motivoRechazoOAnulacion && (
                        <p className="max-w-2xl text-xs text-[#475569]">
                          Motivo: {textoVisibleBeca(oferta.motivoRechazoOAnulacion)}
                        </p>
                      )}
                    </div>

                    <div className="flex shrink-0 flex-wrap items-center gap-2">
                      {esAceptada(oferta) ? (
                        <Link
                          href="/mis-becas"
                          onClick={() => recordarBeca(oferta.becaId)}
                          className={CLASE_BOTON_SECUNDARIO}
                        >
                          Ir a mi beca
                          <ArrowRight className="h-3.5 w-3.5" />
                        </Link>
                      ) : (
                        <>
                          {oferta.urlCartaPdf && (
                            <a
                              href={enlaceCartaOferta(oferta.urlCartaPdf)}
                              target="_blank"
                              rel="noopener noreferrer"
                              className={CLASE_BOTON_SECUNDARIO}
                            >
                              <Download className="h-3.5 w-3.5" />
                              Ver carta (PDF)
                            </a>
                          )}
                          <button
                            type="button"
                            onClick={() => setOfertaDetalle(oferta)}
                            className={CLASE_BOTON_SECUNDARIO}
                          >
                            <Eye className="h-3.5 w-3.5" />
                            Ver detalle
                          </button>
                        </>
                      )}
                    </div>
                  </article>
                ))}
              </div>
            </section>
          )}
        </div>
      )}

      {/* Modal confirmar aceptación */}
      <Modal
        open={ofertaAceptar !== null}
        onClose={() => {
          if (!procesando) setOfertaAceptar(null);
        }}
        title="Confirmar aceptación de oferta"
        subtitle={
          ofertaAceptar
            ? ofertaAceptar.nombrePrograma ?? "Programa de beca"
            : undefined
        }
        eyebrow="Respuesta oficial"
        maxWidthClass="max-w-lg"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorModalHumanizado) && (
              <ProblemAlert
                error={errorModalHumanizado}
                onDismiss={() => setErrorModal(null)}
                ocultarMetadatosTecnicos
              />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setOfertaAceptar(null)}
                disabled={procesando}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="button"
                onClick={() => void manejarAceptar()}
                disabled={procesando}
                className={CLASE_BOTON_PRIMARIO}
              >
                {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
                Confirmar aceptación
              </button>
            </div>
          </div>
        }
      >
        {ofertaAceptar && (
          <div className="space-y-4">
            <p className="text-sm leading-6 text-[#475569]">
              Al aceptar esta oferta, tu beca se activará con las condiciones de permanencia
              indicadas en la carta oficial. Esta acción es definitiva y no puede revertirse.
            </p>
            <div className="grid gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:grid-cols-3">
              <div>
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Monto / periodo
                </p>
                <p className="mt-0.5 text-sm font-bold text-[#0F172A] tabular-nums">
                  {formatearMonedaUsd(ofertaAceptar.montoOfertaPorPeriodo)}
                </p>
              </div>
              <div>
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Duración
                </p>
                <p className="mt-0.5 text-sm font-bold text-[#0F172A]">
                  {ofertaAceptar.duracionPeriodos} periodos
                </p>
              </div>
              <div>
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Total estimado
                </p>
                <p className="mt-0.5 text-sm font-bold text-[#EA580C] tabular-nums">
                  {formatearMonedaUsd(ofertaAceptar.montoTotalEstimadoDuracion)}
                </p>
              </div>
            </div>
          </div>
        )}
      </Modal>

      {/* Modal confirmar rechazo */}
      <Modal
        open={ofertaRechazar !== null}
        onClose={() => {
          if (!procesando) setOfertaRechazar(null);
        }}
        title="Rechazar oferta de beca"
        subtitle={
          ofertaRechazar
            ? ofertaRechazar.nombrePrograma ?? "Programa de beca"
            : undefined
        }
        eyebrow="Respuesta oficial"
        maxWidthClass="max-w-lg"
        footer={
          <div className="flex w-full flex-col gap-3">
            {Boolean(errorModalHumanizado) && (
              <ProblemAlert
                error={errorModalHumanizado}
                onDismiss={() => setErrorModal(null)}
                ocultarMetadatosTecnicos
              />
            )}
            <div className="flex items-center justify-end gap-2.5">
              <button
                type="button"
                onClick={() => setOfertaRechazar(null)}
                disabled={procesando}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-rechazar-oferta-propia"
                disabled={procesando || motivoRechazo.trim().length > MAX_MOTIVO_RECHAZO}
                className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#B91C1C] disabled:opacity-60"
              >
                {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
                Confirmar rechazo
              </button>
            </div>
          </div>
        }
      >
        <form
          id="form-rechazar-oferta-propia"
          noValidate
          onSubmit={(event) => void manejarRechazar(event)}
          className="space-y-4"
        >
          <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs text-[#991B1B]">
            Al rechazar esta oferta, renuncias definitivamente al beneficio asociado y el cupo
            podrá ser reasignado.
          </div>
          <div>
            <div className="flex items-center justify-between gap-2">
              <label className={CLASE_ETIQUETA_BECA} htmlFor="motivo-rechazo-propia">
                Motivo del rechazo <span className="font-normal text-[#64748B]">(opcional)</span>
              </label>
              <span className="text-[11px] text-[#64748B] tabular-nums">
                {motivoRechazo.length} / {MAX_MOTIVO_RECHAZO}
              </span>
            </div>
            <textarea
              id="motivo-rechazo-propia"
              value={motivoRechazo}
              onChange={(event) => {
                setMotivoRechazo(event.target.value);
                if (!motivoTocado) setMotivoTocado(true);
                if (errorModal) setErrorModal(null);
              }}
              onBlur={() => setMotivoTocado(true)}
              placeholder="Puedes indicar brevemente la razón de tu decisión."
              aria-invalid={Boolean(errorMotivoEnVivo)}
              className={`${CLASE_AREA_BECA} ${
                errorMotivoEnVivo
                  ? "border-[#EF4444] focus:border-[#EF4444] focus:ring-[#EF4444]/15"
                  : ""
              }`}
            />
            {errorMotivoEnVivo ? (
              <p className="mt-1 text-xs text-[#DC2626]">{errorMotivoEnVivo}</p>
            ) : (
              <p className="mt-1 text-[11px] text-[#64748B]">
                Máximo {MAX_MOTIVO_RECHAZO} caracteres.
              </p>
            )}
          </div>
        </form>
      </Modal>

      {/* Modal detalle de oferta histórica */}
      <Modal
        open={ofertaDetalle !== null}
        onClose={() => setOfertaDetalle(null)}
        title="Detalle de la oferta"
        subtitle={
          ofertaDetalle
            ? ofertaDetalle.nombrePrograma ?? "Programa de beca"
            : undefined
        }
        eyebrow="Historial"
        maxWidthClass="max-w-lg"
        footer={
          <div className="flex w-full items-center justify-between gap-2">
            {ofertaDetalle?.urlCartaPdf ? (
              <a
                href={enlaceCartaOferta(ofertaDetalle.urlCartaPdf)}
                target="_blank"
                rel="noopener noreferrer"
                className={CLASE_BOTON_SECUNDARIO}
              >
                <Download className="h-3.5 w-3.5" />
                Descargar carta (PDF)
              </a>
            ) : (
              <span />
            )}
            <button
              type="button"
              onClick={() => setOfertaDetalle(null)}
              className={CLASE_BOTON_PRIMARIO}
            >
              Cerrar
            </button>
          </div>
        }
      >
        {ofertaDetalle && (
          <div className="space-y-4">
            <div className="flex items-center justify-between gap-2">
              <span className="text-xs font-semibold text-[#64748B]">Estado</span>
              <Badge variant={varianteEstado(ofertaDetalle.estado)} dot>
                {etiquetaCodigo(ofertaDetalle.estado)}
              </Badge>
            </div>

            <div className="grid gap-3 sm:grid-cols-3">
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                <p className="text-[10px] font-bold uppercase text-[#64748B]">Monto / periodo</p>
                <p className="mt-0.5 text-sm font-bold text-[#0F172A] tabular-nums">
                  {formatearMonedaUsd(ofertaDetalle.montoOfertaPorPeriodo)}
                </p>
              </div>
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                <p className="text-[10px] font-bold uppercase text-[#64748B]">Duración</p>
                <p className="mt-0.5 text-sm font-bold text-[#0F172A]">
                  {ofertaDetalle.duracionPeriodos} periodos
                </p>
              </div>
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                <p className="text-[10px] font-bold uppercase text-[#64748B]">Total estimado</p>
                <p className="mt-0.5 text-sm font-bold text-[#0F172A] tabular-nums">
                  {formatearMonedaUsd(ofertaDetalle.montoTotalEstimadoDuracion)}
                </p>
              </div>
            </div>

            <div className="space-y-1.5 rounded-lg border border-[#E2E8F0] p-3.5 text-xs text-[#475569]">
              <p>
                <strong className="text-[#0F172A]">Emitida:</strong>{" "}
                {formatearFechaHora(ofertaDetalle.fechaEmision)}
              </p>
              <p>
                <strong className="text-[#0F172A]">Fecha límite:</strong>{" "}
                {formatearFechaHora(ofertaDetalle.fechaVencimientoAceptacion)}
              </p>
              {ofertaDetalle.fechaRespuesta && (
                <p>
                  <strong className="text-[#0F172A]">Fecha de cierre:</strong>{" "}
                  {formatearFechaHora(ofertaDetalle.fechaRespuesta)}
                </p>
              )}
              {ofertaDetalle.motivoRechazoOAnulacion && (
                <p>
                  <strong className="text-[#0F172A]">Motivo:</strong>{" "}
                  {textoVisibleBeca(ofertaDetalle.motivoRechazoOAnulacion)}
                </p>
              )}
            </div>

            <div className="space-y-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs text-[#334155]">
              <p className="font-semibold text-[#0F172A]">Condiciones de permanencia</p>
              <p>
                Promedio mínimo: {ofertaDetalle.condicionesSnapshot.promedioMinimoRenovacion.toFixed(2)}{" "}
                / 20
              </p>
              <p>
                Mínimo de materias aprobadas:{" "}
                {ofertaDetalle.condicionesSnapshot.materiasMinimasAprobadas}
              </p>
              <p>
                Máximo de materias reprobadas:{" "}
                {ofertaDetalle.condicionesSnapshot.maximoMateriasReprobadas}
              </p>
              <p>
                Horas de servicio comunitario:{" "}
                {ofertaDetalle.condicionesSnapshot.horasServicioPorPeriodo} por periodo
              </p>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
