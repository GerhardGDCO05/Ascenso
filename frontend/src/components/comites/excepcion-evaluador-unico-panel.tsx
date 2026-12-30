"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useState, type FormEvent } from "react";
import { CheckCircle2, Search, ShieldAlert, ShieldCheck, Users } from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorPostulacion } from "@/components/evaluacion/selector-postulacion";
import {
  registrarNombreEnDirectorioMemoria,
  useDirectorioUsuarios,
} from "@/components/evaluacion/use-directorio-usuarios";
import {
  guardarPostulacionEnHistorialSupervision,
  leerHistorialSupervision,
  type HistorialSupervisionItem,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  autorizarExcepcionEvaluadorUnico,
  obtenerExcepcionEvaluadorUnico,
} from "@/lib/api/ms-pos/asignaciones.service";
import type { ExcepcionEvaluadorUnicoDto } from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError } from "@/lib/api/problem-details";
import { tienePermiso } from "@/lib/auth/permissions";

export interface ExcepcionEvaluadorUnicoPanelProps {
  postulacionIdSugerida?: string;
  codigoPostulacionSugerido?: string;
  convocatoriaId?: string;
  onAuthorized?: (excepcion: ExcepcionEvaluadorUnicoDto) => void;
}

const PERMISO_AUTORIZAR_EXCEPCION = "asignaciones:autorizar_excepcion";
const MIN_JUSTIFICACION = 10;
const MAX_JUSTIFICACION = 1000;

