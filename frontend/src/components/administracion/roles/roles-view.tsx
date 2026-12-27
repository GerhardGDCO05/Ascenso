"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import {
  CheckCircle2,
  Lock,
  Plus,
  RefreshCw,
  Search,
  ShieldAlert,
  ShieldCheck,
  Trash2,
  X,
} from "lucide-react";
import { AdministracionSubnav } from "@/components/administracion/administracion-subnav";
import { CrearRolModal } from "@/components/administracion/roles/crear-rol-modal";
import { PermissionGate } from "@/components/auth/permission-gate";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  actualizarRol,
  eliminarRol,
  listarPermisos,
  listarRoles,
  obtenerRolPorId,
} from "@/lib/api/ms-plt/roles.service";
import type { PermisoDto, RolDto, RolResumenDto } from "@/lib/api/ms-plt/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const MAPA_NOMBRES_VACIO = new Map<string, string>();
const ROLES_SISTEMA_2FA_OBLIGATORIO = new Set([
  "DIRECCION",
  "COORDINADOR_PROGRAMA",
  "MIEMBRO_COMITE",
  "ADMIN_FINANCIERO",
  "AUDITOR_INTERNO",
  "AUDITOR_EXTERNO",
]);

function conjuntosIguales(a: readonly string[], b: readonly string[]): boolean {
  if (a.length !== b.length) return false;
  const setA = new Set(a);
  return b.every((item) => setA.has(item));
}

