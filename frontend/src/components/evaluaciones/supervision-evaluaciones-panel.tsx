"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import {
  AlertOctagon,
  ClipboardList,
  History,
  RefreshCw,
  Search,
  ShieldAlert,
  ShieldCheck,
  Trash2,
} from "lucide-react";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorPostulacion } from "@/components/evaluacion/selector-postulacion";
import { useDirectorioUsuarios } from "@/components/evaluacion/use-directorio-usuarios";
import {
  badgeEstadoEvaluacion,
  formatearPuntaje,
  guardarPostulacionEnHistorialSupervision,
  leerHistorialSupervision,
  limpiarHistorialSupervision,
  type HistorialSupervisionItem,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerEvaluacionesPostulacion } from "@/lib/api/ms-pos/evaluaciones.service";
import { obtenerRubricaPorId } from "@/lib/api/ms-pos/rubricas.service";
import type {
  ConvocatoriaAuxiliarOption,
  CriterioEvaluacionDto,
  EvaluacionesPostulacionDto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora } from "@/lib/api/ms-prg/formatters";

export interface SupervisionEvaluacionesPanelProps {
  initialPostulacionId?: string;
  convocatoriasPorId: ReadonlyMap<string, ConvocatoriaAuxiliarOption>;
  onDeclararConflictoCoordinador?: (postulacionId: string) => void;
}