export function ExcepcionEvaluadorUnicoPanel({
  postulacionIdSugerida,
  codigoPostulacionSugerido,
  convocatoriaId,
  onAuthorized,
}: ExcepcionEvaluadorUnicoPanelProps) {
  const { data: session } = useSession();
  const puedeAutorizar = tienePermiso(session?.user?.permissions, PERMISO_AUTORIZAR_EXCEPCION);
  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const [postulacionId, setPostulacionId] = useState(postulacionIdSugerida ?? "");
  const [codigosPorPostulacion, setCodigosPorPostulacion] = useState<Record<string, string>>({});
  const [historialReciente, setHistorialReciente] = useState<HistorialSupervisionItem[]>([]);
  const [justificacion, setJustificacion] = useState("");

  const [consultando, setConsultando] = useState(false);
  const [postulacionConsultadaId, setPostulacionConsultadaId] = useState<string | null>(null);
  const [excepcionConsultada, setExcepcionConsultada] =
    useState<ExcepcionEvaluadorUnicoDto | null>(null);
  const [sinExcepcionRegistrada, setSinExcepcionRegistrada] = useState(false);
  const [errorValidacionConsulta, setErrorValidacionConsulta] = useState<string | null>(null);
  const [errorConsulta, setErrorConsulta] = useState<unknown>(null);

  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [modalConfirmarAbierto, setModalConfirmarAbierto] = useState(false);
  const [autorizando, setAutorizando] = useState(false);
  const [comprobante, setComprobante] = useState<ExcepcionEvaluadorUnicoDto | null>(null);

  useEffect(() => {
    registrarNombreEnDirectorioMemoria(session?.user?.id, session?.user?.name);
  }, [session?.user?.id, session?.user?.name]);

  useEffect(() => {
    const inicial = leerHistorialSupervision();
    setHistorialReciente(inicial);
    const mapa: Record<string, string> = {};
    for (const item of inicial) {
      if (item.codigoPostulacion) {
        mapa[item.postulacionId.toLowerCase()] = item.codigoPostulacion;
      }
    }
    setCodigosPorPostulacion((prev) => ({ ...mapa, ...prev }));
  }, []);

  useEffect(() => {
    if (postulacionIdSugerida && esGuidValido(postulacionIdSugerida)) {
      setPostulacionId(postulacionIdSugerida);
      if (codigoPostulacionSugerido?.trim()) {
        setCodigosPorPostulacion((prev) => ({
          ...prev,
          [postulacionIdSugerida.toLowerCase()]: codigoPostulacionSugerido.trim(),
        }));
      }
      setErrorValidacionConsulta(null);
      setErrorConsulta(null);
      setExcepcionConsultada(null);
      setSinExcepcionRegistrada(false);
      setPostulacionConsultadaId(null);
    }
  }, [postulacionIdSugerida, codigoPostulacionSugerido]);

  const resolverEtiquetaPersona = useCallback(
    (subjectId: string): string => {
      return obtenerNombrePorSubjectId(subjectId) ?? referenciaVisible(subjectId, "Evaluador");
    },
    [obtenerNombrePorSubjectId],
  );

  const resolverEtiquetaPostulacion = useCallback(
    (id: string): string => {
      const codigo = codigosPorPostulacion[id.trim().toLowerCase()];
      return textoVisible(codigo, referenciaVisible(id, "Postulación"));
    },
    [codigosPorPostulacion],
  );

  const longitudLimpia = justificacion.trim().length;

  const consultarEstadoExcepcion = useCallback(
    async (idObjetivo?: string, codigoExplicito?: string) => {
      setErrorValidacionConsulta(null);
      setErrorConsulta(null);

      const postTrim = (idObjetivo ?? postulacionId).trim();
      if (!esGuidValido(postTrim)) {
        setErrorValidacionConsulta(
          "Elige una postulación de la lista para consultar el estado de excepción.",
        );
        return;
      }

      const codigoConocido =
        codigoExplicito?.trim() || codigosPorPostulacion[postTrim.toLowerCase()] || undefined;

      setConsultando(true);
      try {
        const resultado = await obtenerExcepcionEvaluadorUnico(postTrim);
        setExcepcionConsultada(resultado);
        setSinExcepcionRegistrada(false);
        setPostulacionConsultadaId(postTrim);
        setComprobante(null);
        setHistorialReciente(guardarPostulacionEnHistorialSupervision(postTrim, codigoConocido));
      } catch (err) {
        if (err instanceof ApiProblemError && err.status === 404) {
          setExcepcionConsultada(null);
          setSinExcepcionRegistrada(true);
          setPostulacionConsultadaId(postTrim);
          setComprobante(null);
          setHistorialReciente(guardarPostulacionEnHistorialSupervision(postTrim, codigoConocido));
        } else {
          setExcepcionConsultada(null);
          setSinExcepcionRegistrada(false);
          setErrorConsulta(err);
        }
      } finally {
        setConsultando(false);
      }
    },
    [postulacionId, codigosPorPostulacion],
  );

  function abrirConfirmacion(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const postTrim = postulacionId.trim();
    const justTrim = justificacion.trim();

    if (!esGuidValido(postTrim)) {
      setErrorValidacion(
        "Elige una postulación en estado En evaluación.",
      );
      return;
    }
    if (justTrim.length < MIN_JUSTIFICACION) {
      setErrorValidacion(
        `La justificación obligatoria debe contener al menos ${MIN_JUSTIFICACION} caracteres.`,
      );
      return;
    }
    if (justTrim.length > MAX_JUSTIFICACION) {
      setErrorValidacion(
        `La justificación no puede superar los ${MAX_JUSTIFICACION} caracteres.`,
      );
      return;
    }

    setModalConfirmarAbierto(true);
  }

  async function confirmarAutorizacion() {
    setErrorApi(null);
    setAutorizando(true);
    try {
      const postTrim = postulacionId.trim();
      const resultado = await autorizarExcepcionEvaluadorUnico(postTrim, {
        justificacion: justificacion.trim(),
      });
      const codigoConocido = codigosPorPostulacion[postTrim.toLowerCase()];
      setHistorialReciente(guardarPostulacionEnHistorialSupervision(postTrim, codigoConocido));
      setComprobante(resultado);
      setExcepcionConsultada(resultado);
      setSinExcepcionRegistrada(false);
      setPostulacionConsultadaId(resultado.postulacionId);
      setErrorConsulta(null);
      setJustificacion("");
      setModalConfirmarAbierto(false);
      onAuthorized?.(resultado);
    } catch (err) {
      setErrorApi(err);
    } finally {
      setAutorizando(false);
    }
  }

  return (
    <section className="rounded-xl border border-[#FED7AA] bg-white p-5 shadow-xs">
      <div className="flex flex-col gap-2 border-b border-[#F1F5F9] pb-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <h3 className="font-display text-lg font-bold text-[#0F172A]">
            Excepción de Evaluador Único
          </h3>
          <p className="text-xs text-[#64748B]">
            Consulta el estado de excepción de una Postulación en estado{" "}
            <strong>En evaluación</strong> y, cuando esté habilitado, autoriza excepcionalmente la
            evaluación con <strong>1 solo evaluador</strong> mediante justificación auditable.
          </p>
        </div>

        <Badge variant={puedeAutorizar ? "primary" : "info"} dot>
          {puedeAutorizar ? "Consulta y autorización" : "Solo consulta"}
        </Badge>
      </div>

      <div className="mt-4 space-y-4">
        {/* Selección de Postulación y consulta independiente */}
        <div className="space-y-2.5">
          <div className="flex flex-col gap-2.5 sm:flex-row sm:items-end">
            <div className="flex-1">
              <SelectorPostulacion
                id="excepcion-postulacion-id"
                valorId={postulacionId}
                convocatoriaId={convocatoriaId}
                obligatorio
                deshabilitado={consultando || autorizando}
                historialReciente={historialReciente}
                etiqueta="Postulación"
                placeholder="Busca por código de postulación..."
                onCambiar={(nuevoId, postulacion) => {
                  setPostulacionId(nuevoId);
                  setErrorValidacionConsulta(null);
                  setErrorValidacion(null);
                  if (postulacion) {
                    setCodigosPorPostulacion((prev) => ({
                      ...prev,
                      [postulacion.id.toLowerCase()]: postulacion.codigoPostulacion,
                    }));
                    void consultarEstadoExcepcion(postulacion.id, postulacion.codigoPostulacion);
                  }
                }}
              />
            </div>

            <button
              type="button"
              onClick={() => void consultarEstadoExcepcion()}
              disabled={consultando}
              className="inline-flex h-9.5 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#0F172A] px-4 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B] disabled:opacity-60"
            >
              <Search className="h-3.5 w-3.5" />
              {consultando ? "Consultando..." : "Consultar Estado"}
            </button>
          </div>

          {errorValidacionConsulta && (
            <p role="alert" className="text-xs font-medium text-[#D97706]">
              {errorValidacionConsulta}
            </p>
          )}
        </div>

        <ProblemAlert error={errorConsulta} onDismiss={() => setErrorConsulta(null)} />

        {comprobante ? (
          <div className="rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] p-4 text-xs text-[#166534]">
            <div className="flex items-center gap-2 font-semibold">
              <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
              Excepción de Evaluador Único autorizada correctamente
            </div>
            <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-3">
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#15803D]">
                  Postulación
                </span>
                <span className="font-mono font-semibold">
                  {resolverEtiquetaPostulacion(comprobante.postulacionId)}
                </span>
              </div>
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#15803D]">
                  Autorizada por
                </span>
                <span className="font-semibold">
                  {resolverEtiquetaPersona(comprobante.usuarioAutorizadorId)}
                </span>
              </div>
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#15803D]">
                  Fecha de Autorización
                </span>
                <span className="font-semibold">
                  {formatearFechaHora(comprobante.fechaAutorizacion)}
                </span>
              </div>
            </div>
            <p className="mt-2 border-t border-[#BBF7D0] pt-2 leading-relaxed">
              <strong>Justificación registrada:</strong> {comprobante.justificacion}
            </p>
          </div>
        ) : excepcionConsultada ? (
          <div className="rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] p-4 text-xs text-[#1E3A8A]">
            <div className="flex items-center gap-2 font-semibold">
              <ShieldCheck className="h-4 w-4 shrink-0 text-[#2563EB]" />
              Excepción de Evaluador Único vigente — asignación habilitada desde 1 evaluador
            </div>
            <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-3">
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#1D4ED8]">
                  Postulación
                </span>
                <span className="font-mono font-semibold">
                  {resolverEtiquetaPostulacion(excepcionConsultada.postulacionId)}
                </span>
              </div>
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#1D4ED8]">
                  Autorizada por
                </span>
                <span className="font-semibold">
                  {resolverEtiquetaPersona(excepcionConsultada.usuarioAutorizadorId)}
                </span>
              </div>
              <div>
                <span className="block text-[10px] uppercase tracking-wider text-[#1D4ED8]">
                  Fecha de Autorización
                </span>
                <span className="font-semibold">
                  {formatearFechaHora(excepcionConsultada.fechaAutorizacion)}
                </span>
              </div>
            </div>
            <p className="mt-2 border-t border-[#BFDBFE] pt-2 leading-relaxed text-[#1E40AF]">
              <strong>Justificación registrada:</strong> {excepcionConsultada.justificacion}
            </p>
          </div>
        ) : sinExcepcionRegistrada && postulacionConsultadaId ? (
          <div className="flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#475569]">
            <Users className="h-4 w-4 shrink-0 text-[#64748B]" />
            <span>
              Sin Excepción de Evaluador Único registrada para{" "}
              <strong className="text-[#0F172A]">
                {resolverEtiquetaPostulacion(postulacionConsultadaId)}
              </strong>{" "}
              — rige el mínimo estándar de <strong>2 evaluadores</strong>.
            </span>
          </div>
        ) : null}

        {/* Formulario y confirmación de autorización */}
        <PermissionGate permission={PERMISO_AUTORIZAR_EXCEPCION}>
          <form
            onSubmit={abrirConfirmacion}
            className="space-y-4 border-t border-[#F1F5F9] pt-4"
          >
            {errorValidacion && (
              <div
                role="alert"
                className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
              >
                {errorValidacion}
              </div>
            )}

            {!modalConfirmarAbierto && (
              <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />
            )}

            <div>
              <div className="mb-1.5 flex items-center justify-between">
                <label
                  htmlFor="excepcion-justificacion"
                  className="text-xs font-semibold text-[#0F172A]"
                >
                  Justificación obligatoria <span className="text-[#EF4444]">*</span>
                </label>
                <span
                  className={`text-[11px] tabular-nums ${
                    longitudLimpia >= MIN_JUSTIFICACION && longitudLimpia <= MAX_JUSTIFICACION
                      ? "font-medium text-[#10B981]"
                      : "text-[#64748B]"
                  }`}
                >
                  {longitudLimpia}/{MAX_JUSTIFICACION} caracteres (mín. {MIN_JUSTIFICACION})
                </span>
              </div>
              <textarea
                id="excepcion-justificacion"
                rows={3}
                maxLength={MAX_JUSTIFICACION}
                value={justificacion}
                onChange={(e) => {
                  setJustificacion(e.target.value);
                  setErrorValidacion(null);
                }}
                placeholder="Explica la causa excepcional (ej. conflictos de interés declarados por el resto del comité o disponibilidad única de especialista en el área)."
                className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
              />
            </div>

            <div className="flex flex-wrap items-center justify-between gap-3">
              <p className="inline-flex items-center gap-1.5 text-[11px] text-[#64748B]">
                <ShieldAlert className="h-3.5 w-3.5 text-[#F97316]" />
                Esta decisión queda registrada para auditoría y no puede autorizarse si el decisor
                tiene un conflicto de interés declarado.
              </p>

              <button
                type="submit"
                className="inline-flex items-center gap-2 rounded-lg bg-[#0F172A] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#1E293B]"
              >
                <ShieldCheck className="h-4 w-4 text-[#F97316]" />
                Autorizar Excepción de Evaluador Único
              </button>
            </div>
          </form>

          {/* Modal de confirmación explícita */}
          <Modal
            open={modalConfirmarAbierto}
            onClose={() => setModalConfirmarAbierto(false)}
            eyebrow={EYEBROW_EVALUACION_COMITE}
            title="Confirmar Excepción de Evaluador Único"
            subtitle="Esta autorización quedará registrada permanentemente y habilitará la asignación con 1 solo evaluador."
            maxWidthClass="max-w-lg"
            footer={
              <>
                <button
                  type="button"
                  onClick={() => setModalConfirmarAbierto(false)}
                  disabled={autorizando}
                  className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] hover:bg-[#F8FAFC]"
                >
                  Cancelar
                </button>
                <button
                  type="button"
                  onClick={confirmarAutorizacion}
                  disabled={autorizando}
                  className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-60"
                >
                  <ShieldCheck className="h-4 w-4" />
                  {autorizando ? "Autorizando..." : "Confirmar Autorización"}
                </button>
              </>
            }
          >
            <div className="space-y-3.5">
              <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

              <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
                <p className="text-[#64748B]">
                  Postulación:{" "}
                  <strong className="font-mono text-[#0F172A]">
                    {resolverEtiquetaPostulacion(postulacionId.trim())}
                  </strong>
                </p>
                <p className="mt-2 font-semibold text-[#0F172A]">Justificación:</p>
                <p className="mt-1 leading-relaxed text-[#334155]">{justificacion.trim()}</p>
              </div>
            </div>
          </Modal>
        </PermissionGate>
      </div>
    </section>
  );
}
