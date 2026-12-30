"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useEffect, useRef, useState, type FormEvent } from "react";
import { AlertTriangle, History, ShieldAlert } from "lucide-react";
import {
  LONGITUD_MAXIMA_MOTIVO_CONFLICTO,
  LONGITUD_MINIMA_MOTIVO_CONFLICTO,
  humanizarErrorConflictoInteres,
  validarMotivoConflicto,
} from "@/components/conflictos-interes/conflictos-utils";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorPostulacion } from "@/components/evaluacion/selector-postulacion";
import {
  guardarPostulacionEnHistorialSupervision,
  type HistorialSupervisionItem,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { registrarConflictoInteres } from "@/lib/api/ms-pos/conflictos-interes.service";
import type { ConflictoInteresDto, RolConflicto } from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora } from "@/lib/api/ms-prg/formatters";

export interface DeclararConflictoModalProps {
  open: boolean;
  onClose: () => void;
  rolDeclarante: RolConflicto;
  postulacionIdInicial?: string;
  postulacionBloqueada?: boolean;
  etiquetaConvocatoria?: string;
  sugerenciasPostulacion?: readonly HistorialSupervisionItem[];
  onDeclarado: (conflicto: ConflictoInteresDto) => void;
}

export function DeclararConflictoModal({
  open,
  onClose,
  rolDeclarante,
  postulacionIdInicial = "",
  postulacionBloqueada = false,
  etiquetaConvocatoria,
  sugerenciasPostulacion = [],
  onDeclarado,
}: DeclararConflictoModalProps) {
  const [postulacionId, setPostulacionId] = useState(postulacionIdInicial);
  const [codigoPostulacionElegida, setCodigoPostulacionElegida] = useState<string | undefined>(
    undefined,
  );
  const [motivoJustificado, setMotivoJustificado] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  const estabaAbiertoRef = useRef(false);

  useEffect(() => {
    if (!open) {
      estabaAbiertoRef.current = false;
      return;
    }
    if (estabaAbiertoRef.current) {
      return;
    }
    estabaAbiertoRef.current = true;

    setPostulacionId(postulacionIdInicial.trim());
    setCodigoPostulacionElegida(undefined);
    setMotivoJustificado("");
    setErrorValidacion(null);
    setErrorApi(null);
  }, [open, postulacionIdInicial]);

  const longitudMotivo = motivoJustificado.trim().length;
  const esEvaluador = rolDeclarante === "EVALUADOR";
  const motivoFueraDeRango =
    longitudMotivo > 0 &&
    (longitudMotivo < LONGITUD_MINIMA_MOTIVO_CONFLICTO ||
      longitudMotivo > LONGITUD_MAXIMA_MOTIVO_CONFLICTO);

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorApi(null);

    const postulacionLimpia = postulacionId.trim();
    if (!postulacionLimpia) {
      setErrorValidacion("Elige la postulación sobre la que declaras el conflicto.");
      return;
    }
    if (!esGuidValido(postulacionLimpia)) {
      setErrorValidacion("Vuelve a seleccionar la postulación.");
      return;
    }

    const errorMotivo = validarMotivoConflicto(motivoJustificado);
    if (errorMotivo) {
      setErrorValidacion(errorMotivo);
      return;
    }

    setEnviando(true);
    try {
      const registrado = await registrarConflictoInteres(postulacionLimpia, {
        motivoJustificado: motivoJustificado.trim(),
        rolDeclarante,
      });
      if (!postulacionBloqueada) {
        guardarPostulacionEnHistorialSupervision(postulacionLimpia, codigoPostulacionElegida);
      }
      onDeclarado(registrado);
      onClose();
    } catch (err) {
      setErrorApi(err);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={() => {
        if (!enviando) {
          onClose();
        }
      }}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Declarar Conflicto de Interés"
      subtitle={
        esEvaluador
          ? "Registra tu impedimento para continuar evaluando esta postulación."
          : "Registra tu impedimento sobre esta postulación para activar la designación de una Autoridad Delegada."
      }
      maxWidthClass="max-w-xl"
      footer={
        <>
          <button
            type="button"
            disabled={enviando}
            onClick={onClose}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-declarar-conflicto-interes"
            disabled={enviando}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#B91C1C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <ShieldAlert className="h-3.5 w-3.5" />
            {enviando ? "Registrando declaración..." : "Confirmar declaración irreversible"}
          </button>
        </>
      }
    >
      <form id="form-declarar-conflicto-interes" onSubmit={manejarEnvio} className="space-y-4">
        <div
          role="alert"
          className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-xs text-[#991B1B]"
        >
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
          <div className="space-y-1">
            <p className="font-semibold">Esta declaración es permanente e irreversible</p>
            {esEvaluador ? (
              <p className="leading-relaxed">
                Al confirmar, tu Asignación de Evaluación pasará a estado reasignado por conflicto,
                cualquier borrador o Evaluación Definitiva previa quedará invalidada de forma
                permanente en modo de solo lectura, y el sistema gestionará un reemplazo dentro del
                Comité Evaluador.
              </p>
            ) : (
              <p className="leading-relaxed">
                Al confirmar, quedarás inhabilitado para intervenir en decisiones sobre esta
                postulación y se registrará una alerta pendiente para designar una Autoridad
                Delegada.
              </p>
            )}
          </div>
        </div>

        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert
          error={humanizarErrorConflictoInteres(errorApi)}
          onDismiss={() => setErrorApi(null)}
          ocultarMetadatosTecnicos
        />

        {postulacionBloqueada ? (
          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-[#64748B]">Referencia de la postulación</span>
              <code className="rounded bg-white px-2 py-0.5 font-mono text-[11px] font-semibold text-[#0F172A]">
                {referenciaVisible(postulacionId, "Postulación")}
              </code>
            </div>
            {etiquetaConvocatoria && etiquetaConvocatoria !== "—" && (
              <div className="mt-2 flex flex-wrap items-center justify-between gap-2 border-t border-[#E2E8F0] pt-2">
                <span className="text-[#64748B]">Convocatoria</span>
                <span className="font-medium text-[#0F172A]">{etiquetaConvocatoria}</span>
              </div>
            )}
          </div>
        ) : (
          <div className="space-y-2.5">
            <SelectorPostulacion
              id="conflicto-postulacion-id"
              valorId={postulacionId}
              obligatorio
              deshabilitado={enviando}
              historialReciente={[]}
              etiqueta="Postulación"
              placeholder="Busca por código de postulación..."
              onCambiar={(nuevoId, postulacion) => {
                setPostulacionId(nuevoId);
                setCodigoPostulacionElegida(postulacion?.codigoPostulacion);
                setErrorValidacion(null);
              }}
            />

            {sugerenciasPostulacion.length > 0 && (
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
                <p className="inline-flex items-center gap-1.5 text-[11px] font-semibold text-[#475569]">
                  <History className="h-3.5 w-3.5 text-[#F97316]" />
                  Postulaciones consultadas recientemente
                </p>
                <div className="mt-2 flex flex-wrap gap-1.5">
                  {sugerenciasPostulacion.map((item) => {
                    const seleccionada =
                      postulacionId.trim().toLowerCase() === item.postulacionId.toLowerCase();
                    return (
                      <button
                        key={item.postulacionId}
                        type="button"
                        disabled={enviando}
                        onClick={() => {
                          setPostulacionId(item.postulacionId);
                          setCodigoPostulacionElegida(item.codigoPostulacion);
                          setErrorValidacion(null);
                        }}
                        className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-[11px] transition-colors ${
                          seleccionada
                            ? "border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#9A3412]"
                            : "border-[#E2E8F0] bg-white text-[#334155] hover:border-[#CBD5E1]"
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
          </div>
        )}

        <div>
          <div className="mb-1.5 flex items-center justify-between gap-2 text-xs">
            <label htmlFor="conflicto-motivo-justificado" className="font-semibold text-[#0F172A]">
              Motivo justificado <span className="text-[#EF4444]">*</span>
            </label>
            <span
              className={`text-[11px] tabular-nums ${
                motivoFueraDeRango ? "font-semibold text-[#DC2626]" : "text-[#64748B]"
              }`}
            >
              {longitudMotivo} / {LONGITUD_MAXIMA_MOTIVO_CONFLICTO} (mín.{" "}
              {LONGITUD_MINIMA_MOTIVO_CONFLICTO})
            </span>
          </div>
          <textarea
            id="conflicto-motivo-justificado"
            rows={4}
            disabled={enviando}
            value={motivoJustificado}
            onChange={(e) => {
              setMotivoJustificado(e.target.value);
              setErrorValidacion(null);
            }}
            placeholder="Describe de manera clara y objetiva el vínculo o situación que origina el conflicto de interés..."
            className={`w-full rounded-lg border px-3 py-2 text-xs leading-relaxed focus:outline-none disabled:opacity-60 ${
              motivoFueraDeRango
                ? "border-[#FCA5A5] bg-[#FEF2F2] text-[#991B1B] focus:border-[#EF4444]"
                : "border-[#E2E8F0] bg-[#F8FAFC] text-[#0F172A] focus:border-[#F97316] focus:bg-white"
            }`}
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            El motivo queda registrado en la bitácora institucional sin incluir datos personales del
            postulante.
          </p>
        </div>
      </form>
    </Modal>
  );
}
