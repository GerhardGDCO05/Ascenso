"use client";

import { referenciaVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useRef, useState } from "react";
import { Clock, EyeOff, RefreshCw, ShieldCheck, Users } from "lucide-react";
import {
  etiquetaEstadoEvaluacion,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import {
  clasificarErrorCoevaluadores,
  formatearPuntaje,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerCoevaluadoresPostulacion } from "@/lib/api/ms-pos/evaluaciones.service";
import { obtenerRubricaPorId } from "@/lib/api/ms-pos/rubricas.service";
import type {
  CriterioEvaluacionDto,
  EvaluacionesCoevaluadoresPostulacionDto,
} from "@/lib/api/ms-pos/types";
import { formatearFechaHora } from "@/lib/api/ms-prg/formatters";

export interface CoevaluadoresPanelProps {
  open: boolean;
  postulacionId: string | null;
  etiquetaConvocatoria?: string;
  onClose: () => void;
}

export function CoevaluadoresPanel({
  open,
  postulacionId,
  etiquetaConvocatoria,
  onClose,
}: CoevaluadoresPanelProps) {
  const [cargando, setCargando] = useState(false);
  const [datos, setDatos] = useState<EvaluacionesCoevaluadoresPostulacionDto | null>(null);
  const [estadoNeutro, setEstadoNeutro] = useState<"PERIODO_ABIERTO" | "CONFIDENCIAL" | null>(
    null,
  );
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [criteriosPorId, setCriteriosPorId] = useState<ReadonlyMap<string, CriterioEvaluacionDto>>(
    () => new Map(),
  );
  const cacheRubricasRef = useRef<Map<string, CriterioEvaluacionDto[]>>(new Map());

  const cargarCriteriosRubricas = useCallback(async (rubricaIds: readonly string[]) => {
    const distintos = Array.from(new Set(rubricaIds.filter(Boolean)));
    const faltantes = distintos.filter((id) => !cacheRubricasRef.current.has(id));

    if (faltantes.length > 0) {
      await Promise.allSettled(
        faltantes.map(async (rubricaId) => {
          try {
            const rubrica = await obtenerRubricaPorId(rubricaId);
            cacheRubricasRef.current.set(rubricaId, rubrica.criterios);
          } catch {
            // Degradación limpia best-effort sin interrumpir la vista
          }
        }),
      );
    }

    const mapa = new Map<string, CriterioEvaluacionDto>();
    for (const rubricaId of distintos) {
      const criterios = cacheRubricasRef.current.get(rubricaId) ?? [];
      for (const criterio of criterios) {
        mapa.set(criterio.id, criterio);
      }
    }
    setCriteriosPorId(mapa);
  }, []);

  const consultar = useCallback(async () => {
    if (!postulacionId) return;
    setCargando(true);
    setDatos(null);
    setEstadoNeutro(null);
    setErrorApi(null);

    try {
      const resultado = await obtenerCoevaluadoresPostulacion(postulacionId);
      setDatos(resultado);
      const rubricaIds = resultado.evaluaciones.map((ev) => ev.rubricaEvaluacionId);
      if (rubricaIds.length > 0) {
        await cargarCriteriosRubricas(rubricaIds);
      }
    } catch (err) {
      const clasificacion = clasificarErrorCoevaluadores(err);
      if (clasificacion === "PERIODO_ABIERTO" || clasificacion === "CONFIDENCIAL") {
        setEstadoNeutro(clasificacion);
      } else {
        setErrorApi(err);
      }
    } finally {
      setCargando(false);
    }
  }, [postulacionId, cargarCriteriosRubricas]);

  useEffect(() => {
    if (open && postulacionId) {
      void consultar();
    }
  }, [open, postulacionId, consultar]);

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Evaluaciones de Coevaluadores"
      subtitle={
        postulacionId
          ? `${referenciaVisible(postulacionId, "Postulación")}${
              etiquetaConvocatoria ? ` · ${etiquetaConvocatoria}` : ""
            }`
          : undefined
      }
      maxWidthClass="max-w-3xl"
      footer={
        <div className="flex w-full items-center justify-between gap-2">
          <button
            type="button"
            onClick={() => void consultar()}
            disabled={cargando}
            className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Reintentar consulta
          </button>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg bg-[#0F172A] px-4 py-2 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B]"
          >
            Cerrar
          </button>
        </div>
      }
    >
      <div className="space-y-4">
        <div className="flex items-start gap-2.5 rounded-xl border border-[#DBEAFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E40AF]">
          <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
          <p className="leading-relaxed">
            Por confidencialidad del comité, las evaluaciones de pares se muestran de forma{" "}
            <strong>anonimizada</strong> únicamente después del cierre formal del periodo de
            revisión, sin revelar la identidad de cada coevaluador ni datos personales del
            postulante.
          </p>
        </div>

        {cargando && (
          <div className="space-y-3">
            <Skeleton className="h-16 w-full rounded-xl" />
            <Skeleton className="h-44 w-full rounded-xl" />
          </div>
        )}

        {!cargando && estadoNeutro === "PERIODO_ABIERTO" && (
          <div
            role="status"
            className="rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-5 text-sm text-[#9A3412]"
          >
            <div className="flex items-start gap-3">
              <span className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-white text-[#EA580C] shadow-2xs">
                <Clock className="h-5 w-5" />
              </span>
              <div className="space-y-1">
                <h3 className="font-display text-sm font-bold text-[#9A3412]">
                  Periodo de revisión aún abierto
                </h3>
                <p className="text-xs leading-relaxed text-[#9A3412]/90">
                  Las calificaciones de tus coevaluadores permanecen ocultas mientras la ventana de
                  evaluación de la convocatoria continúe abierta, con el fin de preservar la
                  independencia del criterio. Podrás consultarlas automáticamente tras el cierre
                  formal del periodo de revisión.
                </p>
              </div>
            </div>
          </div>
        )}

        {!cargando && estadoNeutro === "CONFIDENCIAL" && (
          <div
            role="status"
            className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-5 text-sm text-[#334155]"
          >
            <div className="flex items-start gap-3">
              <span className="mt-0.5 flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-white text-[#475569] shadow-2xs">
                <EyeOff className="h-5 w-5" />
              </span>
              <div className="space-y-1">
                <h3 className="font-display text-sm font-bold text-[#0F172A]">
                  Evaluaciones de pares no disponibles por confidencialidad
                </h3>
                <p className="text-xs leading-relaxed text-[#475569]">
                  No cuentas con una asignación vigente activa para visualizar evaluaciones de
                  coevaluadores sobre esta postulación, o tu asignación fue reasignada por
                  conflicto de interés.
                </p>
              </div>
            </div>
          </div>
        )}

        {!cargando && errorApi !== null && (
          <ProblemAlert error={errorApi} ocultarMetadatosTecnicos />
        )}

        {!cargando && datos && (
          <div className="space-y-4">
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs">
              <span className="text-[#475569]">
                <strong className="text-[#0F172A]">Cierre del periodo de revisión:</strong>{" "}
                {formatearFechaHora(datos.fechaCierreRevision)}
              </span>
              <Badge variant="info">
                {datos.evaluaciones.length}{" "}
                {datos.evaluaciones.length === 1 ? "coevaluador" : "coevaluadores"}
              </Badge>
            </div>

            {datos.evaluaciones.length === 0 ? (
              <EmptyState
                icon={<Users className="h-5 w-5 text-[#94A3B8]" />}
                title="Sin evaluaciones definitivas de coevaluadores"
                description="Ningún otro evaluador asignado a esta postulación registró una Evaluación Definitiva al cierre del periodo de revisión."
              />
            ) : (
              <div className="space-y-4">
                {datos.evaluaciones.map((evaluacion, indice) => (
                  <article
                    key={evaluacion.evaluacionId}
                    className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-2xs"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                      <div className="flex items-center gap-2.5">
                        <span className="font-display text-sm font-bold text-[#0F172A]">
                          Coevaluador {indice + 1}
                        </span>
                        <Badge variant="success" dot>
                          {etiquetaEstadoEvaluacion("ENVIADA_DEFINITIVA")}
                        </Badge>
                      </div>
                      <div className="flex items-center gap-3 text-xs">
                        <span className="text-[#64748B]">
                          Enviada: {formatearFechaHora(evaluacion.fechaEnvio)}
                        </span>
                        <span className="rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1 font-display text-sm font-bold text-[#EA580C] tabular-nums">
                          {formatearPuntaje(evaluacion.puntajeTotalPonderado)} / 100.00
                        </span>
                      </div>
                    </div>

                    <div className="space-y-3 p-4">
                      {evaluacion.comentariosGenerales && (
                        <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
                          <p className="font-semibold text-[#0F172A]">Comentarios generales</p>
                          <p className="mt-1 whitespace-pre-wrap leading-relaxed text-[#475569]">
                            {evaluacion.comentariosGenerales}
                          </p>
                        </div>
                      )}

                      <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
                        <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-xs">
                          <thead className="bg-[#F8FAFC] text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                            <tr>
                              <th className="px-3.5 py-2.5">Criterio de Evaluación</th>
                              <th className="px-3.5 py-2.5 text-right">Puntaje</th>
                              <th className="px-3.5 py-2.5">Comentario</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-[#F1F5F9]">
                            {evaluacion.calificaciones.map((cal, idxCal) => {
                              const criterio = criteriosPorId.get(cal.criterioEvaluacionId);
                              return (
                                <tr key={cal.id}>
                                  <td className="px-3.5 py-2.5">
                                    <p className="font-semibold text-[#0F172A]">
                                      {criterio ? criterio.nombre : `Criterio #${idxCal + 1}`}
                                    </p>
                                    {criterio ? (
                                      <p className="text-[11px] text-[#64748B]">
                                        Peso: {criterio.pesoPorcentual.toFixed(2)}% · Escala{" "}
                                        {formatearPuntaje(criterio.puntajeMinimo)}–
                                        {formatearPuntaje(criterio.puntajeMaximo)}
                                      </p>
                                    ) : (
                                      <p className="font-mono text-[10px] text-[#94A3B8]">
                                        {referenciaVisible(cal.criterioEvaluacionId, "Criterio")}
                                      </p>
                                    )}
                                  </td>
                                  <td className="px-3.5 py-2.5 text-right font-semibold text-[#0F172A] tabular-nums">
                                    {formatearPuntaje(cal.puntajeAsignado)}
                                  </td>
                                  <td className="px-3.5 py-2.5 text-[#475569]">
                                    {cal.comentario ? (
                                      <span className="whitespace-pre-wrap">{cal.comentario}</span>
                                    ) : (
                                      <span className="text-[#94A3B8]">Sin comentario</span>
                                    )}
                                  </td>
                                </tr>
                              );
                            })}
                          </tbody>
                        </table>
                      </div>
                    </div>
                  </article>
                ))}
              </div>
            )}
          </div>
        )}
      </div>
    </Modal>
  );
}
