"use client";

import { useEffect, useRef, useState, type FormEvent } from "react";
import { AlertTriangle, Info, UserCheck } from "lucide-react";
import {
  humanizarErrorConflictoInteres,
  mapearTipoDelegadoACodigoRolPlt,
  sonIdentificadoresIguales,
  validarIdentificadorEntidad,
} from "@/components/conflictos-interes/conflictos-utils";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import type { UsuarioInternoDto } from "@/lib/api/ms-plt/types";
import {
  listarUsuariosInternos,
  obtenerUsuarioInternoPorId,
} from "@/lib/api/ms-plt/usuarios-internos.service";
import { asignarDelegadoConflictoInteres } from "@/lib/api/ms-pos/conflictos-interes.service";
import type { ConflictoInteresDto, TipoDelegado } from "@/lib/api/ms-pos/types";
import { esGuidValido, truncarGuid } from "@/lib/api/ms-prg/formatters";

interface CandidatoDelegadoOption {
  subjectId: string;
  etiqueta: string;
}

export interface AsignarDelegacionModalProps {
  open: boolean;
  onClose: () => void;
  conflicto: ConflictoInteresDto | null;
  usuarioActualId?: string | null;
  etiquetaConvocatoria?: string;
  onDelegadoAsignado: (conflictoActualizado: ConflictoInteresDto) => void;
}

const MAX_DETALLES_CONCURRENTES = 25;

