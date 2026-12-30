"use client";

import { referenciaVisible } from "@/lib/presentacion";
import { useEffect, useState } from "react";
import { CalendarClock, Lock, ShieldAlert, UserCheck } from "lucide-react";
import {
  badgeEstadoSeguimientoConflicto,
  etiquetaRolConflicto,
  etiquetaTipoDelegado,
  humanizarErrorConflictoInteres,
  seleccionarConflictoPropio,
} from "@/components/conflictos-interes/conflictos-utils";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { useDirectorioUsuarios } from "@/components/evaluacion/use-directorio-usuarios";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerConflictosInteresPostulacion } from "@/lib/api/ms-pos/conflictos-interes.service";
import type { ConflictoInteresDto } from "@/lib/api/ms-pos/types";
import { formatearFechaHora } from "@/lib/api/ms-prg/formatters";

export interface DetalleConflictoDrawerProps {
  open: boolean;
  onClose: () => void;
  conflicto?: ConflictoInteresDto | null;
  postulacionId?: string | null;
  usuarioActualId?: string | null;
  etiquetaConvocatoria?: string;
  puedeAsignarDelegacion?: boolean;
  onSolicitarDelegacion?: (conflicto: ConflictoInteresDto) => void;
}

export function DetalleConflictoDrawer({
  open,
  onClose,
  conflicto = null,
  postulacionId = null,
  usuarioActualId = null,
  etiquetaConvocatoria,
  puedeAsignarDelegacion = false,
  onSolicitarDelegacion,
}: DetalleConflictoDrawerProps) {
  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const [conflictoCargado, setConflictoCargado] = useState<ConflictoInteresDto | null>(null);
  const [cargando, setCargando] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [intentoCarga, setIntentoCarga] = useState(0);

  useEffect(() => {
    if (!open) {
      setConflictoCargado(null);
      setErrorCarga(null);
      setCargando(false);
      return;
    }

    if (conflicto) {
      setConflictoCargado(conflicto);
      setErrorCarga(null);
      setCargando(false);
      return;
    }

    if (!postulacionId) {
      setConflictoCargado(null);
      setErrorCarga(null);
      setCargando(false);
      return;
    }

    let cancelado = false;
    setCargando(true);
    setErrorCarga(null);
    setConflictoCargado(null);

    obtenerConflictosInteresPostulacion(postulacionId)
      .then((lista) => {
        if (!cancelado) {
          setConflictoCargado(seleccionarConflictoPropio(lista, usuarioActualId));
        }
      })
      .catch((err: unknown) => {
        if (!cancelado) {
          setErrorCarga(err);
        }
      })
      .finally(() => {
        if (!cancelado) {
          setCargando(false);
        }
      });

    return () => {
      cancelado = true;
    };
  }, [open, conflicto, postulacionId, usuarioActualId, intentoCarga]);

  const activo = conflicto ?? conflictoCargado;
  const badge = activo ? badgeEstadoSeguimientoConflicto(activo.estadoSeguimiento) : null;
  const mostrarBotonDelegar =
    Boolean(activo) &&
    puedeAsignarDelegacion &&
    activo?.estadoSeguimiento === "DELEGACION_PENDIENTE" &&
    Boolean(onSolicitarDelegacion);

  const nombreDeclarante = activo ? obtenerNombrePorSubjectId(activo.usuarioDeclaranteId) : null;
  const nombreDelegado = activo?.usuarioReemplazoDelegadoId
    ? obtenerNombrePorSubjectId(activo.usuarioReemplazoDelegadoId)
    : null;

  return (
    <Drawer
      open={open}
      onClose={onClose}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Detalle del Conflicto de Interés"
      subtitle={
        activo
          ? `${referenciaVisible(activo.postulacionId, "Postulación")}${
              etiquetaConvocatoria && etiquetaConvocatoria !== "—"
                ? ` · ${etiquetaConvocatoria}`
                : ""
            }`
          : postulacionId
            ? referenciaVisible(postulacionId, "Postulación")
            : undefined
      }
      footer={
        <div className="flex w-full flex-wrap items-center justify-end gap-2">
          {mostrarBotonDelegar && activo && onSolicitarDelegacion && (
            <button
              type="button"
              onClick={() => onSolicitarDelegacion(activo)}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
            >
              <UserCheck className="h-3.5 w-3.5" />
              Asignar delegación
            </button>
          )}
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg bg-[#0F172A] px-4 py-2 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B]"
          >
            Cerrar panel
          </button>
        </div>
      }
    >
      {cargando && (
        <div className="space-y-3">
          <Skeleton className="h-16 w-full rounded-xl" />
          <Skeleton className="h-28 w-full rounded-xl" />
          <Skeleton className="h-24 w-full rounded-xl" />
        </div>
      )}

      {!cargando && errorCarga !== null && (
        <div className="space-y-3">
          <ProblemAlert error={humanizarErrorConflictoInteres(errorCarga)} ocultarMetadatosTecnicos />
          {!conflicto && postulacionId && (
            <button
              type="button"
              onClick={() => setIntentoCarga((prev) => prev + 1)}
              className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              Reintentar consulta
            </button>
          )}
        </div>
      )}

      {!cargando && errorCarga === null && !activo && (
        <EmptyState
          icon={<ShieldAlert className="h-5 w-5 text-[#94A3B8]" />}
          title="No se encontró un conflicto de interés registrado"
          description="No existen declaraciones de conflicto de interés visibles para esta postulación."
        />
      )}

      {!cargando && errorCarga === null && activo && (
        <div className="space-y-4 text-xs">
          <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5">
            <div className="flex flex-wrap items-center gap-2">
              {badge && (
                <Badge variant={badge.variant} dot>
                  {badge.label}
                </Badge>
              )}
              <Badge variant="neutral">{etiquetaRolConflicto(activo.rolDeclarante)}</Badge>
            </div>
            {activo.irreversible && (
              <span className="inline-flex items-center gap-1 text-[11px] font-semibold text-[#475569]">
                <Lock className="h-3.5 w-3.5 text-[#F97316]" />
                Registro irreversible
              </span>
            )}
          </div>

          <div className="space-y-2.5 rounded-xl border border-[#E2E8F0] bg-white p-4">
            <h3 className="font-display text-sm font-bold text-[#0F172A]">Resumen del registro</h3>
            <dl className="grid grid-cols-1 gap-2.5 sm:grid-cols-2">
              <div>
                <dt className="text-[11px] text-[#64748B]">Referencia de la postulación</dt>
                <dd className="mt-0.5 font-mono font-semibold text-[#0F172A]">
                  {referenciaVisible(activo.postulacionId, "Postulación")}
                </dd>
              </div>
              <div>
                <dt className="text-[11px] text-[#64748B]">Convocatoria</dt>
                <dd className="mt-0.5 font-medium text-[#0F172A]">
                  {etiquetaConvocatoria && etiquetaConvocatoria !== "—"
                    ? etiquetaConvocatoria
                    : referenciaVisible(activo.convocatoriaId, "Convocatoria")}
                </dd>
              </div>
              <div>
                <dt className="text-[11px] text-[#64748B]">Declarante</dt>
                <dd className="mt-0.5 text-[#0F172A]">
                  {nombreDeclarante ? (
                    <span className="font-semibold">{nombreDeclarante}</span>
                  ) : (
                    <span className="font-mono">{referenciaVisible(activo.usuarioDeclaranteId, "Persona")}</span>
                  )}
                </dd>
              </div>
              <div>
                <dt className="text-[11px] text-[#64748B]">Fecha de declaración</dt>
                <dd className="mt-0.5 inline-flex items-center gap-1 font-medium text-[#0F172A]">
                  <CalendarClock className="h-3.5 w-3.5 text-[#94A3B8]" />
                  {formatearFechaHora(activo.fechaDeclaracion)}
                </dd>
              </div>
            </dl>
          </div>

          <div className="rounded-xl border border-[#E2E8F0] bg-white p-4">
            <h3 className="font-display text-sm font-bold text-[#0F172A]">Motivo justificado</h3>
            <p className="mt-2 whitespace-pre-wrap leading-relaxed text-[#334155]">
              {activo.motivoJustificado}
            </p>
          </div>

          <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
            <h3 className="font-display text-sm font-bold text-[#0F172A]">
              Seguimiento operativo
            </h3>

            {activo.rolDeclarante === "EVALUADOR" ? (
              <dl className="mt-2.5 space-y-2">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <dt className="text-[#64748B]">Asignación reasignada</dt>
                  <dd className="font-mono font-medium text-[#0F172A]">
                    {activo.asignacionReasignadaId
                      ? referenciaVisible(activo.asignacionReasignadaId, "Asignación")
                      : "Sin referencia"}
                  </dd>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <dt className="text-[#64748B]">Asignación de reemplazo</dt>
                  <dd className="font-mono font-medium text-[#0F172A]">
                    {activo.asignacionReemplazoId
                      ? referenciaVisible(activo.asignacionReemplazoId, "Asignación")
                      : "Pendiente de asignar reemplazo"}
                  </dd>
                </div>
              </dl>
            ) : (
              <dl className="mt-2.5 space-y-2">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <dt className="text-[#64748B]">Autoridad Delegada</dt>
                  <dd className="font-medium text-[#0F172A]">
                    {etiquetaTipoDelegado(activo.tipoDelegado)}
                  </dd>
                </div>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <dt className="text-[#64748B]">Persona delegada</dt>
                  <dd className="font-medium text-[#0F172A]">
                    {activo.usuarioReemplazoDelegadoId
                      ? nombreDelegado ?? referenciaVisible(activo.usuarioReemplazoDelegadoId, "Persona")
                      : "Pendiente de designación"}
                  </dd>
                </div>
                {activo.fechaDelegacion && (
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <dt className="text-[#64748B]">Fecha de delegación</dt>
                    <dd className="font-medium text-[#0F172A]">
                      {formatearFechaHora(activo.fechaDelegacion)}
                    </dd>
                  </div>
                )}
              </dl>
            )}
          </div>
        </div>
      )}
    </Drawer>
  );
}
