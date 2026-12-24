"use client";

import { useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { AlertTriangle, UserCheck } from "lucide-react";
import {
  humanizarErrorConflictoInteres,
  mapearTipoDelegadoACodigoRolPlt,
  sonIdentificadoresIguales,
} from "@/components/conflictos-interes/conflictos-utils";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { SelectorUsuarioInterno } from "@/components/evaluacion/selector-usuario-interno";
import { useDirectorioUsuarios } from "@/components/evaluacion/use-directorio-usuarios";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { asignarDelegadoConflictoInteres } from "@/lib/api/ms-pos/conflictos-interes.service";
import type { ConflictoInteresDto, TipoDelegado } from "@/lib/api/ms-pos/types";
import { esGuidValido, truncarGuid } from "@/lib/api/ms-prg/formatters";

export interface AsignarDelegacionModalProps {
  open: boolean;
  onClose: () => void;
  conflicto: ConflictoInteresDto | null;
  usuarioActualId?: string | null;
  etiquetaConvocatoria?: string;
  onDelegadoAsignado: (conflictoActualizado: ConflictoInteresDto) => void;
}

export function AsignarDelegacionModal({
  open,
  onClose,
  conflicto,
  usuarioActualId = null,
  etiquetaConvocatoria,
  onDelegadoAsignado,
}: AsignarDelegacionModalProps) {
  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const [tipoDelegado, setTipoDelegado] = useState<TipoDelegado>("COORDINADOR");
  const [usuarioDelegadoId, setUsuarioDelegadoId] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const estabaAbiertoRef = useRef(false);

  const conflictoId = conflicto?.id ?? null;
  const declaranteId = conflicto?.usuarioDeclaranteId ?? null;
  const esMismoDeclarante = Boolean(
    declaranteId && sonIdentificadoresIguales(usuarioActualId, declaranteId),
  );

  const excluirDeclarante = useMemo(
    () => (declaranteId ? [declaranteId] : undefined),
    [declaranteId],
  );

  useEffect(() => {
    if (!open || !conflictoId) {
      estabaAbiertoRef.current = false;
      setTipoDelegado("COORDINADOR");
      setUsuarioDelegadoId("");
      setErrorValidacion(null);
      setErrorApi(null);
      return;
    }

    if (!estabaAbiertoRef.current) {
      estabaAbiertoRef.current = true;
      setTipoDelegado("COORDINADOR");
      setUsuarioDelegadoId("");
      setErrorValidacion(null);
      setErrorApi(null);
    }
  }, [open, conflictoId]);

  function manejarCambioTipoDelegado(nuevoTipo: TipoDelegado) {
    setTipoDelegado(nuevoTipo);
    setUsuarioDelegadoId("");
    setErrorValidacion(null);
    setErrorApi(null);
  }

  async function manejarEnvio(event: FormEvent) {
    event.preventDefault();
    if (!conflicto || esMismoDeclarante) {
      return;
    }

    setErrorValidacion(null);
    setErrorApi(null);

    const delegadoLimpio = usuarioDelegadoId.trim();
    if (!delegadoLimpio) {
      setErrorValidacion("Elige la persona delegada de la lista o ingresa su identificador.");
      return;
    }
    if (!esGuidValido(delegadoLimpio)) {
      setErrorValidacion("El identificador de la persona delegada no tiene un formato válido.");
      return;
    }

    if (sonIdentificadoresIguales(delegadoLimpio, conflicto.usuarioDeclaranteId)) {
      setErrorValidacion(
        "La Autoridad Delegada debe ser una persona distinta de quien declaró el conflicto de interés.",
      );
      return;
    }

    setGuardando(true);
    try {
      const actualizado = await asignarDelegadoConflictoInteres(
        conflicto.postulacionId,
        conflicto.id,
        {
          usuarioDelegadoId: delegadoLimpio,
          tipoDelegado,
        },
      );
      onDelegadoAsignado(actualizado);
      onClose();
    } catch (err) {
      setErrorApi(err);
    } finally {
      setGuardando(false);
    }
  }

  const nombreDeclarante = declaranteId ? obtenerNombrePorSubjectId(declaranteId) : null;

  return (
    <Modal
      open={open && conflicto !== null}
      onClose={() => {
        if (!guardando) {
          onClose();
        }
      }}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Asignar Autoridad Delegada"
      subtitle="Designa la persona que asumirá la coordinación sobre esta postulación tras el conflicto declarado."
      maxWidthClass="max-w-xl"
      footer={
        <>
          <button
            type="button"
            disabled={guardando}
            onClick={onClose}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-asignar-delegacion"
            disabled={guardando || esMismoDeclarante}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
          >
            <UserCheck className="h-3.5 w-3.5" />
            {guardando ? "Asignando delegación..." : "Confirmar delegación"}
          </button>
        </>
      }
    >
      {conflicto && (
        <form id="form-asignar-delegacion" onSubmit={manejarEnvio} className="space-y-4">
          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <span className="text-[#64748B]">Referencia de la postulación</span>
              <code className="rounded bg-white px-2 py-0.5 font-mono text-[11px] font-semibold text-[#0F172A]">
                {truncarGuid(conflicto.postulacionId)}
              </code>
            </div>
            {etiquetaConvocatoria && etiquetaConvocatoria !== "—" && (
              <div className="mt-2 flex flex-wrap items-center justify-between gap-2 border-t border-[#E2E8F0] pt-2">
                <span className="text-[#64748B]">Convocatoria</span>
                <span className="font-medium text-[#0F172A]">{etiquetaConvocatoria}</span>
              </div>
            )}
            <div className="mt-2 flex flex-wrap items-center justify-between gap-2 border-t border-[#E2E8F0] pt-2">
              <span className="text-[#64748B]">Declarante inhabilitado</span>
              {nombreDeclarante ? (
                <span className="font-semibold text-[#0F172A]">{nombreDeclarante}</span>
              ) : (
                <code className="font-mono text-[11px] text-[#475569]">
                  Referencia {truncarGuid(conflicto.usuarioDeclaranteId)}
                </code>
              )}
            </div>
          </div>

          {esMismoDeclarante && (
            <div
              role="alert"
              className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-3.5 text-xs text-[#991B1B]"
            >
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
              <div className="space-y-0.5">
                <p className="font-semibold">No puedes autodelegar este conflicto de interés</p>
                <p className="leading-relaxed">
                  Al haber registrado este conflicto de interés, otra persona autorizada sin
                  conflicto sobre la postulación debe designar la Autoridad Delegada.
                </p>
              </div>
            </div>
          )}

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

          <fieldset disabled={guardando || esMismoDeclarante}>
            <legend className="mb-2 text-xs font-semibold text-[#0F172A]">
              Tipo de Autoridad Delegada <span className="text-[#EF4444]">*</span>
            </legend>
            <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
              {(
                [
                  {
                    valor: "COORDINADOR" as const,
                    titulo: "Coordinación alterna",
                    descripcion: "Otro responsable de coordinación habilitado sin conflicto.",
                  },
                  {
                    valor: "DIRECCION" as const,
                    titulo: "Dirección institucional",
                    descripcion: "Autoridad directiva que asume temporalmente el expediente.",
                  },
                ] as const
              ).map((opcion) => {
                const seleccionada = tipoDelegado === opcion.valor;
                return (
                  <label
                    key={opcion.valor}
                    className={`cursor-pointer rounded-xl border p-3 transition-colors ${
                      seleccionada
                        ? "border-[#F97316] bg-[#FFF7ED]"
                        : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"
                    }`}
                  >
                    <div className="flex items-center gap-2">
                      <input
                        type="radio"
                        name="tipo-delegado-conflicto"
                        value={opcion.valor}
                        checked={seleccionada}
                        onChange={() => manejarCambioTipoDelegado(opcion.valor)}
                        className="accent-[#F97316]"
                      />
                      <span className="text-xs font-semibold text-[#0F172A]">{opcion.titulo}</span>
                    </div>
                    <p className="mt-1 pl-5 text-[11px] text-[#64748B]">{opcion.descripcion}</p>
                  </label>
                );
              })}
            </div>
          </fieldset>

          <SelectorUsuarioInterno
            key={`${conflicto.id}-${tipoDelegado}`}
            id="delegado-usuario-selector"
            habilitado={open && !esMismoDeclarante}
            codigoRol={mapearTipoDelegadoACodigoRolPlt(tipoDelegado)}
            excluirSubjectIds={excluirDeclarante}
            valorSubjectId={usuarioDelegadoId}
            onCambiar={(subjectId) => {
              setUsuarioDelegadoId(subjectId);
              setErrorValidacion(null);
            }}
            etiqueta="Persona a delegar"
            etiquetaManual="Identificador de la persona delegada"
            placeholder="Buscar persona elegible por nombre, apellido o correo..."
            obligatorio
            deshabilitado={guardando || esMismoDeclarante}
          />
        </form>
      )}
    </Modal>
  );
}
