"use client";

import { referenciaVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState } from "react";
import {
  AlertTriangle,
  CheckCircle2,
  ClipboardCheck,
  Info,
  Lock,
  Save,
  Send,
  ShieldAlert,
  Users,
} from "lucide-react";
import { esAsignacionHabilitadaParaDeclararConflicto } from "@/components/conflictos-interes/conflictos-utils";
import {
  etiquetaEstadoRubrica,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { ConfirmarEnvioModal } from "@/components/evaluaciones/confirmar-envio-modal";
import {
  LONGITUD_MAXIMA_COMENTARIO_CRITERIO,
  LONGITUD_MAXIMA_COMENTARIOS_GENERALES,
  badgeEstadoEvaluacion,
  calcularPuntajePonderadoEstimado,
  esEvaluacionNoEncontrada,
  esEvaluacionSoloLectura,
  formatearPuntaje,
  validarComentarioCriterio,
  validarComentariosGenerales,
  validarPuntajeCriterio,
  type ObjetivoCalificacion,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  enviarEvaluacionDefinitiva,
  guardarBorradorEvaluacion,
  obtenerEvaluacionPorAsignacion,
} from "@/lib/api/ms-pos/evaluaciones.service";
import { obtenerRubricaPorId } from "@/lib/api/ms-pos/rubricas.service";
import type {
  CalificacionCriterioRequest,
  EvaluacionDto,
  GuardarBorradorEvaluacionRequest,
  RubricaDto,
} from "@/lib/api/ms-pos/types";
import { formatearFechaHora } from "@/lib/api/ms-prg/formatters";

interface EntradaCriterioFormulario {
  puntajeTexto: string;
  comentario: string;
}

export interface CalificacionDrawerProps {
  open: boolean;
  objetivo: ObjetivoCalificacion | null;
  etiquetaConvocatoria?: string;
  bloqueoCierreExterno?: boolean;
  onClose: () => void;
  onEvaluacionActualizada: (evaluacion: EvaluacionDto) => void;
  onVerCoevaluadores: (postulacionId: string) => void;
  onDeclararConflicto?: (objetivo: ObjetivoCalificacion) => void;
}

export function CalificacionDrawer({
  open,
  objetivo,
  etiquetaConvocatoria,
  bloqueoCierreExterno = false,
  onClose,
  onEvaluacionActualizada,
  onVerCoevaluadores,
  onDeclararConflicto,
}: CalificacionDrawerProps) {
  const [cargando, setCargando] = useState(false);
  const [evaluacion, setEvaluacion] = useState<EvaluacionDto | null>(null);
  const [sinBorradorAun, setSinBorradorAun] = useState(false);
  const [rubrica, setRubrica] = useState<RubricaDto | null>(null);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);

  const [entradasPorCriterio, setEntradasPorCriterio] = useState<
    Record<string, EntradaCriterioFormulario>
  >({});
  const [comentariosGenerales, setComentariosGenerales] = useState("");

  const [guardando, setGuardando] = useState(false);
  const [errorGuardado, setErrorGuardado] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [modalEnvioAbierto, setModalEnvioAbierto] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [errorEnvio, setErrorEnvio] = useState<unknown>(null);

  const hidratarFormulario = useCallback(
    (rubricaCargada: RubricaDto | null, evaluacionCargada: EvaluacionDto | null) => {
      const calificacionesPorCriterio = new Map(
        (evaluacionCargada?.calificaciones ?? []).map((cal) => [cal.criterioEvaluacionId, cal]),
      );

      const mapaInicial: Record<string, EntradaCriterioFormulario> = {};
      if (rubricaCargada) {
        for (const criterio of rubricaCargada.criterios) {
          const existente = calificacionesPorCriterio.get(criterio.id);
          mapaInicial[criterio.id] = {
            puntajeTexto: existente ? String(existente.puntajeAsignado) : "",
            comentario: existente?.comentario ?? "",
          };
        }
      }
      setEntradasPorCriterio(mapaInicial);
      setComentariosGenerales(evaluacionCargada?.comentariosGenerales ?? "");
    },
    [],
  );

  const cargarDatos = useCallback(async () => {
    if (!objetivo) return;

    setCargando(true);
    setEvaluacion(null);
    setSinBorradorAun(false);
    setRubrica(null);
    setErrorCarga(null);
    setErrorGuardado(null);
    setErrorEnvio(null);
    setMensajeExito(null);
    setModalEnvioAbierto(false);

    let evaluacionCargada: EvaluacionDto | null = null;

    try {
      evaluacionCargada = await obtenerEvaluacionPorAsignacion(objetivo.asignacionEvaluacionId);
      setEvaluacion(evaluacionCargada);
    } catch (err) {
      if (esEvaluacionNoEncontrada(err)) {
        setSinBorradorAun(true);
      } else {
        setErrorCarga(err);
        setCargando(false);
        return;
      }
    }

    const rubricaId = evaluacionCargada?.rubricaEvaluacionId ?? objetivo.rubricaEvaluacionId;
    if (!rubricaId) {
      hidratarFormulario(null, evaluacionCargada);
      setCargando(false);
      return;
    }

    try {
      const rubricaCargada = await obtenerRubricaPorId(rubricaId);
      setRubrica(rubricaCargada);
      hidratarFormulario(rubricaCargada, evaluacionCargada);
    } catch (err) {
      setErrorCarga(err);
    } finally {
      setCargando(false);
    }
  }, [objetivo, hidratarFormulario]);

  useEffect(() => {
    if (open && objetivo) {
      void cargarDatos();
    }
  }, [open, objetivo, cargarDatos]);

  const criteriosOrdenados = useMemo(
    () => (rubrica ? [...rubrica.criterios].sort((a, b) => a.orden - b.orden) : []),
    [rubrica],
  );

  const soloLectura = esEvaluacionSoloLectura(evaluacion?.estado, objetivo?.estadoAsignacion);

  const validacionesPorCriterio = useMemo(() => {
    const mapa = new Map<
      string,
      {
        puntaje: ReturnType<typeof validarPuntajeCriterio>;
        errorComentario: string | null;
      }
    >();

    for (const criterio of criteriosOrdenados) {
      const entrada = entradasPorCriterio[criterio.id] ?? { puntajeTexto: "", comentario: "" };
      mapa.set(criterio.id, {
        puntaje: validarPuntajeCriterio(entrada.puntajeTexto, criterio),
        errorComentario: validarComentarioCriterio(entrada.comentario),
      });
    }

    return mapa;
  }, [criteriosOrdenados, entradasPorCriterio]);

  const errorComentariosGenerales = useMemo(
    () => validarComentariosGenerales(comentariosGenerales),
    [comentariosGenerales],
  );

  const hayErroresValidacion = useMemo(() => {
    if (errorComentariosGenerales) return true;
    for (const item of validacionesPorCriterio.values()) {
      if (!item.puntaje.valido || item.errorComentario !== null) {
        return true;
      }
    }
    return false;
  }, [errorComentariosGenerales, validacionesPorCriterio]);

  const calculoEstimado = useMemo(() => {
    return calcularPuntajePonderadoEstimado(
      criteriosOrdenados.map((criterio) => {
        const val = validacionesPorCriterio.get(criterio.id);
        return {
          criterio,
          puntajeAsignado: val?.puntaje.valido ? val.puntaje.valorNumerico : null,
        };
      }),
    );
  }, [criteriosOrdenados, validacionesPorCriterio]);

  const construirSolicitudBorrador = useCallback((): GuardarBorradorEvaluacionRequest | null => {
    if (hayErroresValidacion) {
      return null;
    }

    const calificaciones: CalificacionCriterioRequest[] = [];
    for (const criterio of criteriosOrdenados) {
      const entrada = entradasPorCriterio[criterio.id] ?? { puntajeTexto: "", comentario: "" };
      const val = validacionesPorCriterio.get(criterio.id);
      if (val && val.puntaje.valido && val.puntaje.valorNumerico !== null) {
        const comentarioLimpio = entrada.comentario.trim();
        calificaciones.push({
          criterioEvaluacionId: criterio.id,
          puntajeAsignado: val.puntaje.valorNumerico,
          comentario: comentarioLimpio.length > 0 ? comentarioLimpio : null,
        });
      }
    }

    if (calificaciones.length === 0) {
      return null;
    }

    const generalesLimpios = comentariosGenerales.trim();
    return {
      calificaciones,
      comentariosGenerales: generalesLimpios.length > 0 ? generalesLimpios : null,
    };
  }, [
    hayErroresValidacion,
    criteriosOrdenados,
    entradasPorCriterio,
    validacionesPorCriterio,
    comentariosGenerales,
  ]);

  function actualizarPuntaje(criterioId: string, puntajeTexto: string) {
    setEntradasPorCriterio((prev) => ({
      ...prev,
      [criterioId]: {
        puntajeTexto,
        comentario: prev[criterioId]?.comentario ?? "",
      },
    }));
    setMensajeExito(null);
    setErrorGuardado(null);
  }

  function actualizarComentario(criterioId: string, comentario: string) {
    setEntradasPorCriterio((prev) => ({
      ...prev,
      [criterioId]: {
        puntajeTexto: prev[criterioId]?.puntajeTexto ?? "",
        comentario,
      },
    }));
    setMensajeExito(null);
    setErrorGuardado(null);
  }

  async function manejarGuardarBorrador() {
    if (!objetivo || !rubrica || soloLectura) return;
    const solicitud = construirSolicitudBorrador();
    if (!solicitud) return;

    setGuardando(true);
    setErrorGuardado(null);
    setMensajeExito(null);

    try {
      const actualizada = await guardarBorradorEvaluacion(
        objetivo.asignacionEvaluacionId,
        solicitud,
      );
      setEvaluacion(actualizada);
      setSinBorradorAun(false);
      hidratarFormulario(rubrica, actualizada);
      setMensajeExito("Borrador guardado correctamente.");
      onEvaluacionActualizada(actualizada);
    } catch (err) {
      setErrorGuardado(err);
    } finally {
      setGuardando(false);
    }
  }

  async function manejarConfirmarEnvioDefinitivo() {
    if (!objetivo || !rubrica || soloLectura) return;
    const solicitud = construirSolicitudBorrador();
    if (!solicitud) return;

    setEnviando(true);
    setErrorEnvio(null);
    setErrorGuardado(null);
    setMensajeExito(null);

    try {
      const borradorActualizado = await guardarBorradorEvaluacion(
        objetivo.asignacionEvaluacionId,
        solicitud,
      );
      setEvaluacion(borradorActualizado);
      setSinBorradorAun(false);
      onEvaluacionActualizada(borradorActualizado);

      const definitiva = await enviarEvaluacionDefinitiva(objetivo.asignacionEvaluacionId);
      setEvaluacion(definitiva);
      setSinBorradorAun(false);
      hidratarFormulario(rubrica, definitiva);
      setModalEnvioAbierto(false);
      setMensajeExito(
        "Evaluación Definitiva enviada correctamente. Tus puntuaciones quedaron registradas en modo de solo lectura.",
      );
      onEvaluacionActualizada(definitiva);
    } catch (err) {
      setErrorEnvio(err);
    } finally {
      setEnviando(false);
    }
  }

  const badgeEstado = evaluacion ? badgeEstadoEvaluacion(evaluacion.estado) : null;
  const puedeGuardarBorrador =
    !soloLectura &&
    Boolean(rubrica) &&
    criteriosOrdenados.length > 0 &&
    !hayErroresValidacion &&
    calculoEstimado.criteriosCalificados > 0 &&
    !guardando &&
    !enviando;

  const puedeEnviarDefinitiva =
    !soloLectura &&
    Boolean(rubrica) &&
    calculoEstimado.completo &&
    !hayErroresValidacion &&
    !guardando &&
    !enviando;

  const puedeDeclararConflicto =
    Boolean(onDeclararConflicto) &&
    Boolean(objetivo) &&
    (objetivo?.estadoAsignacion
      ? esAsignacionHabilitadaParaDeclararConflicto(objetivo.estadoAsignacion)
      : true) &&
    evaluacion?.estado !== "INVALIDADA_POR_CONFLICTO";

  return (
    <>
      <Drawer
        open={open}
        onClose={() => {
          if (!guardando && !enviando && !modalEnvioAbierto && !bloqueoCierreExterno) {
            onClose();
          }
        }}
        eyebrow={EYEBROW_EVALUACION_COMITE}
        title={rubrica ? rubrica.nombre : "Panel de Calificación"}
        subtitle={
          objetivo
            ? `${referenciaVisible(objetivo.postulacionId, "Postulación")}${
                etiquetaConvocatoria ? ` · ${etiquetaConvocatoria}` : ""
              }`
            : undefined
        }
        footer={
          soloLectura ? (
            <button
              type="button"
              onClick={onClose}
              className="rounded-lg bg-[#0F172A] px-4 py-2 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B]"
            >
              Cerrar panel
            </button>
          ) : (
            <div className="flex w-full flex-wrap items-center justify-end gap-2">
              <button
                type="button"
                disabled={guardando || enviando}
                onClick={onClose}
                className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
              >
                Cerrar
              </button>
              <button
                type="button"
                disabled={!puedeGuardarBorrador}
                onClick={() => void manejarGuardarBorrador()}
                className="inline-flex items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-2 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5] disabled:cursor-not-allowed disabled:opacity-50"
              >
                <Save className="h-3.5 w-3.5" />
                {guardando ? "Guardando..." : "Guardar borrador"}
              </button>
              <button
                type="button"
                disabled={!puedeEnviarDefinitiva}
                onClick={() => {
                  setErrorEnvio(null);
                  setModalEnvioAbierto(true);
                }}
                title={
                  calculoEstimado.completo
                    ? "Enviar evaluación de manera definitiva"
                    : "Califica el 100% de los criterios para habilitar el envío definitivo"
                }
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
              >
                <Send className="h-3.5 w-3.5" />
                Enviar evaluación definitiva
              </button>
            </div>
          )
        }
      >
        {cargando && (
          <div className="space-y-4">
            <Skeleton className="h-20 w-full rounded-xl" />
            <Skeleton className="h-32 w-full rounded-xl" />
            <Skeleton className="h-32 w-full rounded-xl" />
          </div>
        )}

        {!cargando && errorCarga !== null && (
          <div className="space-y-3">
            <ProblemAlert error={errorCarga} ocultarMetadatosTecnicos />
            <button
              type="button"
              onClick={() => void cargarDatos()}
              className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              Reintentar carga
            </button>
          </div>
        )}

        {!cargando && errorCarga === null && objetivo && (
          <div className="space-y-4">
            {/* Barra de estado y acceso a coevaluadores */}
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
              <div className="flex flex-wrap items-center gap-2">
                {badgeEstado ? (
                  <Badge variant={badgeEstado.variant} dot>
                    {badgeEstado.label}
                  </Badge>
                ) : (
                  <Badge variant="neutral">Sin borrador guardado aún</Badge>
                )}
                {objetivo.fechaLimiteEvaluacion && (
                  <span className="text-[11px] text-[#64748B]">
                    Plazo: {formatearFechaHora(objetivo.fechaLimiteEvaluacion)}
                  </span>
                )}
              </div>

              <div className="flex flex-wrap items-center gap-2">
                {puedeDeclararConflicto && onDeclararConflicto && (
                  <button
                    type="button"
                    disabled={guardando || enviando}
                    onClick={() => onDeclararConflicto(objetivo)}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-2.5 py-1 text-[11px] font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEE2E2] disabled:opacity-50"
                  >
                    <ShieldAlert className="h-3.5 w-3.5" />
                    Declarar conflicto
                  </button>
                )}
                <button
                  type="button"
                  onClick={() => onVerCoevaluadores(objetivo.postulacionId)}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1 text-[11px] font-semibold text-[#334155] transition-colors hover:border-[#CBD5E1] hover:text-[#0F172A]"
                >
                  <Users className="h-3.5 w-3.5 text-[#F97316]" />
                  Ver coevaluadores
                </button>
              </div>
            </div>

            {sinBorradorAun && !evaluacion && !soloLectura && (
              <div className="flex items-start gap-2.5 rounded-xl border border-[#DBEAFE] bg-[#EFF6FF] px-3.5 py-3 text-xs text-[#1E40AF]">
                <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
                <span>
                  <strong>Sin borrador guardado aún:</strong> puedes calificar uno o varios
                  criterios y guardar avances parciales antes del envío definitivo.
                </span>
              </div>
            )}

            {mensajeExito && (
              <div className="flex items-center justify-between gap-2 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-3.5 py-2.5 text-xs text-[#166534]">
                <span className="flex items-center gap-2 font-medium">
                  <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
                  {mensajeExito}
                </span>
                <button
                  type="button"
                  onClick={() => setMensajeExito(null)}
                  className="text-[11px] font-semibold hover:underline"
                >
                  Ocultar
                </button>
              </div>
            )}

            {soloLectura && (
              <div
                role="status"
                className="flex items-start gap-2.5 rounded-xl border border-[#CBD5E1] bg-[#0F172A] p-3.5 text-xs text-white"
              >
                <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#FDBA74]" />
                <div className="space-y-1">
                  <p className="font-semibold">Evaluación en modo de solo lectura</p>
                  {evaluacion?.estado === "ENVIADA_DEFINITIVA" ? (
                    <p className="text-[#CBD5E1]">
                      Enviada definitivamente el {formatearFechaHora(evaluacion.fechaEnvio)} con un
                      puntaje oficial de{" "}
                      <strong className="text-white">
                        {formatearPuntaje(evaluacion.puntajeTotalPonderado)} / 100.00
                      </strong>
                      .
                    </p>
                  ) : evaluacion?.estado === "INVALIDADA_POR_CONFLICTO" ? (
                    <p className="text-[#CBD5E1]">
                      Esta evaluación fue invalidada por Conflicto de Interés y no admite
                      modificaciones.
                    </p>
                  ) : (
                    <p className="text-[#CBD5E1]">
                      Esta asignación fue reasignada por Conflicto de Interés y no permite registrar
                      ni modificar calificaciones.
                    </p>
                  )}
                </div>
              </div>
            )}

            {!rubrica ? (
              <EmptyState
                icon={<ClipboardCheck className="h-5 w-5 text-[#F97316]" />}
                title="Rúbrica de Evaluación aún no disponible"
                description="La convocatoria asociada a esta asignación todavía no tiene una Rúbrica de Evaluación vinculada. Cuando la rúbrica esté disponible y publicada podrás registrar tus calificaciones aquí."
              />
            ) : (
              <>
                {!soloLectura && rubrica.estado === "PUBLICADA" && (
                  <div className="flex items-start gap-2.5 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-3 text-xs text-[#9A3412]">
                    <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#EA580C]" />
                    <span>
                      Al guardar la primera calificación, la Rúbrica de Evaluación quedará bloqueada
                      automáticamente para garantizar igualdad de criterios en toda la convocatoria.
                    </span>
                  </div>
                )}

                {!soloLectura && rubrica.estado === "BORRADOR" && (
                  <div className="flex items-start gap-2.5 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-3 text-xs text-[#92400E]">
                    <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
                    <span>
                      La Rúbrica de Evaluación aún se encuentra en estado{" "}
                      <strong>{etiquetaEstadoRubrica(rubrica.estado)}</strong>. Debe publicarse
                      antes de aceptar calificaciones.
                    </span>
                  </div>
                )}

                {/* Resumen en vivo del puntaje ponderado */}
                <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                  <div className="flex items-center justify-between gap-2">
                    <div>
                      <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                        {evaluacion?.estado === "ENVIADA_DEFINITIVA"
                          ? "Puntaje total ponderado oficial"
                          : "Puntaje total ponderado estimado"}
                      </p>
                      <p className="mt-0.5 text-xs text-[#475569]">
                        Progreso: <strong>{calculoEstimado.criteriosCalificados}</strong> de{" "}
                        <strong>{calculoEstimado.totalCriterios}</strong> criterios calificados
                        {!calculoEstimado.completo && !soloLectura ? " (avance parcial)" : ""}
                      </p>
                    </div>
                    <div className="text-right">
                      <span className="font-display text-2xl font-bold text-[#EA580C] tabular-nums">
                        {evaluacion?.estado === "ENVIADA_DEFINITIVA" &&
                        evaluacion.puntajeTotalPonderado !== null
                          ? formatearPuntaje(evaluacion.puntajeTotalPonderado)
                          : formatearPuntaje(calculoEstimado.puntajeEstimado)}
                      </span>
                      <span className="ml-1 text-xs font-medium text-[#64748B]">/ 100.00</span>
                    </div>
                  </div>
                  {evaluacion?.estado !== "ENVIADA_DEFINITIVA" && (
                    <p className="mt-2 border-t border-[#E2E8F0] pt-2 text-[11px] text-[#64748B]">
                      Cálculo orientativo por peso porcentual. El puntaje oficial definitivo es
                      calculado por el servidor al enviar la Evaluación Definitiva.
                    </p>
                  )}
                </div>

                <ProblemAlert
                  error={errorGuardado}
                  onDismiss={() => setErrorGuardado(null)}
                  ocultarMetadatosTecnicos
                />

                {criteriosOrdenados.length === 0 ? (
                  <EmptyState
                    icon={<ClipboardCheck className="h-5 w-5 text-[#94A3B8]" />}
                    title="Rúbrica sin criterios configurados"
                    description="Esta Rúbrica de Evaluación aún no contiene Criterios de Evaluación definidos."
                  />
                ) : (
                  <div className="space-y-3.5">
                    {criteriosOrdenados.map((criterio) => {
                      const entrada = entradasPorCriterio[criterio.id] ?? {
                        puntajeTexto: "",
                        comentario: "",
                      };
                      const validacion = validacionesPorCriterio.get(criterio.id);
                      const errorPuntaje =
                        validacion && !validacion.puntaje.valido
                          ? validacion.puntaje.mensajeError
                          : null;
                      const errorComentario = validacion?.errorComentario ?? null;
                      const longitudComentario = entrada.comentario.trim().length;

                      return (
                        <div
                          key={criterio.id}
                          className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-2xs"
                        >
                          <div className="flex flex-wrap items-start justify-between gap-2">
                            <div className="min-w-0 flex-1">
                              <div className="flex items-center gap-2">
                                <span className="inline-flex h-5 w-5 shrink-0 items-center justify-center rounded-full bg-[#FFF7ED] text-[11px] font-bold text-[#EA580C]">
                                  {criterio.orden}
                                </span>
                                <h3 className="font-display text-sm font-bold text-[#0F172A]">
                                  {criterio.nombre}
                                </h3>
                              </div>
                              {criterio.descripcion && (
                                <p className="mt-1 text-xs leading-relaxed text-[#64748B]">
                                  {criterio.descripcion}
                                </p>
                              )}
                            </div>
                            <Badge variant="primary">
                              Peso {criterio.pesoPorcentual.toFixed(2)}%
                            </Badge>
                          </div>

                          <div className="mt-3 space-y-3">
                            <div>
                              <div className="mb-1 flex items-center justify-between text-xs">
                                <label
                                  htmlFor={`puntaje-${criterio.id}`}
                                  className="font-semibold text-[#0F172A]"
                                >
                                  Puntaje asignado
                                </label>
                                <span className="text-[11px] text-[#64748B]">
                                  Escala: {formatearPuntaje(criterio.puntajeMinimo)} a{" "}
                                  {formatearPuntaje(criterio.puntajeMaximo)} (máx. 2 decimales)
                                </span>
                              </div>
                              <input
                                id={`puntaje-${criterio.id}`}
                                type="text"
                                inputMode="decimal"
                                disabled={soloLectura || guardando || enviando}
                                value={entrada.puntajeTexto}
                                onChange={(e) => actualizarPuntaje(criterio.id, e.target.value)}
                                placeholder={`${formatearPuntaje(criterio.puntajeMinimo)} – ${formatearPuntaje(criterio.puntajeMaximo)}`}
                                className={`w-full rounded-lg border px-3 py-2 text-sm tabular-nums focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F8FAFC] disabled:text-[#64748B] ${
                                  errorPuntaje
                                    ? "border-[#FCA5A5] bg-[#FEF2F2] text-[#991B1B] focus:border-[#EF4444]"
                                    : "border-[#E2E8F0] bg-[#F8FAFC] text-[#0F172A] focus:border-[#F97316] focus:bg-white"
                                }`}
                              />
                              {errorPuntaje && (
                                <p className="mt-1 text-[11px] font-medium text-[#DC2626]">
                                  {errorPuntaje}
                                </p>
                              )}
                            </div>

                            <div>
                              <div className="mb-1 flex items-center justify-between text-xs">
                                <label
                                  htmlFor={`comentario-${criterio.id}`}
                                  className="font-semibold text-[#0F172A]"
                                >
                                  Comentario del criterio{" "}
                                  <span className="font-normal text-[#94A3B8]">(opcional)</span>
                                </label>
                                <span
                                  className={`text-[11px] tabular-nums ${
                                    longitudComentario > LONGITUD_MAXIMA_COMENTARIO_CRITERIO
                                      ? "font-semibold text-[#DC2626]"
                                      : "text-[#94A3B8]"
                                  }`}
                                >
                                  {longitudComentario} / {LONGITUD_MAXIMA_COMENTARIO_CRITERIO}
                                </span>
                              </div>
                              <textarea
                                id={`comentario-${criterio.id}`}
                                rows={2}
                                disabled={soloLectura || guardando || enviando}
                                value={entrada.comentario}
                                onChange={(e) => actualizarComentario(criterio.id, e.target.value)}
                                placeholder="Justifica brevemente la calificación otorgada en este criterio..."
                                className={`w-full rounded-lg border px-3 py-2 text-xs leading-relaxed focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F8FAFC] disabled:text-[#64748B] ${
                                  errorComentario
                                    ? "border-[#FCA5A5] bg-[#FEF2F2] text-[#991B1B] focus:border-[#EF4444]"
                                    : "border-[#E2E8F0] bg-[#F8FAFC] text-[#0F172A] focus:border-[#F97316] focus:bg-white"
                                }`}
                              />
                              {errorComentario && (
                                <p className="mt-1 text-[11px] font-medium text-[#DC2626]">
                                  {errorComentario}
                                </p>
                              )}
                            </div>
                          </div>
                        </div>
                      );
                    })}

                    {/* Comentarios generales */}
                    <div className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-2xs">
                      <div className="mb-1.5 flex items-center justify-between text-xs">
                        <label
                          htmlFor="comentarios-generales-evaluacion"
                          className="font-semibold text-[#0F172A]"
                        >
                          Comentarios generales de la evaluación{" "}
                          <span className="font-normal text-[#94A3B8]">(opcional)</span>
                        </label>
                        <span
                          className={`text-[11px] tabular-nums ${
                            comentariosGenerales.trim().length >
                            LONGITUD_MAXIMA_COMENTARIOS_GENERALES
                              ? "font-semibold text-[#DC2626]"
                              : "text-[#94A3B8]"
                          }`}
                        >
                          {comentariosGenerales.trim().length} /{" "}
                          {LONGITUD_MAXIMA_COMENTARIOS_GENERALES}
                        </span>
                      </div>
                      <textarea
                        id="comentarios-generales-evaluacion"
                        rows={3}
                        disabled={soloLectura || guardando || enviando}
                        value={comentariosGenerales}
                        onChange={(e) => {
                          setComentariosGenerales(e.target.value);
                          setMensajeExito(null);
                          setErrorGuardado(null);
                        }}
                        placeholder="Observaciones globales de respaldo para el Comité Evaluador..."
                        className={`w-full rounded-lg border px-3 py-2 text-xs leading-relaxed focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F8FAFC] disabled:text-[#64748B] ${
                          errorComentariosGenerales
                            ? "border-[#FCA5A5] bg-[#FEF2F2] text-[#991B1B] focus:border-[#EF4444]"
                            : "border-[#E2E8F0] bg-[#F8FAFC] text-[#0F172A] focus:border-[#F97316] focus:bg-white"
                        }`}
                      />
                      {errorComentariosGenerales && (
                        <p className="mt-1 text-[11px] font-medium text-[#DC2626]">
                          {errorComentariosGenerales}
                        </p>
                      )}
                    </div>
                  </div>
                )}
              </>
            )}
          </div>
        )}
      </Drawer>

      {objetivo && rubrica && (
        <ConfirmarEnvioModal
          open={modalEnvioAbierto}
          onClose={() => setModalEnvioAbierto(false)}
          onConfirm={manejarConfirmarEnvioDefinitivo}
          enviando={enviando}
          error={errorEnvio}
          onDismissError={() => setErrorEnvio(null)}
          nombreRubrica={rubrica.nombre}
          referenciaPostulacion={referenciaVisible(objetivo.postulacionId, "Postulación")}
          criteriosCalificados={calculoEstimado.criteriosCalificados}
          totalCriterios={calculoEstimado.totalCriterios}
          puntajeEstimado={calculoEstimado.puntajeEstimado}
        />
      )}
    </>
  );
}