function RolesContenido() {
  const [roles, setRoles] = useState<RolResumenDto[]>([]);
  const [catalogoPermisos, setCatalogoPermisos] = useState<PermisoDto[]>([]);
  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [busquedaRol, setBusquedaRol] = useState("");
  const [modalCrearAbierto, setModalCrearAbierto] = useState(false);

  // Panel derecho: rol seleccionado en edición (version se mantiene oculta en estado)
  const [rolDetalle, setRolDetalle] = useState<RolDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);
  const [nombreEdit, setNombreEdit] = useState("");
  const [descripcionEdit, setDescripcionEdit] = useState("");
  const [exige2FAEdit, setExige2FAEdit] = useState(false);
  const [permisosEdit, setPermisosEdit] = useState<string[]>([]);
  const [busquedaPermiso, setBusquedaPermiso] = useState("");
  const [guardandoEdicion, setGuardandoEdicion] = useState(false);
  const [errorGuardar, setErrorGuardar] = useState<unknown>(null);

  // Eliminación de rol personalizado
  const [rolEliminar, setRolEliminar] = useState<RolResumenDto | null>(null);
  const [eliminando, setEliminando] = useState(false);
  const [errorEliminar, setErrorEliminar] = useState<unknown>(null);

  // Confirmación al revocar permisos o desactivar 2FA
  const [confirmacionGuardadoAbierta, setConfirmacionGuardadoAbierta] = useState(false);

  const cargarDetalleRol = useCallback(async (rolId: string) => {
    setCargandoDetalle(true);
    setErrorDetalle(null);
    setErrorGuardar(null);
    try {
      const detalle = await obtenerRolPorId(rolId);
      setRolDetalle(detalle);
      setNombreEdit(detalle.nombre);
      setDescripcionEdit(detalle.descripcion);
      setExige2FAEdit(detalle.exige2FA);
      setPermisosEdit([...detalle.permisosCodigos]);
      setBusquedaPermiso("");
    } catch (error) {
      setErrorDetalle(error);
    } finally {
      setCargandoDetalle(false);
    }
  }, []);

  const cargarDatos = useCallback(
    async (seleccionarRolId?: string) => {
      setCargando(true);
      setErrorCarga(null);
      try {
        const [listaRoles, listaPermisos] = await Promise.all([listarRoles(), listarPermisos()]);
        setRoles(listaRoles);
        setCatalogoPermisos(listaPermisos);

        const objetivoId = seleccionarRolId ?? listaRoles[0]?.id;
        if (objetivoId) {
          void cargarDetalleRol(objetivoId);
        } else {
          setRolDetalle(null);
        }
      } catch (error) {
        setErrorCarga(error);
      } finally {
        setCargando(false);
      }
    },
    [cargarDetalleRol],
  );

  useEffect(() => {
    void cargarDatos();
  }, [cargarDatos]);

  const rolesFiltrados = useMemo(() => {
    const q = busquedaRol.trim().toLowerCase();
    if (!q) return roles;
    return roles.filter(
      (rol) =>
        rol.nombre.toLowerCase().includes(q) ||
        rol.descripcion.toLowerCase().includes(q) ||
        rol.codigo.toLowerCase().includes(q),
    );
  }, [roles, busquedaRol]);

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

      const lista = grupos.get(permiso.modulo) ?? [];
      lista.push(permiso);
      grupos.set(permiso.modulo, lista);
    }
    return Array.from(grupos.entries());
  }, [catalogoPermisos, busquedaPermiso]);

  const tieneCambiosSinGuardar = useMemo(() => {
    if (!rolDetalle) return false;
    return (
      nombreEdit.trim() !== rolDetalle.nombre.trim() ||
      descripcionEdit.trim() !== rolDetalle.descripcion.trim() ||
      exige2FAEdit !== rolDetalle.exige2FA ||
      !conjuntosIguales(permisosEdit, rolDetalle.permisosCodigos)
    );
  }, [rolDetalle, nombreEdit, descripcionEdit, exige2FAEdit, permisosEdit]);

  function alternarPermiso(codigoPermiso: string) {
    setPermisosEdit((prev) =>
      prev.includes(codigoPermiso)
        ? prev.filter((item) => item !== codigoPermiso)
        : [...prev, codigoPermiso],
    );
  }

  function descartarCambios() {
    if (!rolDetalle) return;
    setNombreEdit(rolDetalle.nombre);
    setDescripcionEdit(rolDetalle.descripcion);
    setExige2FAEdit(rolDetalle.exige2FA);
    setPermisosEdit([...rolDetalle.permisosCodigos]);
    setErrorGuardar(null);
  }

  const es2FAProtegido = Boolean(
    rolDetalle?.esSistema && ROLES_SISTEMA_2FA_OBLIGATORIO.has(rolDetalle.codigo.toUpperCase()),
  );

  const permisosRevocados = useMemo(() => {
    if (!rolDetalle) return [];
    const actual = new Set(permisosEdit);
    return rolDetalle.permisosCodigos.filter((codigo) => !actual.has(codigo));
  }, [rolDetalle, permisosEdit]);

  const desactiva2FA = Boolean(rolDetalle?.exige2FA && !exige2FAEdit);

  async function ejecutarGuardadoRol() {
    if (!rolDetalle) return;
    const nombreLimpio = nombreEdit.trim();

    setGuardandoEdicion(true);
    setErrorGuardar(null);
    setConfirmacionGuardadoAbierta(false);
    try {
      const actualizado = await actualizarRol(rolDetalle.id, {
        nombre: nombreLimpio,
        descripcion: descripcionEdit.trim() || null,
        exige2FA: es2FAProtegido ? true : exige2FAEdit,
        permisosCodigos: permisosEdit,
        versionEsperada: rolDetalle.version,
      });

      setRolDetalle(actualizado);
      setNombreEdit(actualizado.nombre);
      setDescripcionEdit(actualizado.descripcion);
      setExige2FAEdit(actualizado.exige2FA);
      setPermisosEdit([...actualizado.permisosCodigos]);

      const listaActualizada = await listarRoles();
      setRoles(listaActualizada);
      setMensajeExito(`Los cambios del rol "${actualizado.nombre}" se guardaron correctamente.`);
    } catch (error) {
      setErrorGuardar(error);
    } finally {
      setGuardandoEdicion(false);
    }
  }

  function guardarCambiosRol() {
    if (!rolDetalle || !tieneCambiosSinGuardar) return;

    const nombreLimpio = nombreEdit.trim();
    if (nombreLimpio.length < 3) {
      setErrorGuardar(new Error("El nombre del rol debe tener al menos 3 caracteres."));
      return;
    }
    if (permisosEdit.length === 0) {
      setErrorGuardar(new Error("Un rol debe conservar al menos un permiso del catálogo."));
      return;
    }

    if (permisosRevocados.length > 0 || desactiva2FA) {
      setConfirmacionGuardadoAbierta(true);
      return;
    }

    void ejecutarGuardadoRol();
  }

  function manejarRolCreado(creado: RolDto) {
    setMensajeExito(`Rol personalizado "${creado.nombre}" creado correctamente.`);
    void cargarDatos(creado.id);
  }

  async function confirmarEliminacionRol() {
    if (!rolEliminar) return;

    setEliminando(true);
    setErrorEliminar(null);
    try {
      await eliminarRol(rolEliminar.id, rolEliminar.version);
      const nombreEliminado = rolEliminar.nombre;
      const fueSeleccionado = rolDetalle?.id === rolEliminar.id;
      setRolEliminar(null);
      setMensajeExito(`Rol personalizado "${nombreEliminado}" eliminado correctamente.`);
      void cargarDatos(fueSeleccionado ? undefined : rolDetalle?.id);
    } catch (error) {
      setErrorEliminar(error);
    } finally {
      setEliminando(false);
    }
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <AdministracionSubnav />
        <button
          type="button"
          onClick={() => void cargarDatos(rolDetalle?.id)}
          disabled={cargando}
          className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs font-medium text-[#475569] shadow-2xs transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-60"
        >
          <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
          Actualizar
        </button>
      </div>

      {/* Encabezado de página */}
      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[28px]">
            Roles y Permisos
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Gestiona el alcance de acceso y la matriz de permisos de los roles institucionales.
          </p>
        </div>

        <button
          type="button"
          onClick={() => setModalCrearAbierto(true)}
          className="inline-flex shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
        >
          <Plus className="h-4 w-4" />
          Crear rol personalizado
        </button>
      </div>

      {mensajeExito && (
        <div
          role="status"
          className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-sm text-[#166534]"
        >
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
            <span className="font-medium">{mensajeExito}</span>
          </div>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold underline-offset-2 hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <ProblemAlert
        error={humanizarErrorServidor(errorCarga, MAPA_NOMBRES_VACIO)}
        ocultarMetadatosTecnicos
        onDismiss={() => setErrorCarga(null)}
      />

      {/* Espacio de trabajo en 2 columnas: Catálogo de Roles + Matriz lateral */}
      <div className="grid grid-cols-1 items-start gap-6 xl:grid-cols-12">
        {/* Columna izquierda: Catálogo de Roles */}
        <div
          className={`overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs ${
            rolDetalle || cargandoDetalle ? "xl:col-span-7 2xl:col-span-8" : "xl:col-span-12"
          }`}
        >
          <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-center gap-2.5">
              <h2 className="font-display text-base font-semibold text-[#0F172A]">
                Catálogo de Roles
              </h2>
              <span className="rounded-full bg-[#F1F5F9] px-2.5 py-0.5 text-xs font-medium text-[#475569] tabular-nums">
                {rolesFiltrados.length} {rolesFiltrados.length === 1 ? "visible" : "visibles"}
              </span>
            </div>

            <div className="relative w-full sm:w-64">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#64748B]" />
              <input
                type="search"
                value={busquedaRol}
                onChange={(e) => setBusquedaRol(e.target.value)}
                placeholder="Buscar por nombre..."
                aria-label="Buscar roles por nombre"
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-1.5 pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none"
              />
            </div>
          </div>

          {cargando ? (
            <div className="space-y-3 p-5">
              <Skeleton className="h-11 w-full" />
              <Skeleton className="h-11 w-full" />
              <Skeleton className="h-11 w-full" />
              <Skeleton className="h-11 w-full" />
            </div>
          ) : rolesFiltrados.length === 0 && Boolean(errorCarga) ? null : rolesFiltrados.length === 0 ? (
            <div className="p-6">
              <EmptyState
                icon={<ShieldCheck className="h-5 w-5" />}
                title="No se encontraron roles"
                description={
                  busquedaRol
                    ? "Prueba ajustando el texto de búsqueda para ver otros roles registrados."
                    : "Aún no hay roles disponibles en el servidor."
                }
                action={
                  busquedaRol ? (
                    <button
                      type="button"
                      onClick={() => setBusquedaRol("")}
                      className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
                    >
                      Limpiar búsqueda
                    </button>
                  ) : undefined
                }
              />
            </div>
          ) : (
            <div className="overflow-x-auto">
              <table className="w-full border-collapse text-left">
                <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC]">
                  <tr>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Nombre
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Tipo
                    </th>
                    <th className="whitespace-nowrap px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Exige 2FA
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Permisos
                    </th>
                    <th className="px-4 py-3 text-right text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Acciones
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9]">
                  {rolesFiltrados.map((rol) => {
                    const seleccionado = rolDetalle?.id === rol.id;
                    return (
                      <tr
                        key={rol.id}
                        aria-selected={seleccionado}
                        className={`transition-colors ${
                          seleccionado
                            ? "bg-[#FFEDD5]/80 shadow-[inset_4px_0_0_0_#F97316,inset_0_1px_0_0_#FDBA74,inset_0_-1px_0_0_#FDBA74]"
                            : "bg-white hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <td className="max-w-xs px-4 py-3.5">
                          <div className="flex flex-col gap-0.5">
                            <span
                              className={`text-sm ${
                                seleccionado
                                  ? "font-semibold text-[#9A3412]"
                                  : "font-medium text-[#0F172A]"
                              }`}
                            >
                              {rol.nombre}
                            </span>
                            {rol.descripcion && (
                              <span
                                className={`text-xs leading-snug ${
                                  seleccionado ? "text-[#C2410C]" : "text-[#64748B]"
                                }`}
                              >
                                {rol.descripcion}
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="px-4 py-3.5">
                          {rol.esSistema ? (
                            <Badge variant="neutral">
                              <Lock className="h-3 w-3" />
                              Sistema · Protegido
                            </Badge>
                          ) : (
                            <Badge variant="primary">Personalizado</Badge>
                          )}
                        </td>
                        <td className="px-4 py-3.5">
                          {rol.exige2FA ? (
                            <Badge variant="success">
                              <ShieldCheck className="h-3 w-3" />
                              2FA Obligatorio
                            </Badge>
                          ) : (
                            <Badge variant="neutral">Opcional / Sin 2FA</Badge>
                          )}
                        </td>
                        <td className="whitespace-nowrap px-4 py-3.5 text-sm text-[#0F172A] tabular-nums">
                          {rol.cantidadPermisos} perm.
                        </td>
                        <td className="px-4 py-3.5 text-right">
                          <div className="inline-flex items-center justify-end gap-1.5">
                            <button
                              type="button"
                              onClick={() => void cargarDetalleRol(rol.id)}
                              className={`whitespace-nowrap rounded-lg border px-2.5 py-1.5 text-xs font-semibold transition-colors ${
                                seleccionado
                                  ? "border-[#EA580C] bg-[#F97316] text-white shadow-2xs"
                                  : "border-[#E2E8F0] bg-white font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
                              }`}
                            >
                              {seleccionado ? "Editando" : "Ver matriz"}
                            </button>

                            {rol.esSistema ? (
                              <button
                                type="button"
                                disabled
                                title="Rol de sistema protegido contra eliminación"
                                aria-label="Rol de sistema protegido contra eliminación"
                                className="inline-flex h-8 w-8 cursor-not-allowed items-center justify-center rounded-lg border border-[#E2E8F0] bg-[#F1F5F9] text-[#94A3B8] opacity-60"
                              >
                                <Trash2 className="h-3.5 w-3.5" />
                              </button>
                            ) : (
                              <button
                                type="button"
                                onClick={() => {
                                  setErrorEliminar(null);
                                  setRolEliminar(rol);
                                }}
                                title="Eliminar rol personalizado"
                                aria-label={`Eliminar rol ${rol.nombre}`}
                                className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#B91C1C] transition-colors hover:border-[#FECACA] hover:bg-[#FEE2E2]"
                              >
                                <Trash2 className="h-3.5 w-3.5" />
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          )}
        </div>

        {/* Columna derecha: Matriz de Permisos del Rol */}
        {(rolDetalle || cargandoDetalle) && (
          <aside
            aria-label="Matriz de Permisos del Rol"
            className="flex flex-col overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-sm xl:col-span-5 2xl:col-span-4"
          >
            {cargandoDetalle ? (
              <div className="space-y-4 p-5">
                <Skeleton className="h-6 w-2/3" />
                <Skeleton className="h-24 w-full" />
                <Skeleton className="h-40 w-full" />
              </div>
            ) : rolDetalle ? (
              <>
                {/* Header del panel */}
                <div className="flex items-start justify-between gap-3 border-b border-[#E2E8F0] px-5 py-4">
                  <div className="min-w-0 space-y-1.5">
                    <div className="flex flex-wrap items-center gap-2">
                      <h2 className="font-display text-base font-semibold text-[#0F172A]">
                        Matriz de Permisos del Rol
                      </h2>
                      <Badge variant="primary" className="tabular-nums">
                        {permisosEdit.length} activos
                      </Badge>
                    </div>
                    <div className="flex flex-wrap items-center gap-2">
                      <span className="text-xs font-medium text-[#475569]">
                        {rolDetalle.nombre}
                      </span>
                      {rolDetalle.esSistema ? (
                        <Badge variant="neutral">Sistema · Protegido</Badge>
                      ) : (
                        <Badge variant="primary">Personalizado</Badge>
                      )}
                    </div>
                  </div>

                  <button
                    type="button"
                    onClick={() => setRolDetalle(null)}
                    aria-label="Cerrar panel lateral"
                    className="inline-flex h-8 w-8 shrink-0 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#64748B] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                  >
                    <X className="h-4 w-4" />
                  </button>
                </div>

                {/* Editor compacto de metadatos del rol */}
                <form
                  noValidate
                  onSubmit={(e) => {
                    e.preventDefault();
                    guardarCambiosRol();
                  }}
                  className="space-y-3 border-b border-[#E2E8F0] bg-[#F8FAFC] px-5 py-4"
                >
                  <div>
                    <label
                      htmlFor="rol-edit-nombre"
                      className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                    >
                      Nombre del rol
                    </label>
                    <input
                      id="rol-edit-nombre"
                      type="text"
                      value={nombreEdit}
                      onChange={(e) => setNombreEdit(e.target.value)}
                      disabled={guardandoEdicion}
                      maxLength={100}
                      className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
                    />
                  </div>

                  <div>
                    <label
                      htmlFor="rol-edit-descripcion"
                      className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                    >
                      Descripción
                    </label>
                    <input
                      id="rol-edit-descripcion"
                      type="text"
                      value={descripcionEdit}
                      onChange={(e) => setDescripcionEdit(e.target.value)}
                      disabled={guardandoEdicion}
                      maxLength={300}
                      className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
                    />
                  </div>

                  <div className="flex items-center justify-between gap-3 pt-1">
                    <div>
                      <p className="text-xs font-semibold text-[#0F172A]">Exige 2FA obligatorio</p>
                      <p className="text-[11px] text-[#64748B]">
                        {es2FAProtegido
                          ? "Obligatorio por política de seguridad para este rol de sistema."
                          : "Verificación en dos pasos al iniciar sesión"}
                      </p>
                    </div>
                    <label
                      className={`relative inline-flex shrink-0 items-center ${
                        es2FAProtegido ? "cursor-not-allowed opacity-70" : "cursor-pointer"
                      }`}
                    >
                      <input
                        type="checkbox"
                        checked={es2FAProtegido ? true : exige2FAEdit}
                        onChange={(e) => setExige2FAEdit(e.target.checked)}
                        disabled={guardandoEdicion || es2FAProtegido}
                        className="peer sr-only"
                      />
                      <span className="h-6 w-10 rounded-full bg-[#CBD5E1] transition-colors peer-checked:bg-[#10B981] after:absolute after:left-0.5 after:top-0.5 after:h-5 after:w-5 after:rounded-full after:bg-white after:transition-transform peer-checked:after:translate-x-4" />
                    </label>
                  </div>
                </form>

                {/* Alertas de error en detalle o guardado (incluye 409) */}
                {(errorDetalle !== null || errorGuardar !== null) && (
                  <div className="space-y-2 px-5 pt-4">
                    <ProblemAlert
                      error={humanizarErrorServidor(errorDetalle, MAPA_NOMBRES_VACIO)}
                      ocultarMetadatosTecnicos
                      onDismiss={() => setErrorDetalle(null)}
                    />
                    <ProblemAlert
                      error={humanizarErrorServidor(errorGuardar, MAPA_NOMBRES_VACIO)}
                      ocultarMetadatosTecnicos
                      onDismiss={() => setErrorGuardar(null)}
                    />
                    {errorGuardar !== null && (
                      <button
                        type="button"
                        onClick={() => void cargarDetalleRol(rolDetalle.id)}
                        className="text-xs font-semibold text-[#EA580C] underline-offset-2 hover:underline"
                      >
                        Recargar versión actual del rol
                      </button>
                    )}
                  </div>
                )}

                {/* Buscador rápido de permisos */}
                <div className="px-5 pt-4">
                  <div className="relative">
                    <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#64748B]" />
                    <input
                      type="search"
                      value={busquedaPermiso}
                      onChange={(e) => setBusquedaPermiso(e.target.value)}
                      placeholder="Buscar permiso..."
                      aria-label="Buscar permisos en la matriz"
                      className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-1.5 pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none"
                    />
                  </div>
                </div>

                {/* Lista agrupada de permisos */}
                <div className="max-h-[520px] space-y-3 overflow-y-auto p-5">
                  {permisosPorModulo.length === 0 ? (
                    <p className="rounded-lg border border-dashed border-[#CBD5E1] py-6 text-center text-xs text-[#64748B]">
                      No se encontraron permisos con ese criterio.
                    </p>
                  ) : (
                    permisosPorModulo.map(([modulo, items]) => (
                      <div
                        key={modulo}
                        className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5"
                      >
                        <div className="mb-2.5 flex items-center justify-between">
                          <h3 className="text-xs font-semibold text-[#0F172A]">{modulo}</h3>
                          <span className="text-[11px] text-[#64748B] tabular-nums">
                            {items.length} {items.length === 1 ? "permiso" : "permisos"}
                          </span>
                        </div>
                        <div className="space-y-1.5">
                          {items.map((permiso) => {
                            const activo = permisosEdit.includes(permiso.codigo);
                            return (
                              <label
                                key={permiso.id}
                                className="flex cursor-pointer items-center justify-between gap-2 rounded-md border border-[#F1F5F9] bg-white px-3 py-2 transition-colors hover:border-[#E2E8F0]"
                              >
                                <span className="flex min-w-0 flex-1 items-start gap-2.5">
                                  <input
                                    type="checkbox"
                                    checked={activo}
                                    onChange={() => alternarPermiso(permiso.codigo)}
                                    disabled={guardandoEdicion}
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

                {/* Pie fijo del panel */}
                <div className="sticky bottom-0 flex items-center justify-between gap-2 border-t border-[#E2E8F0] bg-white px-5 py-3.5">
                  <span className="text-xs font-medium text-[#64748B]">
                    {tieneCambiosSinGuardar ? "Cambios sin guardar" : "Sin cambios"}
                  </span>
                  <div className="flex items-center gap-2">
                    <button
                      type="button"
                      onClick={descartarCambios}
                      disabled={!tieneCambiosSinGuardar || guardandoEdicion}
                      className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
                    >
                      Descartar
                    </button>
                    <button
                      type="button"
                      onClick={guardarCambiosRol}
                      disabled={!tieneCambiosSinGuardar || guardandoEdicion}
                      className="rounded-lg bg-[#F97316] px-3.5 py-1.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
                    >
                      {guardandoEdicion ? "Guardando..." : "Guardar cambios"}
                    </button>
                  </div>
                </div>
              </>
            ) : null}
          </aside>
        )}
      </div>

      {/* Modal crear rol personalizado */}
      <CrearRolModal
        open={modalCrearAbierto}
        onClose={() => setModalCrearAbierto(false)}
        catalogoPermisos={catalogoPermisos}
        onCreado={manejarRolCreado}
      />

      {/* Modal eliminar rol personalizado */}
      <Modal
        open={rolEliminar !== null}
        onClose={eliminando ? () => undefined : () => setRolEliminar(null)}
        title={`Eliminar rol "${rolEliminar?.nombre ?? ""}"`}
        subtitle="Solo pueden eliminarse roles personalizados sin usuarios asignados."
        eyebrow="Confirmar eliminación"
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setRolEliminar(null)}
              disabled={eliminando}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarEliminacionRol()}
              disabled={eliminando}
              className="rounded-lg bg-[#DC2626] px-4 py-2 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {eliminando ? "Eliminando..." : "Eliminar rol"}
            </button>
          </>
        }
      >
        <div className="space-y-3">
          <ProblemAlert
            error={humanizarErrorServidor(errorEliminar, MAPA_NOMBRES_VACIO)}
            ocultarMetadatosTecnicos
            onDismiss={() => setErrorEliminar(null)}
          />
          <p className="text-sm text-[#475569]">
            ¿Confirmas la eliminación del rol personalizado{" "}
            <strong className="text-[#0F172A]">{rolEliminar?.nombre}</strong>? Esta acción revocará
            el rol en el directorio institucional.
          </p>
        </div>
      </Modal>

      {/* Modal confirmar revocación de permisos o 2FA */}
      <Modal
        open={confirmacionGuardadoAbierta}
        onClose={guardandoEdicion ? () => undefined : () => setConfirmacionGuardadoAbierta(false)}
        title={`Confirmar cambios en "${rolDetalle?.nombre ?? ""}"`}
        subtitle="Los cambios sensibles pueden revocar sesiones activas de los usuarios con este rol."
        eyebrow="Confirmación de seguridad"
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setConfirmacionGuardadoAbierta(false)}
              disabled={guardandoEdicion}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void ejecutarGuardadoRol()}
              disabled={guardandoEdicion}
              className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-60"
            >
              {guardandoEdicion ? "Guardando..." : "Confirmar y guardar"}
            </button>
          </>
        }
      >
        <div className="space-y-2.5 text-sm text-[#475569]">
          {permisosRevocados.length > 0 && (
            <p>
              Vas a revocar{" "}
              <strong className="text-[#0F172A] tabular-nums">
                {permisosRevocados.length}{" "}
                {permisosRevocados.length === 1 ? "permiso" : "permisos"}
              </strong>{" "}
              de este rol.
            </p>
          )}
          {desactiva2FA && (
            <p>
              Vas a desactivar la{" "}
              <strong className="text-[#0F172A]">verificación en dos pasos obligatoria</strong>{" "}
              para este rol.
            </p>
          )}
          <p className="text-xs text-[#64748B]">
            ¿Deseas aplicar estos cambios ahora?
          </p>
        </div>
      </Modal>
    </div>
  );
}

export function RolesView() {
  return (
    <PermissionGate
      permission="roles:gestionar"
      fallback={
        <div className="space-y-6">
          <AdministracionSubnav />
          <EmptyState
            icon={<ShieldAlert className="h-5 w-5 text-[#D97706]" />}
            title="Acceso restringido a Gestión de Roles"
            description="Tu cuenta no tiene permisos administrativos para gestionar roles y permisos."
          />
        </div>
      }
    >
      <RolesContenido />
    </PermissionGate>
  );
}
