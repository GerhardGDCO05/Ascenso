"use client";

import { useCallback, useEffect, useRef, useState } from "react";
import {
  AlertTriangle,
  ArrowRight,
  Award,
  CheckCircle2,
  Filter,
  Lock,
  RefreshCw,
  Scale,
  ShieldCheck,
  Trophy,
  Wallet,
} from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import {
  badgeClasificacionRanking,
  badgeEstadoRanking,
  badgeTipoCasoLimite,
} from "@/components/evaluacion/etiquetas-dominio";
import { ConfirmarRankingModal } from "@/components/ranking/confirmar-ranking-modal";
import {
  formatearFechaCaracas,
  formatearFechaHoraCaracas,
  formatearHoraCaracas,
  formatearMonedaUsd,
  formatearPuntaje,
  humanizarErrorRanking,
  resolverEtiquetaActorInterno,
  resolverEtiquetaPostulacion,
} from "@/components/ranking/ranking-utils";
import { ResolverCasoLimiteModal } from "@/components/ranking/resolver-caso-limite-modal";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerRankingConvocatoria } from "@/lib/api/ms-pos/consolidacion-ranking.service";
import type { ClasificacionRanking, RankingConvocatoriaDto } from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

const TAMANO_PAGINA = 10;

type FiltroClasificacion = "" | ClasificacionRanking;

export interface RankingCorteTabProps {
  convocatoriaId: string;
  codigosPostulacion: ReadonlyMap<string, string>;
  resolverNombreActor: (id?: string | null) => string | null;
  onNotificarExito: (mensaje: string) => void;
  onRankingConfirmado: () => void;
  onIrAConsolidacion?: () => void;
}

