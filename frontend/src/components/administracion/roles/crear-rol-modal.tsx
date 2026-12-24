"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { Search } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { crearRol } from "@/lib/api/ms-plt/roles.service";
import type { PermisoDto, RolDto } from "@/lib/api/ms-plt/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const MAPA_NOMBRES_VACIO = new Map<string, string>();

export interface CrearRolModalProps {
  open: boolean;
  onClose: () => void;
  catalogoPermisos: readonly PermisoDto[];
  onCreado: (rol: RolDto) => void;
}

export function CrearRolModal({
  open,
  onClose,
  catalogoPermisos,
  onCreado,
}: CrearRolModalProps) {
  const [nombre, setNombre] = useState("");
  const [descripcion, setDescripcion] = useState("");
  const [exige2FA, setExige2FA] = useState(true);
  const [permisosSeleccionados, setPermisosSeleccionados] = useState<string[]>([]);
  const [busquedaPermiso, setBusquedaPermiso] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  useEffect(() => {
    if (!open) return;
    setNombre("");
    setDescripcion("");
    setExige2FA(true);
    setPermisosSeleccionados([]);
    setBusquedaPermiso("");
    setErrorValidacion(null);
    setErrorServidor(null);
  }, [open]);

  const permisosPorModulo = useMemo(() => {
    const q = busquedaPermiso.trim().toLowerCase();
    const grupos = new Map<string, PermisoDto[]>();
    for (const permiso of catalogoPermisos) {
      const coincide =
        !q ||
        permiso.nombre.toLowerCase().includes(q) ||
        permiso.descripcion.toLowerCase().includes(q) ||
        permiso.modulo.toLowerCase().includes(q) ||
        permiso.codigo.toLowerCase().includes(q);
      if (!coincide) continue;

      const actual = grupos.get(permiso.modulo) ?? [];
      actual.push(permiso);
      grupos.set(permiso.modulo, actual);
    }
    return Array.from(grupos.entries());
  }, [catalogoPermisos, busquedaPermiso]);

  function alternarPermiso(codigoPermiso: string) {
    setPermisosSeleccionados((prev) =>
      prev.includes(codigoPermiso)
        ? prev.filter((item) => item !== codigoPermiso)
        : [...prev, codigoPermiso],
    );
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);

    const nombreLimpio = nombre.trim();
    const descripcionLimpia = descripcion.trim();

    if (nombreLimpio.length < 3) {
      setErrorValidacion("El nombre del rol debe tener al menos 3 caracteres.");
      return;
    }
    if (permisosSeleccionados.length === 0) {
      setErrorValidacion("Debes asignar al menos un permiso del catálogo al nuevo rol.");
      return;
    }

    setGuardando(true);
    try {
      const creado = await crearRol({
        codigo: null,
        nombre: nombreLimpio,
        descripcion: descripcionLimpia || null,
        exige2FA,
        permisosCodigos: permisosSeleccionados,
      });
      onCreado(creado);
      onClose();
    } catch (error) {
      setErrorServidor(error);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={guardando ? () => undefined : onClose}
      title="Crear rol personalizado"
      subtitle="Define el nombre, la exigencia de verificación en dos pasos y los permisos habilitados para este rol."
      eyebrow="Roles y Permisos"
      maxWidthClass="max-w-2xl"
      footer={
        <>
          <span className="mr-auto text-xs font-medium text-[#64748B] tabular-nums">
            {permisosSeleccionados.length}{" "}
            {permisosSeleccionados.length === 1 ? "permiso seleccionado" : "permisos seleccionados"}
          </span>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-crear-rol"
            disabled={guardando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
          >
            {guardando ? "Creando rol..." : "Crear rol"}
          </button>
        </>
      }
    >
      <form id="form-crear-rol" noValidate onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs font-medium text-[#991B1B]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert
          error={humanizarErrorServidor(errorServidor, MAPA_NOMBRES_VACIO)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorServidor(null)}
        />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label
              htmlFor="nuevo-rol-nombre"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Nombre del rol *
            </label>
            <input
              id="nuevo-rol-nombre"
              type="text"
              value={nombre}
              onChange={(e) => setNombre(e.target.value)}
              disabled={guardando}
              placeholder="Ej. Analista de Soporte"
              maxLength={100}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
            />
          </div>

          <div className="flex items-center justify-between rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5">
            <div>
              <p className="text-xs font-semibold text-[#0F172A]">Exige 2FA obligatorio</p>
              <p className="text-[11px] text-[#64748B]">Verificación en dos pasos al iniciar sesión</p>
            </div>
            <label className="relative inline-flex cursor-pointer items-center">
              <input
                type="checkbox"
                checked={exige2FA}
                onChange={(e) => setExige2FA(e.target.checked)}
                disabled={guardando}
                className="peer sr-only"
              />
              <span className="h-6 w-10 rounded-full bg-[#CBD5E1] transition-colors peer-checked:bg-[#10B981] after:absolute after:left-0.5 after:top-0.5 after:h-5 after:w-5 after:rounded-full after:bg-white after:transition-transform peer-checked:after:translate-x-4" />
            </label>
          </div>
        </div>

        <div>
          <label
            htmlFor="nuevo-rol-descripcion"
            className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
          >
            Descripción
          </label>
          <input
            id="nuevo-rol-descripcion"
            type="text"
            value={descripcion}
            onChange={(e) => setDescripcion(e.target.value)}
            disabled={guardando}
            placeholder="Describe brevemente la responsabilidad de este rol."
            maxLength={300}
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
          />
        </div>

        <div className="space-y-3 pt-1">
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
            <span className="text-xs font-semibold uppercase tracking-wider text-[#475569]">
              Permisos asignados *
            </span>
            <div className="relative w-full sm:w-64">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-3.5 w-3.5 -translate-y-1/2 text-[#64748B]" />
              <input
                type="search"
                value={busquedaPermiso}
                onChange={(e) => setBusquedaPermiso(e.target.value)}
                placeholder="Buscar permiso..."
                aria-label="Buscar permisos para el nuevo rol"
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-1.5 pl-8 pr-3 text-xs text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none"
              />
            </div>
          </div>

          <div className="max-h-72 space-y-3 overflow-y-auto pr-1">
            {permisosPorModulo.length === 0 ? (
              <p className="rounded-lg border border-dashed border-[#CBD5E1] py-6 text-center text-xs text-[#64748B]">
                No se encontraron permisos que coincidan con la búsqueda.
              </p>
            ) : (
              permisosPorModulo.map(([modulo, items]) => (
                <div
                  key={modulo}
                  className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3"
                >
                  <div className="mb-2 flex items-center justify-between">
                    <h3 className="text-xs font-semibold text-[#0F172A]">{modulo}</h3>
                    <span className="text-[11px] text-[#64748B] tabular-nums">
                      {items.length} {items.length === 1 ? "permiso" : "permisos"}
                    </span>
                  </div>
                  <div className="space-y-1.5">
                    {items.map((permiso) => {
                      const marcado = permisosSeleccionados.includes(permiso.codigo);
                      return (
                        <label
                          key={permiso.id}
                          className="flex cursor-pointer items-center justify-between gap-2 rounded-md border border-[#F1F5F9] bg-white px-3 py-2 transition-colors hover:border-[#E2E8F0]"
                        >
                          <span className="flex min-w-0 flex-1 items-start gap-2.5">
                            <input
                              type="checkbox"
                              checked={marcado}
                              onChange={() => alternarPermiso(permiso.codigo)}
                              disabled={guardando}
                              className="mt-0.5 h-4 w-4 shrink-0 rounded border-[#CBD5E1] accent-[#F97316]"
                            />
                            <span className="flex min-w-0 flex-col">
                              <span className="text-xs font-medium text-[#0F172A]">
                                {permiso.nombre}
                              </span>
                              <span className="text-[11px] text-[#64748B]">
                                {permiso.descripcion}
                              </span>
                            </span>
                          </span>
                          {permiso.esSensible && <Badge variant="warning">Sensible</Badge>}
                        </label>
                      );
                    })}
                  </div>
                </div>
              ))
            )}
          </div>
        </div>
      </form>
    </Modal>
  );
}