export function AsignarDelegacionModal({
  open,
  onClose,
  conflicto,
  usuarioActualId = null,
  etiquetaConvocatoria,
  onDelegadoAsignado,
}: AsignarDelegacionModalProps) {
  const [tipoDelegado, setTipoDelegado] = useState<TipoDelegado>("COORDINADOR");
  const [usuarioDelegadoId, setUsuarioDelegadoId] = useState("");
  const [modoManual, setModoManual] = useState(false);

  const [candidatos, setCandidatos] = useState<CandidatoDelegadoOption[]>([]);
  const [cargandoCandidatos, setCargandoCandidatos] = useState(false);
  const [avisoCatalogo, setAvisoCatalogo] = useState<string | null>(null);

  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const estabaAbiertoRef = useRef(false);
  const solicitudCandidatosRef = useRef(0);
  const cacheDetalleUsuarioRef = useRef<Map<string, UsuarioInternoDto>>(new Map());

  const conflictoId = conflicto?.id ?? null;
  const declaranteId = conflicto?.usuarioDeclaranteId ?? null;
  const esMismoDeclarante = Boolean(
    declaranteId && sonIdentificadoresIguales(usuarioActualId, declaranteId),
  );

  useEffect(() => {
    if (!open || !conflictoId) {
      estabaAbiertoRef.current = false;
      setTipoDelegado("COORDINADOR");
      setUsuarioDelegadoId("");
      setModoManual(false);
      setErrorValidacion(null);
      setErrorApi(null);
      return;
    }

    if (!estabaAbiertoRef.current) {
      estabaAbiertoRef.current = true;
      setTipoDelegado("COORDINADOR");
      setUsuarioDelegadoId("");
      setModoManual(false);
      setErrorValidacion(null);
      setErrorApi(null);
    }
  }, [open, conflictoId]);

  useEffect(() => {
    if (!open || !conflictoId || !declaranteId || esMismoDeclarante) {
      solicitudCandidatosRef.current += 1;
      setCandidatos([]);
      setAvisoCatalogo(null);
      setCargandoCandidatos(false);
      return;
    }

    let cancelado = false;
    const solicitudId = ++solicitudCandidatosRef.current;
    const esVigente = () => !cancelado && solicitudCandidatosRef.current === solicitudId;
    const declaranteObjetivoId = declaranteId;

    async function cargarCandidatosBestEffort() {
      setCargandoCandidatos(true);
      setAvisoCatalogo(null);

      try {
        const codigoRol = mapearTipoDelegadoACodigoRolPlt(tipoDelegado);
        const listado = await listarUsuariosInternos({
          estado: "Activo",
          codigoRol,
          pagina: 1,
          tamanoPagina: 100,
        });
        if (!esVigente()) {
          return;
        }

        const activos = listado.elementos
          .filter((item) => item.estado === "ACTIVO")
          .slice(0, MAX_DETALLES_CONCURRENTES);

        if (activos.length === 0) {
          setCandidatos([]);
          setModoManual(true);
          setAvisoCatalogo(
            "No se encontraron personas activas disponibles en el directorio para el tipo seleccionado. Puedes ingresar el identificador del usuario delegado manualmente.",
          );
          return;
        }

        const resultadosDetalle = await Promise.allSettled(
          activos.map(async (resumen) => {
            const enCache = cacheDetalleUsuarioRef.current.get(resumen.id);
            if (enCache) {
              return { resumen, detalle: enCache };
            }
            const detalle = await obtenerUsuarioInternoPorId(resumen.id);
            cacheDetalleUsuarioRef.current.set(resumen.id, detalle);
            return { resumen, detalle };
          }),
        );
        if (!esVigente()) {
          return;
        }

        const elegibles: CandidatoDelegadoOption[] = [];
        const vistos = new Set<string>();

        for (const resultado of resultadosDetalle) {
          if (resultado.status !== "fulfilled") {
            continue;
          }

          const { resumen, detalle } = resultado.value;
          const subjectId = detalle.keycloakSubjectId?.trim() ?? "";
          if (!esGuidValido(subjectId)) {
            continue;
          }

          if (
            sonIdentificadoresIguales(subjectId, declaranteObjetivoId) ||
            sonIdentificadoresIguales(resumen.id, declaranteObjetivoId)
          ) {
            continue;
          }

          const clave = subjectId.toLowerCase();
          if (vistos.has(clave)) {
            continue;
          }
          vistos.add(clave);

          const nombreCompleto = `${resumen.nombres} ${resumen.apellidos}`.trim();
          elegibles.push({
            subjectId,
            etiqueta: nombreCompleto
              ? `${nombreCompleto} — ${resumen.emailLogin}`
              : resumen.emailLogin,
          });
        }

        if (!esVigente()) {
          return;
        }

        setCandidatos(elegibles);

        if (elegibles.length === 0) {
          setModoManual(true);
          setAvisoCatalogo(
            "No fue posible cargar candidatos elegibles desde el directorio interno. Ingresa manualmente el identificador del usuario delegado.",
          );
        } else {
          setModoManual(false);
        }
      } catch {
        if (!esVigente()) {
          return;
        }
        setCandidatos([]);
        setModoManual(true);
        setAvisoCatalogo(
          "No se pudo consultar el directorio interno de usuarios en este momento. Puedes continuar ingresando manualmente el identificador del usuario delegado.",
        );
      } finally {
        if (esVigente()) {
          setCargandoCandidatos(false);
        }
      }
    }

    void cargarCandidatosBestEffort();

    return () => {
      cancelado = true;
    };
  }, [open, conflictoId, declaranteId, tipoDelegado, esMismoDeclarante]);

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
    const errorId = validarIdentificadorEntidad(delegadoLimpio, "identificador del usuario delegado");
    if (errorId) {
      setErrorValidacion(errorId);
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

  return (
    <Modal
      open={open && conflicto !== null}
      onClose={() => {
        if (!guardando) {
          onClose();
        }
      }}
      eyebrow="Evaluación y Comité"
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
              <span className="text-[#64748B]">Identificador de postulación</span>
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
              <code className="font-mono text-[11px] text-[#475569]">
                {truncarGuid(conflicto.usuarioDeclaranteId)}
              </code>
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

          <div className="space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <label
                htmlFor="delegado-usuario-selector"
                className="text-xs font-semibold text-[#0F172A]"
              >
                {modoManual ? "Identificador del usuario delegado" : "Persona a delegar"}{" "}
                <span className="text-[#EF4444]">*</span>
              </label>

              {!cargandoCandidatos && candidatos.length > 0 && (
                <button
                  type="button"
                  disabled={guardando || esMismoDeclarante}
                  onClick={() => {
                    setModoManual((prev) => !prev);
                    setErrorValidacion(null);
                  }}
                  className="text-[11px] font-medium text-[#EA580C] hover:underline disabled:opacity-50"
                >
                  {modoManual ? "Usar directorio disponible" : "Ingresar identificador manualmente"}
                </button>
              )}
            </div>

            {avisoCatalogo && (
              <div className="flex items-start gap-2 rounded-lg border border-[#DBEAFE] bg-[#EFF6FF] px-3 py-2 text-[11px] text-[#1E40AF]">
                <Info className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2563EB]" />
                <span>{avisoCatalogo}</span>
              </div>
            )}

            {cargandoCandidatos ? (
              <Skeleton className="h-10 w-full rounded-lg" />
            ) : !modoManual && candidatos.length > 0 ? (
              <select
                id="delegado-usuario-selector"
                disabled={guardando || esMismoDeclarante}
                value={usuarioDelegadoId}
                onChange={(e) => {
                  setUsuarioDelegadoId(e.target.value);
                  setErrorValidacion(null);
                }}
                className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:bg-[#F8FAFC] disabled:opacity-60"
              >
                <option value="">Selecciona una persona habilitada...</option>
                {candidatos.map((candidato) => (
                  <option key={candidato.subjectId} value={candidato.subjectId}>
                    {candidato.etiqueta}
                  </option>
                ))}
              </select>
            ) : (
              <input
                id="delegado-usuario-selector"
                type="text"
                disabled={guardando || esMismoDeclarante}
                value={usuarioDelegadoId}
                onChange={(e) => {
                  setUsuarioDelegadoId(e.target.value);
                  setErrorValidacion(null);
                }}
                placeholder="Ingresa el identificador del usuario delegado"
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 font-mono text-xs text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
              />
            )}
          </div>
        </form>
      )}
    </Modal>
  );
}