export function RankingCorteTab({
  convocatoriaId,
  codigosPostulacion,
  resolverNombreActor,
  onNotificarExito,
  onRankingConfirmado,
  onIrAConsolidacion,
}: RankingCorteTabProps) {
  const [filtroClasificacion, setFiltroClasificacion] = useState<FiltroClasificacion>("");
  const [pagina, setPagina] = useState(1);

  const [ranking, setRanking] = useState<RankingConvocatoriaDto | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const [modalCasoLimiteAbierto, setModalCasoLimiteAbierto] = useState(false);
  const [modalConfirmarAbierto, setModalConfirmarAbierto] = useState(false);

  const solicitudRef = useRef(0);
  const abortRef = useRef<AbortController | null>(null);

  useEffect(() => {
    setPagina(1);
    setFiltroClasificacion("");
    setModalCasoLimiteAbierto(false);
    setModalConfirmarAbierto(false);
  }, [convocatoriaId]);

  const cargarRanking = useCallback(async () => {
    if (!esGuidValido(convocatoriaId)) {
      setRanking(null);
      setError(null);
      return;
    }

    abortRef.current?.abort();
    const controller = new AbortController();
    abortRef.current = controller;
    const solicitudId = ++solicitudRef.current;

    setCargando(true);
    setError(null);

    try {
      const respuesta = await obtenerRankingConvocatoria(
        convocatoriaId,
        {
          clasificacion: filtroClasificacion || undefined,
          pagina,
          tamano: TAMANO_PAGINA,
        },
        controller.signal,
      );

      if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
        return;
      }

      setRanking(respuesta);
    } catch (err) {
      if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
        return;
      }
      setError(err);
    } finally {
      if (!controller.signal.aborted && solicitudRef.current === solicitudId) {
        setCargando(false);
      }
    }
  }, [convocatoriaId, filtroClasificacion, pagina]);

  useEffect(() => {
    void cargarRanking();
    return () => {
      abortRef.current?.abort();
    };
  }, [cargarRanking]);

  function manejarCasoLimiteResuelto() {
    onNotificarExito(
      "Resolución de caso límite registrada correctamente. El corte provisional fue actualizado.",
    );
    setPagina(1);
    void cargarRanking();
  }

  function manejarRankingConfirmado() {
    onNotificarExito(
      "Ranking definitivo confirmado correctamente. La Lista de Espera fue generada automáticamente.",
    );
    setPagina(1);
    onRankingConfirmado();
    void cargarRanking();
  }

  const esConfirmado = ranking?.estadoRanking === "CONFIRMADO";
  const disponibilidadProvisional =
    ranking && !esConfirmado && ranking.disponibilidad !== null ? ranking.disponibilidad : null;
  const mostrarPanelCasoLimite = Boolean(
    ranking && !esConfirmado && ranking.tieneCasoLimiteActivo,
  );
  const bloqueoConfirmacionCasoLimite = Boolean(
    ranking &&
      (ranking.tieneCasoLimiteActivo ||
        ranking.tieneDecisionCasoLimiteInvalidaPorDisponibilidad),
  );
  const confirmarDeshabilitado =
    !ranking || ranking.totalPostulantes === 0 || bloqueoConfirmacionCasoLimite;
  const estadoRankingMeta = ranking ? badgeEstadoRanking(ranking.estadoRanking) : null;
  const tipoCasoActivoMeta = ranking?.tipoCasoLimiteActivo
    ? badgeTipoCasoLimite(ranking.tipoCasoLimiteActivo)
    : null;
  const elementos = ranking?.elementos.items ?? [];
  const totalElementos = ranking?.elementos.total ?? 0;

  return (
    <div className="space-y-5">
      {error ? <ProblemAlert error={humanizarErrorRanking(error, codigosPostulacion)} /> : null}

      {cargando && !ranking ? (
        <div className="space-y-4">
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
          </div>
          <Skeleton className="h-64 w-full rounded-xl" />
        </div>
      ) : ranking ? (
        <>
          {esConfirmado ? (
            <div className="flex flex-col gap-2 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3.5 text-xs text-[#166534] sm:flex-row sm:items-center sm:justify-between">
              <div className="flex items-start gap-2.5">
                <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#10B981]" />
                <div>
                  <p className="font-semibold">Ranking Definitivo confirmado e inmutable</p>
                  <p className="mt-0.5 leading-relaxed opacity-90">
                    Confirmado el {formatearFechaHoraCaracas(ranking.fechaConfirmacionRanking)} por{" "}
                    <strong>
                      {resolverEtiquetaActorInterno(
                        ranking.confirmadoPorUsuarioId,
                        resolverNombreActor,
                      )}
                    </strong>
                    . Los resultados muestran la fotografía definitiva congelada en la confirmación.
                  </p>
                </div>
              </div>
              {estadoRankingMeta && (
                <Badge variant={estadoRankingMeta.variant} dot>
                  {estadoRankingMeta.label}
                </Badge>
              )}
            </div>
          ) : null}

          {esConfirmado ? (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <KpiCard
                label="Dentro de cupo"
                value={String(ranking.totalDentroDeCupo)}
                unit={`de ${ranking.totalPostulantes}`}
                accentColor="emerald"
                icon={<Award className="h-4 w-4 text-[#10B981]" />}
                footer={
                  <span className="text-[#475569]">Fotografía definitiva de postulaciones</span>
                }
              />
              <KpiCard
                label="En lista de espera"
                value={String(ranking.totalListaDeEspera)}
                accentColor="blue"
                icon={<Trophy className="h-4 w-4 text-[#3B82F6]" />}
                footer={<span className="text-[#475569]">Trasladadas en orden de mérito</span>}
              />
              <KpiCard
                label="Monto comprometido en corte"
                value={formatearMonedaUsd(ranking.montoTotalDentroDeCupo)}
                unit="USD"
                accentColor="orange"
                icon={<Wallet className="h-4 w-4 text-[#F97316]" />}
                footer={<span className="text-[#475569]">Suma estimada dentro de cupo</span>}
              />
              <KpiCard
                label="Confirmación definitiva"
                value={formatearFechaCaracas(ranking.fechaConfirmacionRanking)}
                accentColor="slate"
                icon={<Lock className="h-4 w-4 text-[#0F172A]" />}
                footer={
                  <span className="text-[#475569]">
                    {ranking.fechaConfirmacionRanking
                      ? `${formatearHoraCaracas(ranking.fechaConfirmacionRanking)} · `
                      : ""}
                    <strong className="font-semibold text-[#0F172A]">
                      {resolverEtiquetaActorInterno(
                        ranking.confirmadoPorUsuarioId,
                        resolverNombreActor,
                      )}
                    </strong>
                  </span>
                }
              />
            </div>
          ) : disponibilidadProvisional !== null ? (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
              <KpiCard
                label="Cupos efectivos disponibles"
                value={String(disponibilidadProvisional.cuposDisponiblesEfectivos)}
                accentColor="orange"
                icon={<Award className="h-4 w-4 text-[#F97316]" />}
                footer={
                  <span className="text-[#475569]">
                    Convocatoria: <strong>{disponibilidadProvisional.cuposAsignadosConvocatoria}</strong>{" "}
                    · Programa: <strong>{disponibilidadProvisional.cuposDisponiblesPrograma}</strong>
                  </span>
                }
              />
              <KpiCard
                label="Presupuesto efectivo disponible"
                value={formatearMonedaUsd(disponibilidadProvisional.presupuestoDisponibleEfectivo)}
                unit={disponibilidadProvisional.moneda}
                accentColor="emerald"
                icon={<Wallet className="h-4 w-4 text-[#10B981]" />}
                footer={
                  <span className="text-[#475569]">
                    Bruto: <strong>{formatearMonedaUsd(disponibilidadProvisional.presupuestoDisponibleBruto)}</strong>{" "}
                    · Renovaciones:{" "}
                    <strong>
                      {formatearMonedaUsd(disponibilidadProvisional.presupuestoComprometidoRenovaciones)}
                    </strong>
                  </span>
                }
              />
              <KpiCard
                label="Dentro de cupo"
                value={String(ranking.totalDentroDeCupo)}
                unit={`de ${ranking.totalPostulantes}`}
                accentColor="blue"
                icon={<CheckCircle2 className="h-4 w-4 text-[#3B82F6]" />}
                footer={
                  <span className="text-[#475569]">
                    Monto estimado:{" "}
                    <strong className="text-[#0F172A]">
                      {formatearMonedaUsd(ranking.montoTotalDentroDeCupo)}
                    </strong>
                  </span>
                }
              />
              <KpiCard
                label="En lista de espera"
                value={String(ranking.totalListaDeEspera)}
                accentColor="slate"
                icon={<Trophy className="h-4 w-4 text-[#0F172A]" />}
                footer={
                  estadoRankingMeta ? (
                    <Badge variant={estadoRankingMeta.variant} dot>
                      Ranking {estadoRankingMeta.label}
                    </Badge>
                  ) : null
                }
              />
            </div>
          ) : (
            <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
              <KpiCard
                label="Dentro de cupo"
                value={String(ranking.totalDentroDeCupo)}
                unit={`de ${ranking.totalPostulantes}`}
                accentColor="emerald"
              />
              <KpiCard
                label="En lista de espera"
                value={String(ranking.totalListaDeEspera)}
                accentColor="blue"
              />
              <KpiCard
                label="Monto dentro de cupo"
                value={formatearMonedaUsd(ranking.montoTotalDentroDeCupo)}
                unit="USD"
                accentColor="orange"
              />
            </div>
          )}

          {mostrarPanelCasoLimite && (
            <section className="flex flex-col gap-4 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-5 sm:flex-row sm:items-center sm:justify-between">
              <div className="space-y-1.5">
                <div className="flex flex-wrap items-center gap-2">
                  <span className="inline-flex items-center gap-1.5 text-xs font-bold text-[#9A3412]">
                    <Scale className="h-4 w-4 text-[#EA580C]" />
                    Caso límite pendiente de resolución
                  </span>
                  {tipoCasoActivoMeta && (
                    <Badge variant={tipoCasoActivoMeta.variant}>{tipoCasoActivoMeta.label}</Badge>
                  )}
                </div>
                <p className="text-xs leading-relaxed text-[#7C2D12]">
                  Se detectaron{" "}
                  <strong>{ranking.postulacionesEnCasoLimiteActivo?.length ?? 0}</strong>{" "}
                  postulaciones en frontera disputando{" "}
                  <strong>{ranking.cuposDisponiblesEnCasoLimite ?? 0}</strong>{" "}
                  {(ranking.cuposDisponiblesEnCasoLimite ?? 0) === 1 ? "cupo" : "cupos"} y{" "}
                  <strong>{formatearMonedaUsd(ranking.presupuestoDisponibleEnCasoLimite)}</strong>{" "}
                  disponibles.
                  {ranking.puntajeEmpateEnLineaDeCorte !== null
                    ? ` Puntaje de empate: ${formatearPuntaje(ranking.puntajeEmpateEnLineaDeCorte)} pts.`
                    : ""}
                </p>
              </div>

              <PermissionGate permission="evaluaciones:consolidar">
                <button
                  type="button"
                  onClick={() => setModalCasoLimiteAbierto(true)}
                  className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                >
                  <Scale className="h-4 w-4" />
                  Resolver caso límite
                </button>
              </PermissionGate>
            </section>
          )}

          {!esConfirmado && ranking.tieneDecisionCasoLimiteInvalidaPorDisponibilidad && (
            <div
              role="alert"
              className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-xs text-[#991B1B]"
            >
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
              <span>
                La disponibilidad de cupos o presupuesto cambió tras una resolución previa de caso
                límite y actualmente no alcanza para confirmar la selección registrada.
              </span>
            </div>
          )}

          {!esConfirmado && ranking.tieneAdvertenciaDiscrepanciasEnCorte && (
            <div className="flex flex-col gap-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] px-4 py-3 text-xs text-[#92400E] sm:flex-row sm:items-center sm:justify-between">
              <div className="flex items-start gap-2.5">
                <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
                <span>
                  Hay <strong>{ranking.cantidadDiscrepanciasSinRevisarEnCorte}</strong>{" "}
                  {ranking.cantidadDiscrepanciasSinRevisarEnCorte === 1
                    ? "alerta de discrepancia sin revisar"
                    : "alertas de discrepancia sin revisar"}{" "}
                  en o adyacentes a la línea de corte. Revísalas en la pestaña de Consolidación o
                  confírmalas expresamente al cerrar el ranking.
                </span>
              </div>
              {onIrAConsolidacion && (
                <button
                  type="button"
                  onClick={onIrAConsolidacion}
                  className="inline-flex shrink-0 items-center gap-1.5 self-start rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB] sm:self-center"
                >
                  Ir a Consolidación
                  <ArrowRight className="h-3.5 w-3.5" />
                </button>
              )}
            </div>
          )}

          <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
              <div className="w-full sm:max-w-xs">
                <label
                  htmlFor="filtro-clasificacion-ranking"
                  className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]"
                >
                  <Filter className="h-3.5 w-3.5 text-[#64748B]" />
                  Clasificación de corte
                </label>
                <select
                  id="filtro-clasificacion-ranking"
                  value={filtroClasificacion}
                  onChange={(event) => {
                    setFiltroClasificacion(event.target.value as FiltroClasificacion);
                    setPagina(1);
                  }}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
                >
                  <option value="">Todas las clasificaciones</option>
                  <option value="DENTRO_DE_CUPO">Dentro de cupo</option>
                  <option value="LISTA_DE_ESPERA">Lista de espera</option>
                </select>
              </div>

              <div className="flex flex-col items-start gap-1.5 sm:items-end">
                <div className="flex flex-wrap items-center gap-2">
                  <button
                    type="button"
                    onClick={() => void cargarRanking()}
                    disabled={cargando}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
                  >
                    <RefreshCw
                      className={`h-3.5 w-3.5 text-[#F97316] ${cargando ? "animate-spin" : ""}`}
                    />
                    Actualizar
                  </button>

                  {!esConfirmado && (
                    <PermissionGate permission="evaluaciones:consolidar">
                      <button
                        type="button"
                        onClick={() => setModalConfirmarAbierto(true)}
                        disabled={confirmarDeshabilitado}
                        title={
                          bloqueoConfirmacionCasoLimite
                            ? "Resuelve primero el caso límite en la línea de corte"
                            : undefined
                        }
                        className={
                          bloqueoConfirmacionCasoLimite
                            ? "inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F1F5F9] px-4 py-2 text-xs font-semibold text-[#64748B] disabled:cursor-not-allowed"
                            : "inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-55"
                        }
                      >
                        <CheckCircle2 className="h-3.5 w-3.5" />
                        Confirmar ranking
                      </button>
                    </PermissionGate>
                  )}
                </div>

                {!esConfirmado && bloqueoConfirmacionCasoLimite && (
                  <PermissionGate permission="evaluaciones:consolidar">
                    <p className="text-[11px] font-medium text-[#9A3412]">
                      Resuelve primero el caso límite en la línea de corte
                    </p>
                  </PermissionGate>
                )}
              </div>
            </div>
          </section>

          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            {cargando ? (
              <div className="space-y-3 p-5">
                <Skeleton className="h-10 w-full rounded-lg" />
                <Skeleton className="h-12 w-full rounded-lg" />
                <Skeleton className="h-12 w-full rounded-lg" />
              </div>
            ) : elementos.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<Trophy className="h-5 w-5" />}
                  title="Sin postulaciones en el ranking"
                  description={
                    filtroClasificacion
                      ? "No hay postulaciones con la clasificación seleccionada en esta convocatoria."
                      : "Consolida las evaluaciones definitivas en la primera pestaña para generar el ranking."
                  }
                />
              </div>
            ) : (
              <>
                <div className="overflow-x-auto">
                  <table className="w-full min-w-[780px] border-collapse text-left text-xs">
                    <thead>
                      <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                        <th className="px-4 py-3">Posición</th>
                        <th className="px-4 py-3">Postulación</th>
                        <th className="px-4 py-3">Puntaje</th>
                        <th className="px-4 py-3">Monto estimado</th>
                        <th className="px-4 py-3">Clasificación</th>
                        <th className="px-4 py-3">Estado de corte y trazabilidad</th>
                      </tr>
                    </thead>
                    <tbody className="divide-y divide-[#F1F5F9]">
                      {elementos.map((el) => {
                        const clasificacionMeta = badgeClasificacionRanking(el.clasificacion);
                        const tipoCasoMeta = el.tipoCasoLimite
                          ? badgeTipoCasoLimite(el.tipoCasoLimite)
                          : null;

                        return (
                          <tr
                            key={el.resultadoConsolidadoId}
                            className={`transition-colors ${
                              el.empatadoEnLineaDeCorte
                                ? "bg-[#FFFBEB]/70 hover:bg-[#FEF3C7]/60"
                                : "hover:bg-[#F8FAFC]/80"
                            }`}
                          >
                            <td className="px-4 py-3.5 align-top">
                              <span className="inline-flex h-7 min-w-7 items-center justify-center rounded-lg bg-[#F1F5F9] px-2 font-display text-xs font-bold text-[#0F172A] tabular-nums">
                                #{el.posicionRanking}
                              </span>
                            </td>

                            <td className="px-4 py-3.5 align-top">
                              <div className="font-mono text-xs font-semibold text-[#0F172A]">
                                {resolverEtiquetaPostulacion(el.postulacionId, codigosPostulacion)}
                              </div>
                              <div className="mt-0.5 text-[11px] text-[#64748B]">
                                Consolidado el {formatearFechaHoraCaracas(el.fechaConsolidacion)}
                              </div>
                            </td>

                            <td className="px-4 py-3.5 align-top">
                              <span className="font-display text-sm font-bold text-[#0F172A] tabular-nums">
                                {formatearPuntaje(el.puntajeConsolidado)}
                              </span>
                              <span className="ml-1 text-[11px] text-[#64748B]">pts</span>
                            </td>

                            <td className="px-4 py-3.5 align-top font-semibold text-[#0F172A] tabular-nums">
                              {formatearMonedaUsd(el.montoEstimadoBeca)}
                            </td>

                            <td className="px-4 py-3.5 align-top">
                              <Badge variant={clasificacionMeta.variant} dot>
                                {clasificacionMeta.label}
                              </Badge>
                            </td>

                            <td className="px-4 py-3.5 align-top">
                              <div className="flex flex-wrap items-center gap-1.5">
                                {el.empatadoEnLineaDeCorte && (
                                  <Badge variant="warning" dot>
                                    Empate en corte
                                  </Badge>
                                )}

                                {el.afectaAdvertenciaDiscrepanciaEnCorte ? (
                                  <Badge variant="danger" dot>
                                    Discrepancia en corte
                                  </Badge>
                                ) : el.alertaDiscrepancia ? (
                                  <Badge variant={el.discrepanciaRevisada ? "success" : "warning"}>
                                    {el.discrepanciaRevisada
                                      ? "Discrepancia revisada"
                                      : "Discrepancia pendiente"}
                                  </Badge>
                                ) : null}

                                {el.excepcionEvaluadorUnico && (
                                  <Badge variant="info">
                                    <ShieldCheck className="h-3 w-3" />
                                    Evaluador único
                                  </Badge>
                                )}

                                {tipoCasoMeta && (
                                  <Badge variant={tipoCasoMeta.variant}>{tipoCasoMeta.label}</Badge>
                                )}

                                {el.casoLimiteResuelto && (
                                  <Badge
                                    variant={el.seleccionadoEnCasoLimite ? "success" : "neutral"}
                                  >
                                    {el.seleccionadoEnCasoLimite
                                      ? "Seleccionada en desempate"
                                      : "No seleccionada en desempate"}
                                  </Badge>
                                )}

                                {!el.empatadoEnLineaDeCorte &&
                                  !el.alertaDiscrepancia &&
                                  !el.excepcionEvaluadorUnico &&
                                  !tipoCasoMeta &&
                                  !el.casoLimiteResuelto && (
                                    <span className="text-[11px] text-[#94A3B8]">
                                      Sin observaciones
                                    </span>
                                  )}
                              </div>

                              {el.casoLimiteResuelto && el.justificacionDesempateCasoLimite && (
                                <p className="mt-1.5 text-[11px] leading-relaxed text-[#475569]">
                                  <strong className="font-semibold text-[#0F172A]">
                                    Decisión:
                                  </strong>{" "}
                                  {el.justificacionDesempateCasoLimite}
                                  {el.decididoPorUsuarioId
                                    ? ` · ${resolverEtiquetaActorInterno(el.decididoPorUsuarioId, resolverNombreActor)}`
                                    : ""}
                                  {el.fechaDecisionCasoLimite
                                    ? ` (${formatearFechaHoraCaracas(el.fechaDecisionCasoLimite)})`
                                    : ""}
                                </p>
                              )}
                            </td>
                          </tr>
                        );
                      })}
                    </tbody>
                  </table>
                </div>

                <Pagination
                  pagina={pagina}
                  tamanoPagina={TAMANO_PAGINA}
                  totalRegistros={totalElementos}
                  onChangePagina={setPagina}
                  etiquetaEntidad="postulaciones en ranking"
                />
              </>
            )}
          </section>

          <PermissionGate permission="evaluaciones:consolidar">
            <ResolverCasoLimiteModal
              open={modalCasoLimiteAbierto}
              convocatoriaId={convocatoriaId}
              ranking={ranking}
              codigosPostulacion={codigosPostulacion}
              onClose={() => setModalCasoLimiteAbierto(false)}
              onResuelto={manejarCasoLimiteResuelto}
            />
          </PermissionGate>

          <PermissionGate permission="evaluaciones:consolidar">
            <ConfirmarRankingModal
              open={modalConfirmarAbierto}
              convocatoriaId={convocatoriaId}
              ranking={ranking}
              codigosPostulacion={codigosPostulacion}
              onClose={() => setModalConfirmarAbierto(false)}
              onConfirmado={manejarRankingConfirmado}
            />
          </PermissionGate>
        </>
      ) : null}
    </div>
  );
}
