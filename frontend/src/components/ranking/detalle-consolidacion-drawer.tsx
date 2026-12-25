"use client";

import { useEffect, useState } from "react";
import { AlertTriangle, CheckCircle2, ClipboardList, ShieldCheck, UserCheck } from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import {
  badgeClasificacionRanking,
  badgeEstadoRanking,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import {
  formatearFechaHoraCaracas,
  formatearMonedaUsd,
  formatearPuntaje,
  humanizarErrorRanking,
  resolverEtiquetaActorInterno,
  resolverEtiquetaPostulacion,
} from "@/components/ranking/ranking-utils";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerDetalleResultadoConsolidado } from "@/lib/api/ms-pos/consolidacion-ranking.service";
import type {
  DetalleResultadoConsolidadoDto,
  ResultadoConsolidadoDto,
} from "@/lib/api/ms-pos/types";

export interface DetalleConsolidacionDrawerProps {
  open: boolean;
  postulacionId: string | null;
  onClose: () => void;
  codigosPostulacion: ReadonlyMap<string, string>;
  resolverNombreActor: (id?: string | null) => string | null;
  onSolicitarRevisarDiscrepancia?: (resultado: ResultadoConsolidadoDto) => void;
  versionRefresco?: number;
}

export function DetalleConsolidacionDrawer({
  open,
  postulacionId,
  onClose,
  codigosPostulacion,
  resolverNombreActor,
  onSolicitarRevisarDiscrepancia,
  versionRefresco = 0,
}: DetalleConsolidacionDrawerProps) {
  const [detalle, setDetalle] = useState<DetalleResultadoConsolidadoDto | null>(null);
  const [cargando, setCargando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open || !postulacionId) {
      setDetalle(null);
      setError(null);
      setCargando(false);
      return;
    }

    const controller = new AbortController();
    setCargando(true);
    setError(null);

    obtenerDetalleResultadoConsolidado(postulacionId, controller.signal)
      .then((respuesta) => {
        if (!controller.signal.aborted) {
          setDetalle(respuesta);
        }
      })
      .catch((err) => {
        if (!controller.signal.aborted) {
          setError(err);
          setDetalle(null);
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setCargando(false);
        }
      });

    return () => {
      controller.abort();
    };
  }, [open, postulacionId, versionRefresco]);

  const etiquetaPostulacion = postulacionId
    ? resolverEtiquetaPostulacion(postulacionId, codigosPostulacion)
    : "Postulación";

  const estadoRankingMeta = detalle ? badgeEstadoRanking(detalle.estadoConfirmacionRanking) : null;
  const clasificacionMeta =
    detalle && detalle.clasificacion ? badgeClasificacionRanking(detalle.clasificacion) : null;

  const puedeRevisarDiscrepanciaEnDrawer = Boolean(
    detalle &&
      detalle.alertaDiscrepancia &&
      !detalle.discrepanciaRevisada &&
      detalle.estadoConfirmacionRanking === "PROVISIONAL" &&
      onSolicitarRevisarDiscrepancia,
  );

  return (
    <Drawer
      open={open}
      onClose={onClose}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Detalle de Resultado Consolidado"
      subtitle={`Postulación ${etiquetaPostulacion}`}
      footer={
        <>
          {puedeRevisarDiscrepanciaEnDrawer && detalle && onSolicitarRevisarDiscrepancia && (
            <PermissionGate permission="evaluaciones:consolidar">
              <button
                type="button"
                onClick={() => onSolicitarRevisarDiscrepancia(detalle)}
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
              >
                <AlertTriangle className="h-3.5 w-3.5" />
                Revisar discrepancia
              </button>
            </PermissionGate>
          )}
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
          >
            Cerrar
          </button>
        </>
      }
    >
      {cargando && (
        <div className="space-y-4">
          <Skeleton className="h-20 w-full rounded-xl" />
          <Skeleton className="h-28 w-full rounded-xl" />
          <Skeleton className="h-24 w-full rounded-xl" />
        </div>
      )}

      {!cargando && error ? (
        <ProblemAlert error={humanizarErrorRanking(error, codigosPostulacion)} />
      ) : null}

      {!cargando && !error && !detalle && (
        <EmptyState
          icon={<ClipboardList className="h-5 w-5" />}
          title="Sin información de consolidación"
          description="No se encontraron datos de consolidación para esta postulación."
        />
      )}

      {!cargando && !error && detalle && (
        <div className="space-y-5">
          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="font-mono text-xs font-semibold text-[#0F172A]">
                {etiquetaPostulacion}
              </span>
              <div className="flex flex-wrap items-center gap-1.5">
                {estadoRankingMeta && (
                  <Badge variant={estadoRankingMeta.variant} dot>
                    {estadoRankingMeta.label}
                  </Badge>
                )}
                {clasificacionMeta && (
                  <Badge variant={clasificacionMeta.variant}>{clasificacionMeta.label}</Badge>
                )}
              </div>
            </div>

            <div className="mt-4 grid grid-cols-2 gap-3 text-xs">
              <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
                <span className="text-[11px] font-medium text-[#64748B]">Puntaje consolidado</span>
                <p className="mt-1 font-display text-xl font-bold text-[#0F172A] tabular-nums">
                  {formatearPuntaje(detalle.puntajeConsolidado)}{" "}
                  <span className="font-sans text-xs font-normal text-[#64748B]">pts</span>
                </p>
              </div>
              <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
                <span className="text-[11px] font-medium text-[#64748B]">
                  Evaluaciones definitivas
                </span>
                <p className="mt-1 font-display text-xl font-bold text-[#0F172A] tabular-nums">
                  {detalle.cantidadEvaluacionesValidas}
                </p>
              </div>
              <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
                <span className="text-[11px] font-medium text-[#64748B]">
                  Diferencia / Umbral
                </span>
                <p className="mt-1 font-semibold text-[#0F172A] tabular-nums">
                  {formatearPuntaje(detalle.diferenciaEntreEvaluadores)} pts{" "}
                  <span className="font-normal text-[#64748B]">
                    (umbral {formatearPuntaje(detalle.umbralDiscrepanciaAplicado)})
                  </span>
                </p>
              </div>
              <div className="rounded-lg border border-[#E2E8F0] bg-white p-3">
                <span className="text-[11px] font-medium text-[#64748B]">
                  Fecha de consolidación
                </span>
                <p className="mt-1 font-medium text-[#0F172A]">
                  {formatearFechaHoraCaracas(detalle.fechaConsolidacion)}
                </p>
              </div>
            </div>

            {detalle.montoEstimadoBeca !== null && (
              <div className="mt-3 flex items-center justify-between rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs">
                <span className="text-[#64748B]">Monto estimado de beca</span>
                <span className="font-semibold text-[#0F172A] tabular-nums">
                  {formatearMonedaUsd(detalle.montoEstimadoBeca)}
                </span>
              </div>
            )}
          </div>

          {detalle.excepcionEvaluadorUnico && (
            <section className="rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] p-4 text-xs text-[#1E3A8A]">
              <div className="flex items-center gap-2 font-semibold">
                <ShieldCheck className="h-4 w-4 shrink-0 text-[#2563EB]" />
                <span>Excepción de Evaluador Único autorizada</span>
              </div>
              {detalle.justificacionEvaluadorUnico && (
                <p className="mt-2 leading-relaxed text-[#1E40AF]">
                  {detalle.justificacionEvaluadorUnico}
                </p>
              )}
              <p className="mt-2 text-[11px] text-[#3B82F6]">
                Autorizado por:{" "}
                <strong className="font-semibold text-[#1E3A8A]">
                  {resolverEtiquetaActorInterno(
                    detalle.autorizadorExcepcionId,
                    resolverNombreActor,
                  )}
                </strong>
              </p>
            </section>
          )}

          {detalle.alertaDiscrepancia && (
            <section
              className={`rounded-xl border p-4 text-xs ${
                detalle.discrepanciaRevisada
                  ? "border-[#BBF7D0] bg-[#F0FDF4] text-[#166534]"
                  : "border-[#FDE68A] bg-[#FEF3C7] text-[#92400E]"
              }`}
            >
              <div className="flex items-center gap-2 font-semibold">
                {detalle.discrepanciaRevisada ? (
                  <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
                ) : (
                  <AlertTriangle className="h-4 w-4 shrink-0 text-[#D97706]" />
                )}
                <span>
                  {detalle.discrepanciaRevisada
                    ? "Discrepancia revisada"
                    : "Alerta de discrepancia pendiente de revisión"}
                </span>
              </div>
              {detalle.discrepanciaRevisada ? (
                <div className="mt-2 space-y-1.5">
                  {detalle.comentarioRevisionDiscrepancia && (
                    <p className="leading-relaxed">{detalle.comentarioRevisionDiscrepancia}</p>
                  )}
                  <p className="text-[11px] opacity-85">
                    Revisado por{" "}
                    <strong className="font-semibold">
                      {resolverEtiquetaActorInterno(
                        detalle.revisadoPorUsuarioId,
                        resolverNombreActor,
                      )}
                    </strong>{" "}
                    · {formatearFechaHoraCaracas(detalle.fechaRevisionDiscrepancia)}
                  </p>
                </div>
              ) : (
                <p className="mt-1.5 leading-relaxed">
                  La diferencia entre evaluadores ({formatearPuntaje(detalle.diferenciaEntreEvaluadores)}{" "}
                  pts) supera el umbral configurado ({formatearPuntaje(detalle.umbralDiscrepanciaAplicado)}{" "}
                  pts).
                </p>
              )}
            </section>
          )}

          <section className="space-y-3">
            <div className="flex items-center justify-between">
              <h3 className="font-display text-sm font-semibold text-[#0F172A]">
                Evaluaciones definitivas individuales
              </h3>
              <span className="text-xs text-[#64748B]">
                {detalle.evaluaciones.length}{" "}
                {detalle.evaluaciones.length === 1 ? "evaluación" : "evaluaciones"}
              </span>
            </div>

            {detalle.evaluaciones.length === 0 ? (
              <EmptyState
                icon={<UserCheck className="h-5 w-5" />}
                title="Sin evaluaciones definitivas listadas"
                description="No hay notas individuales definitivas asociadas a este resultado consolidado."
              />
            ) : (
              <div className="space-y-2.5">
                {detalle.evaluaciones.map((nota, indice) => (
                  <article
                    key={nota.evaluacionId}
                    className="rounded-xl border border-[#E2E8F0] bg-white p-3.5 shadow-2xs"
                  >
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0">
                        <p className="text-xs font-semibold text-[#0F172A]">
                          {resolverEtiquetaActorInterno(nota.evaluadorId, resolverNombreActor)}
                        </p>
                        <p className="mt-0.5 text-[11px] text-[#64748B]">
                          Evaluación #{indice + 1} · Enviada el{" "}
                          {formatearFechaHoraCaracas(nota.fechaEnvio)}
                        </p>
                      </div>
                      <Badge variant="primary" className="tabular-nums">
                        {formatearPuntaje(nota.puntajeTotalPonderado)} pts
                      </Badge>
                    </div>
                    <p className="mt-2.5 rounded-lg bg-[#F8FAFC] px-3 py-2 text-xs leading-relaxed text-[#475569]">
                      {nota.comentariosGenerales?.trim()
                        ? nota.comentariosGenerales
                        : "Sin comentarios generales registrados."}
                    </p>
                  </article>
                ))}
              </div>
            )}
          </section>
        </div>
      )}
    </Drawer>
  );
}