export function SupervisionEvaluacionesPanel({
  initialPostulacionId,
  convocatoriasPorId,
  onDeclararConflictoCoordinador,
}: SupervisionEvaluacionesPanelProps) {
  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const [postulacionInput, setPostulacionInput] = useState(initialPostulacionId ?? "");
  const [codigosPorPostulacion, setCodigosPorPostulacion] = useState<Record<string, string>>({});
  const [historial, setHistorial] = useState<HistorialSupervisionItem[]>([]);
  const [cargando, setCargando] = useState(false);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [resultado, setResultado] = useState<EvaluacionesPostulacionDto | null>(null);
  const [criteriosPorId, setCriteriosPorId] = useState<ReadonlyMap<string, CriterioEvaluacionDto>>(
    () => new Map(),
  );
  const cacheRubricasRef = useRef<Map<string, CriterioEvaluacionDto[]>>(new Map());

  useEffect(() => {
    const inicial = leerHistorialSupervision();
    setHistorial(inicial);
    const mapa: Record<string, string> = {};
    for (const item of inicial) {
      if (item.codigoPostulacion) {
        mapa[item.postulacionId.toLowerCase()] = item.codigoPostulacion;
      }
    }
    setCodigosPorPostulacion((prev) => ({ ...mapa, ...prev }));
  }, []);

  const resolverEtiquetaPostulacion = useCallback(
    (postulacionId: string): string => {
      const codigo = codigosPorPostulacion[postulacionId.trim().toLowerCase()];
      return textoVisible(codigo, referenciaVisible(postulacionId, "Postulación"));
    },
    [codigosPorPostulacion],
  );

  const cargarCriteriosBestEffort = useCallback(async (rubricaIds: readonly string[]) => {
    const distintos = Array.from(new Set(rubricaIds.filter(Boolean)));
    const faltantes = distintos.filter((id) => !cacheRubricasRef.current.has(id));

    if (faltantes.length > 0) {
      await Promise.allSettled(
        faltantes.map(async (rubricaId) => {
          try {
            const rubrica = await obtenerRubricaPorId(rubricaId);
            cacheRubricasRef.current.set(rubricaId, rubrica.criterios);
          } catch {
            // Degradación silenciosa: un supervisor puede no tener permiso de lectura de rúbricas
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

  const consultarPostulacion = useCallback(
    async (idBruto: string, codigoExplicito?: string) => {
      const limpio = idBruto.trim();
      if (!esGuidValido(limpio)) {
        setErrorValidacion(
          "Elige una postulación de la lista para consultar sus evaluaciones.",
        );
        return;
      }

      const codigoConocido =
        codigoExplicito?.trim() || codigosPorPostulacion[limpio.toLowerCase()] || undefined;
      if (codigoConocido) {
        setCodigosPorPostulacion((prev) => ({
          ...prev,
          [limpio.toLowerCase()]: codigoConocido,
        }));
      }

      setCargando(true);
      setErrorValidacion(null);
      setErrorApi(null);

      try {
        const data = await obtenerEvaluacionesPostulacion(limpio);
        setResultado(data);
        setPostulacionInput(data.postulacionId);
        setHistorial(
          guardarPostulacionEnHistorialSupervision(data.postulacionId, codigoConocido),
        );
        const rubricaIds = data.evaluaciones.map((ev) => ev.rubricaEvaluacionId);
        if (rubricaIds.length > 0) {
          await cargarCriteriosBestEffort(rubricaIds);
        } else {
          setCriteriosPorId(new Map());
        }
      } catch (err) {
        setErrorApi(err);
      } finally {
        setCargando(false);
      }
    },
    [cargarCriteriosBestEffort, codigosPorPostulacion],
  );

  useEffect(() => {
    if (initialPostulacionId && esGuidValido(initialPostulacionId)) {
      void consultarPostulacion(initialPostulacionId);
    }
  }, [initialPostulacionId, consultarPostulacion]);

  function manejarSubmit(event: FormEvent) {
    event.preventDefault();
    void consultarPostulacion(postulacionInput);
  }

  function manejarLimpiarHistorial() {
    limpiarHistorialSupervision();
    setHistorial([]);
  }

  return (
    <section className="space-y-5 rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
      <div className="flex flex-col gap-2 border-b border-[#F1F5F9] pb-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <span className="inline-flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            <ShieldCheck className="h-3.5 w-3.5" />
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <h2 className="mt-0.5 font-display text-lg font-bold text-[#0F172A]">
            Supervisión de Evaluaciones Definitivas e Invalidadas
          </h2>
          <p className="mt-0.5 text-xs text-[#64748B]">
            Consulta las evaluaciones enviadas definitivamente o invalidadas por conflicto de
            interés para una postulación específica. Los borradores en curso permanecen privados.
          </p>
        </div>
      </div>

      <form onSubmit={manejarSubmit} className="space-y-3">
        <div className="flex flex-col gap-3 sm:flex-row sm:items-end">
          <div className="flex-1">
            <SelectorPostulacion
              id="supervision-postulacion-id"
              valorId={postulacionInput}
              deshabilitado={cargando}
              historialReciente={historial}
              etiqueta="Postulación"
              placeholder="Busca por código de postulación..."
              onCambiar={(nuevoId, postulacion) => {
                setPostulacionInput(nuevoId);
                setErrorValidacion(null);
                if (postulacion) {
                  setCodigosPorPostulacion((prev) => ({
                    ...prev,
                    [postulacion.id.toLowerCase()]: postulacion.codigoPostulacion,
                  }));
                  void consultarPostulacion(postulacion.id, postulacion.codigoPostulacion);
                }
              }}
            />
          </div>

          <button
            type="submit"
            disabled={cargando}
            className="inline-flex h-9.5 items-center justify-center gap-2 rounded-lg bg-[#0F172A] px-4 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B] disabled:opacity-60"
          >
            <Search className="h-3.5 w-3.5" />
            {cargando ? "Consultando..." : "Consultar evaluaciones"}
          </button>

          {resultado && (
            <>
              <button
                type="button"
                onClick={() => void consultarPostulacion(resultado.postulacionId)}
                disabled={cargando}
                className="inline-flex h-9.5 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
              >
                <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
                Actualizar
              </button>
              {onDeclararConflictoCoordinador && (
                <button
                  type="button"
                  disabled={cargando}
                  onClick={() => onDeclararConflictoCoordinador(resultado.postulacionId)}
                  className="inline-flex h-9.5 items-center justify-center gap-1.5 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 text-xs font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEE2E2] disabled:opacity-60"
                >
                  <ShieldAlert className="h-3.5 w-3.5" />
                  Declarar conflicto
                </button>
              )}
            </>
          )}
        </div>

        {errorValidacion && (
          <p className="text-xs font-medium text-[#D97706]">{errorValidacion}</p>
        )}
      </form>

      {historial.length > 0 && (
        <div className="border-t border-[#F1F5F9] pt-3">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#475569]">
              <History className="h-3.5 w-3.5 text-[#F97316]" />
              Postulaciones consultadas recientemente ({historial.length})
            </span>
            <button
              type="button"
              onClick={manejarLimpiarHistorial}
              className="inline-flex items-center gap-1 text-[11px] font-medium text-[#64748B] transition-colors hover:text-[#DC2626]"
            >
              <Trash2 className="h-3 w-3" />
              Limpiar historial
            </button>
          </div>
          <div className="mt-2 flex flex-wrap gap-2">
            {historial.map((item) => {
              const activa =
                resultado?.postulacionId.toLowerCase() === item.postulacionId.toLowerCase();
              return (
                <button
                  key={item.postulacionId}
                  type="button"
                  onClick={() => void consultarPostulacion(item.postulacionId, item.codigoPostulacion)}
                  className={`inline-flex items-center gap-2 rounded-lg border px-3 py-1.5 text-xs transition-colors ${
                    activa
                      ? "border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#9A3412]"
                      : "border-[#E2E8F0] bg-[#F8FAFC] text-[#334155] hover:border-[#CBD5E1] hover:bg-white"
                  }`}
                >
                  <span className="font-mono">
                    {textoVisible(item.codigoPostulacion, referenciaVisible(item.postulacionId, "Postulación"))}
                  </span>
                  <span className="text-[10px] text-[#94A3B8]">
                    {formatearFechaHora(item.consultadoEn)}
                  </span>
                </button>
              );
            })}
          </div>
        </div>
      )}

      <ProblemAlert
        error={errorApi}
        onDismiss={() => setErrorApi(null)}
        ocultarMetadatosTecnicos
      />

      {cargando && (
        <div className="space-y-3">
          <Skeleton className="h-24 w-full rounded-xl" />
          <Skeleton className="h-40 w-full rounded-xl" />
        </div>
      )}

      {!cargando && !resultado && (
        <EmptyState
          icon={<ClipboardList className="h-5 w-5 text-[#F97316]" />}
          title="Ninguna postulación consultada"
          description="Elige una postulación por su código o selecciona una consulta reciente para revisar sus evaluaciones definitivas e invalidadas."
        />
      )}

      {!cargando && resultado && resultado.evaluaciones.length === 0 && (
        <EmptyState
          icon={<ClipboardList className="h-5 w-5 text-[#94A3B8]" />}
          title="Sin evaluaciones enviadas o invalidadas"
          description="Esta postulación aún no registra Evaluaciones Definitivas ni invalidadas por conflicto. Los borradores en curso permanecen privados hasta su envío definitivo."
        />
      )}

      {!cargando && resultado && resultado.evaluaciones.length > 0 && (
        <div className="space-y-4">
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs">
            <span className="text-[#475569]">
              <strong className="text-[#0F172A]">Referencia de la postulación:</strong>{" "}
              <code className="rounded bg-white px-1.5 py-0.5 font-mono text-[11px] text-[#0F172A]">
                {resolverEtiquetaPostulacion(resultado.postulacionId)}
              </code>
            </span>
            <Badge variant="primary">
              {resultado.evaluaciones.length}{" "}
              {resultado.evaluaciones.length === 1
                ? "evaluación registrada"
                : "evaluaciones registradas"}
            </Badge>
          </div>

          {resultado.evaluaciones.map((ev) => {
            const badge = badgeEstadoEvaluacion(ev.estado);
            const convocatoria = convocatoriasPorId.get(ev.convocatoriaId);
            const nombreEvaluador = obtenerNombrePorSubjectId(ev.evaluadorId);
            return (
              <article
                key={ev.id}
                className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-2xs"
              >
                <div className="flex flex-wrap items-start justify-between gap-3 border-b border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3.5">
                  <div className="space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <Badge variant={badge.variant} dot>
                        {badge.label}
                      </Badge>
                      <span className="text-xs text-[#475569]">
                        <strong className="text-[#0F172A]">Evaluador:</strong>{" "}
                        {nombreEvaluador ? (
                          <span className="font-semibold text-[#0F172A]">{nombreEvaluador}</span>
                        ) : (
                          <code className="font-mono text-[11px]">
                            {referenciaVisible(ev.evaluadorId, "Evaluador")}
                          </code>
                        )}
                      </span>
                      <span className="text-xs text-[#475569]">
                        <strong className="text-[#0F172A]">Convocatoria:</strong>{" "}
                        {convocatoria
                          ? `${convocatoria.codigo} — ${convocatoria.nombre}`
                          : referenciaVisible(ev.convocatoriaId, "Convocatoria")}
                      </span>
                    </div>
                    <div className="flex flex-wrap items-center gap-x-4 gap-y-1 text-[11px] text-[#64748B]">
                      <span>Inicio: {formatearFechaHora(ev.fechaInicio)}</span>
                      <span>
                        Envío definitivo:{" "}
                        {ev.fechaEnvio ? formatearFechaHora(ev.fechaEnvio) : "Sin fecha de envío"}
                      </span>
                    </div>
                  </div>

                  <div className="text-right">
                    <span className="block text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                      Puntaje ponderado
                    </span>
                    <span className="font-display text-lg font-bold text-[#0F172A] tabular-nums">
                      {ev.puntajeTotalPonderado !== null
                        ? `${formatearPuntaje(ev.puntajeTotalPonderado)} / 100.00`
                        : "Sin puntaje definitivo"}
                    </span>
                  </div>
                </div>

                <div className="space-y-3 p-4">
                  {ev.motivoInvalidacion && (
                    <div className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-xs text-[#991B1B]">
                      <AlertOctagon className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
                      <div>
                        <p className="font-semibold">
                          Evaluación invalidada por Conflicto de Interés
                        </p>
                        <p className="mt-1 whitespace-pre-wrap leading-relaxed">
                          {ev.motivoInvalidacion}
                        </p>
                      </div>
                    </div>
                  )}

                  {ev.comentariosGenerales && (
                    <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
                      <p className="font-semibold text-[#0F172A]">Comentarios generales</p>
                      <p className="mt-1 whitespace-pre-wrap leading-relaxed text-[#475569]">
                        {ev.comentariosGenerales}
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
                        {ev.calificaciones.map((cal, idx) => {
                          const criterio = criteriosPorId.get(cal.criterioEvaluacionId);
                          return (
                            <tr key={cal.id}>
                              <td className="px-3.5 py-2.5">
                                <p className="font-semibold text-[#0F172A]">
                                  {criterio ? criterio.nombre : `Criterio #${idx + 1}`}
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
            );
          })}
        </div>
      )}
    </section>
  );
}
