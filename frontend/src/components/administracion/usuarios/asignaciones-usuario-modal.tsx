"use client";

import { textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { Lock, RefreshCw, School, ShieldCheck, X } from "lucide-react";
import {
  construirAsignacionesSolicitud,
  obtenerIniciales,
  rolRequiereAlcancePrograma,
  type RolOpcionUi,
} from "@/components/administracion/usuarios/usuarios-helpers";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import type { ProgramaAuxiliarOption } from "@/lib/api/ms-pos/types";
import type { UsuarioInternoDto } from "@/lib/api/ms-plt/types";
import {
  actualizarAsignacionesUsuario,
  obtenerUsuarioInternoPorId,
} from "@/lib/api/ms-plt/usuarios-internos.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

export interface AsignacionesUsuarioModalProps {
  usuarioId: string | null;
  onClose: () => void;
  rolesDisponibles: readonly RolOpcionUi[];
  programasDisponibles: readonly ProgramaAuxiliarOption[];
  cargandoProgramas?: boolean;
  onReintentarProgramas?: () => void;
  onActualizado: (usuario: UsuarioInternoDto) => void;
}

export function AsignacionesUsuarioModal({
  usuarioId,
  onClose,
  rolesDisponibles,
  programasDisponibles,
  cargandoProgramas = false,
  onReintentarProgramas,
  onActualizado,
}: AsignacionesUsuarioModalProps) {
  const [detalle, setDetalle] = useState<UsuarioInternoDto | null>(null);
  const [cargando, setCargando] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);

  const [rolesSeleccionados, setRolesSeleccionados] = useState<string[]>([]);
  const [solicitar2FA, setSolicitar2FA] = useState(false);
  const [programaIds, setProgramaIds] = useState<string[]>([]);
  const [programaSelector, setProgramaSelector] = useState("");

  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorGuardar, setErrorGuardar] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  const cargarUsuario = useCallback(async (id: string) => {
    setCargando(true);
    setErrorCarga(null);
    setErrorGuardar(null);
    setErrorValidacion(null);
    try {
      const dto = await obtenerUsuarioInternoPorId(id);
      setDetalle(dto);
      const codigosUnicos = Array.from(new Set(dto.asignaciones.map((a) => a.codigoRol)));
      setRolesSeleccionados(codigosUnicos);
      setSolicitar2FA(dto.requiere2FA);
      setProgramaIds([...dto.programaIds]);
      setProgramaSelector("");
    } catch (error) {
      setErrorCarga(error);
    } finally {
      setCargando(false);
    }
  }, []);

  useEffect(() => {
    if (!usuarioId) {
      setDetalle(null);
      return;
    }
    void cargarUsuario(usuarioId);
  }, [usuarioId, cargarUsuario]);

  const esInactivo = detalle?.estado === "INACTIVO";

  const requiereAlcancePrograma = useMemo(
    () => rolesSeleccionados.some((codigo) => rolRequiereAlcancePrograma(codigo)),
    [rolesSeleccionados],
  );

  const exige2FAPorRol = useMemo(
    () =>
      rolesSeleccionados.some((codigo) => {
        const encontrado = rolesDisponibles.find((r) => r.codigo === codigo);
        return encontrado?.exige2FA ?? false;
      }),
    [rolesSeleccionados, rolesDisponibles],
  );

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const p of programasDisponibles) {
      mapa.set(p.id, p.nombre);
    }
    return mapa;
  }, [programasDisponibles]);

  const programasNoAgregados = useMemo(
    () => programasDisponibles.filter((p) => !programaIds.includes(p.id)),
    [programasDisponibles, programaIds],
  );

  function alternarRol(codigoRol: string) {
    setRolesSeleccionados((prev) =>
      prev.includes(codigoRol) ? prev.filter((item) => item !== codigoRol) : [...prev, codigoRol],
    );
  }

  function agregarProgramaPorSelector(id: string) {
    if (!id || programaIds.includes(id)) return;
    setProgramaIds((prev) => [...prev, id]);
    setProgramaSelector("");
  }

  function quitarPrograma(id: string) {
    setProgramaIds((prev) => prev.filter((item) => item !== id));
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!detalle || esInactivo) return;

    setErrorValidacion(null);
    setErrorGuardar(null);

    if (rolesSeleccionados.length === 0) {
      setErrorValidacion("El usuario debe mantener al menos un rol asignado.");
      return;
    }
    if (requiereAlcancePrograma && programaIds.length === 0) {
      setErrorValidacion(
        "Los roles Coordinador de Programa y Miembro del Comité exigen al menos un programa asignado.",
      );
      return;
    }

    setGuardando(true);
    try {
      const actualizado = await actualizarAsignacionesUsuario(detalle.id, {
        solicitar2FA: exige2FAPorRol || solicitar2FA,
        asignaciones: construirAsignacionesSolicitud(rolesSeleccionados, programaIds),
        versionEsperada: detalle.version,
      });
      onActualizado(actualizado);
      onClose();
    } catch (error) {
      setErrorGuardar(error);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={usuarioId !== null}
      onClose={guardando ? () => undefined : onClose}
      title="Gestionar Roles y Alcance"
      subtitle="Actualiza los roles asignados y los programas de beca habilitados para esta cuenta."
      eyebrow="Usuarios Internos"
      maxWidthClass="max-w-2xl"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            {esInactivo ? "Cerrar" : "Cancelar"}
          </button>
          {!esInactivo && (
            <button
              type="submit"
              form="form-asignaciones-usuario"
              disabled={guardando || cargando || !detalle}
              className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
            >
              {guardando ? "Guardando..." : "Guardar cambios"}
            </button>
          )}
        </>
      }
    >
      {cargando ? (
        <div className="space-y-4">
          <Skeleton className="h-16 w-full rounded-xl" />
          <Skeleton className="h-28 w-full rounded-xl" />
          <Skeleton className="h-20 w-full rounded-xl" />
        </div>
      ) : errorCarga !== null ? (
        <div className="space-y-3">
          <ProblemAlert
            error={humanizarErrorServidor(errorCarga, mapaProgramas)}
            ocultarMetadatosTecnicos
          />
          {usuarioId && (
            <button
              type="button"
              onClick={() => void cargarUsuario(usuarioId)}
              className="text-xs font-semibold text-[#EA580C] underline-offset-2 hover:underline"
            >
              Reintentar carga
            </button>
          )}
        </div>
      ) : detalle ? (
        <form id="form-asignaciones-usuario" noValidate onSubmit={manejarEnvio} className="space-y-4">
          {esInactivo && (
            <div
              role="status"
              className="flex items-start gap-2.5 rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] px-3.5 py-2.5 text-xs text-[#1E40AF]"
            >
              <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
              <p>
                Esta cuenta está inactiva. Sus roles y alcances se muestran en modo solo lectura;
                reactiva la cuenta para editarlos.
              </p>
            </div>
          )}

          {errorValidacion && (
            <div
              role="alert"
              className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs font-medium text-[#991B1B]"
            >
              {errorValidacion}
            </div>
          )}

          {errorGuardar !== null && (
            <div className="space-y-2">
              <ProblemAlert
                error={humanizarErrorServidor(errorGuardar, mapaProgramas)}
                ocultarMetadatosTecnicos
                onDismiss={() => setErrorGuardar(null)}
              />
              <button
                type="button"
                onClick={() => void cargarUsuario(detalle.id)}
                className="text-xs font-semibold text-[#EA580C] underline-offset-2 hover:underline"
              >
                Recargar estado vigente del usuario
              </button>
            </div>
          )}

          {/* Resumen de la cuenta */}
          <div className="flex flex-col gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-center gap-3">
              <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full border border-[#FED7AA] bg-[#FFF7ED] font-display text-sm font-bold text-[#EA580C]">
                {obtenerIniciales(detalle.nombres, detalle.apellidos)}
              </span>
              <div>
                <p className="text-sm font-semibold text-[#0F172A]">
                  {textoVisible(detalle.nombres)} {textoVisible(detalle.apellidos)}
                </p>
                <p className="text-xs text-[#64748B]">
                  {textoVisible(detalle.emailLogin, "Correo no disponible")} ·{" "}
                  {detalle.tipoUsuario === "ENLACE_INSTITUCIONAL"
                    ? "Enlace Universitario"
                    : "Personal Interno"}
                </p>
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-1.5">
              {detalle.estado === "ACTIVO" && <Badge variant="success">Activo</Badge>}
              {detalle.estado === "PENDIENTE_ACTIVACION" && (
                <Badge variant="warning">Pendiente de activación</Badge>
              )}
              {detalle.estado === "INACTIVO" && <Badge variant="neutral">Inactivo</Badge>}

              {detalle.requiere2FA ? (
                <Badge variant="success">
                  <ShieldCheck className="h-3 w-3" />
                  2FA obligatorio
                </Badge>
              ) : (
                <Badge variant="neutral">2FA opcional</Badge>
              )}
            </div>
          </div>

          {/* Roles */}
          <div className="space-y-2">
            <span className="block text-xs font-semibold uppercase tracking-wider text-[#475569]">
              Roles asignados
            </span>
            <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
              {rolesDisponibles.map((rol) => {
                const marcado = rolesSeleccionados.includes(rol.codigo);
                return (
                  <label
                    key={rol.codigo}
                    className={`flex items-center gap-2.5 rounded-lg border px-3 py-2 text-sm transition-colors ${
                      esInactivo ? "cursor-not-allowed opacity-75" : "cursor-pointer"
                    } ${
                      marcado
                        ? "border-[#FED7AA] bg-[#FFF7ED] text-[#0F172A]"
                        : "border-[#F1F5F9] bg-[#F8FAFC] text-[#334155] hover:border-[#E2E8F0]"
                    }`}
                  >
                    <input
                      type="checkbox"
                      checked={marcado}
                      onChange={() => alternarRol(rol.codigo)}
                      disabled={guardando || esInactivo}
                      className="h-4 w-4 shrink-0 rounded border-[#CBD5E1] accent-[#F97316]"
                    />
                    <span className="font-medium">{rol.nombre}</span>
                  </label>
                );
              })}
            </div>
          </div>

          {/* Estado / requisito 2FA */}
          {exige2FAPorRol ? (
            <div className="flex items-start gap-2.5 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-xs text-[#166534]">
              <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
              <div>
                <p className="font-semibold">Verificación en dos pasos (2FA) obligatoria</p>
                <p className="mt-0.5 opacity-90">
                  Los roles seleccionados exigen verificación en dos pasos al iniciar sesión.
                </p>
              </div>
            </div>
          ) : (
            <label className="flex cursor-pointer items-center justify-between gap-3 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs">
              <div>
                <p className="font-semibold text-[#0F172A]">
                  Exigir verificación en dos pasos (2FA)
                </p>
                <p className="text-[#64748B]">
                  Opcional para los roles actualmente seleccionados.
                </p>
              </div>
              <input
                type="checkbox"
                checked={solicitar2FA}
                onChange={(e) => setSolicitar2FA(e.target.checked)}
                disabled={guardando || esInactivo}
                className="h-4 w-4 shrink-0 rounded border-[#CBD5E1] accent-[#F97316]"
              />
            </label>
          )}

          {/* Alcance condicional por programa */}
          {requiereAlcancePrograma && (
            <div className="space-y-3 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-4">
              <div className="flex items-center justify-between gap-2">
                <div className="flex items-center gap-2 text-xs font-semibold text-[#C2410C]">
                  <School className="h-4 w-4 shrink-0" />
                  <span>
                    Alcance por Programa de Beca (obligatorio para Coordinador / Comité)
                  </span>
                </div>
                <span className="text-[11px] font-medium text-[#EA580C] tabular-nums">
                  {programaIds.length} {programaIds.length === 1 ? "asignado" : "asignados"}
                </span>
              </div>

              <div className="flex flex-wrap items-center gap-2">
                {programaIds.map((id, idx) => {
                  const nombrePrograma = mapaProgramas.get(id);
                  const etiqueta =
                    nombrePrograma ??
                    (programaIds.length > 1
                      ? `Programa asignado ${idx + 1}`
                      : "Programa asignado");
                  return (
                    <span
                      key={id}
                      className="inline-flex items-center gap-1.5 rounded-full border border-[#FED7AA] bg-white px-2.5 py-1 text-xs font-medium text-[#0F172A]"
                      title={etiqueta}
                    >
                      <span>{etiqueta}</span>
                      {!esInactivo && (
                        <button
                          type="button"
                          onClick={() => quitarPrograma(id)}
                          aria-label={`Quitar ${etiqueta}`}
                          className="rounded-full text-[#64748B] hover:text-[#0F172A]"
                        >
                          <X className="h-3 w-3" />
                        </button>
                      )}
                    </span>
                  );
                })}

                {!esInactivo && programasNoAgregados.length > 0 && (
                  <select
                    value={programaSelector}
                    onChange={(e) => agregarProgramaPorSelector(e.target.value)}
                    disabled={guardando}
                    aria-label="Seleccionar programa de beca para agregar"
                    className="rounded-full border border-[#FED7AA] bg-white px-3 py-1 text-xs font-medium text-[#C2410C] focus:border-[#F97316] focus:outline-none"
                  >
                    <option value="">+ Agregar programa</option>
                    {programasNoAgregados.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.nombre} ({p.codigo})
                      </option>
                    ))}
                  </select>
                )}
              </div>

              {programasDisponibles.length === 0 && (
                <div className="flex flex-col gap-2 rounded-lg border border-[#FDBA74] bg-white/80 px-3 py-2.5 text-xs text-[#9A3412] sm:flex-row sm:items-center sm:justify-between">
                  <p>
                    No se pudo cargar el catálogo de Programas de Beca. Verifica que el servicio de
                    programas esté activo para seleccionarlos por nombre.
                  </p>
                  {onReintentarProgramas && (
                    <button
                      type="button"
                      onClick={onReintentarProgramas}
                      disabled={cargandoProgramas}
                      className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#FED7AA] bg-white px-2.5 py-1.5 text-xs font-semibold text-[#C2410C] transition-colors hover:bg-[#FFEDD5] disabled:opacity-60"
                    >
                      <RefreshCw className={`h-3 w-3 ${cargandoProgramas ? "animate-spin" : ""}`} />
                      {cargandoProgramas ? "Cargando..." : "Reintentar"}
                    </button>
                  )}
                </div>
              )}
            </div>
          )}
        </form>
      ) : null}
    </Modal>
  );
}
