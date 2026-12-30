"use client";

import { textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState } from "react";
import { useSession } from "next-auth/react";
import {
  CheckCircle2,
  Clock,
  RefreshCw,
  Search,
  ShieldAlert,
  ShieldCheck,
  UserCog,
  UserPlus,
  Users,
} from "lucide-react";
import { AdministracionSubnav } from "@/components/administracion/administracion-subnav";
import { AsignacionesUsuarioModal } from "@/components/administracion/usuarios/asignaciones-usuario-modal";
import { UsuarioInternoModal } from "@/components/administracion/usuarios/usuario-interno-modal";
import {
  ROLES_BASE_INTERNOS_FALLBACK,
  type RolOpcionUi,
} from "@/components/administracion/usuarios/usuarios-helpers";
import { PermissionGate } from "@/components/auth/permission-gate";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { cargarProgramasAuxiliares } from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import type { ProgramaAuxiliarOption } from "@/lib/api/ms-pos/types";
import { listarRoles } from "@/lib/api/ms-plt/roles.service";
import type {
  EstadoUsuarioFiltroQuery,
  ListaPaginadaPltDto,
  UsuarioInternoDto,
  UsuarioInternoResumenDto,
} from "@/lib/api/ms-plt/types";
import {
  activarUsuarioInterno,
  desactivarUsuarioInterno,
  listarUsuariosInternos,
} from "@/lib/api/ms-plt/usuarios-internos.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { tieneAlgunPermiso } from "@/lib/auth/permissions";
import { formatearNombreRol } from "@/lib/auth/token";

const TAMANO_PAGINA = 20;
const MAPA_NOMBRES_VACIO = new Map<string, string>();

function UsuariosInternosContenido() {
  const { data: session } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const puedeLeerRoles = tieneAlgunPermiso(permisos, ["roles:gestionar", "usuarios:asignar_roles"]);
  const sessionUserId = session?.user?.id?.trim().toLowerCase() ?? "";
  const sessionUserEmail = session?.user?.email?.trim().toLowerCase() ?? "";

  const [paginaData, setPaginaData] = useState<ListaPaginadaPltDto<UsuarioInternoResumenDto>>({
    elementos: [],
    pagina: 1,
    tamanoPagina: TAMANO_PAGINA,
    totalRegistros: 0,
    totalPaginas: 1,
  });
  const [rolesDisponibles, setRolesDisponibles] = useState<readonly RolOpcionUi[]>(
    ROLES_BASE_INTERNOS_FALLBACK,
  );
  const [programasDisponibles, setProgramasDisponibles] = useState<ProgramaAuxiliarOption[]>([]);
  const [cargandoProgramas, setCargandoProgramas] = useState(false);

  const cargarProgramas = useCallback(async () => {
    setCargandoProgramas(true);
    try {
      const lista = await cargarProgramasAuxiliares();
      setProgramasDisponibles(lista);
    } finally {
      setCargandoProgramas(false);
    }
  }, []);

  const [busquedaRapida, setBusquedaRapida] = useState("");
  const [filtroEstado, setFiltroEstado] = useState<"" | EstadoUsuarioFiltroQuery>("");
  const [filtroRol, setFiltroRol] = useState("");
  const [filtroPrograma, setFiltroPrograma] = useState("");
  const [paginaActual, setPaginaActual] = useState(1);

  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [modalRegistroAbierto, setModalRegistroAbierto] = useState(false);
  const [usuarioGestionId, setUsuarioGestionId] = useState<string | null>(null);

  const [usuarioDesactivar, setUsuarioDesactivar] = useState<UsuarioInternoResumenDto | null>(null);
  const [motivoDesactivacion, setMotivoDesactivacion] = useState("");
  const [usuarioActivar, setUsuarioActivar] = useState<UsuarioInternoResumenDto | null>(null);
  const [procesandoEstado, setProcesandoEstado] = useState(false);
  const [errorEstado, setErrorEstado] = useState<unknown>(null);
  const [errorActivar, setErrorActivar] = useState<unknown>(null);

  useEffect(() => {
    let activo = true;
    void (async () => {
      if (activo) {
        await cargarProgramas();
      }
    })();

    if (!puedeLeerRoles) {
      return () => {
        activo = false;
      };
    }

    void (async () => {
      try {
        const rolesRes = await listarRoles();
        if (!activo || !Array.isArray(rolesRes) || rolesRes.length === 0) return;
        const filtrados = rolesRes
          .filter((r) => r.activo && r.codigo !== "POSTULANTE" && r.codigo !== "BECARIO")
          .map((r) => ({ codigo: r.codigo, nombre: r.nombre, exige2FA: r.exige2FA }));
        if (filtrados.length > 0) {
          setRolesDisponibles(filtrados);
        }
      } catch {
        // Mantiene el fallback de roles base cuando no se pueden consultar los roles.
      }
    })();

    return () => {
      activo = false;
    };
  }, [cargarProgramas, puedeLeerRoles]);

  const cargarUsuarios = useCallback(async () => {
    setCargando(true);
    setErrorCarga(null);
    try {
      const res = await listarUsuariosInternos({
        estado: filtroEstado || undefined,
        codigoRol: filtroRol || undefined,
        programaId: filtroPrograma || undefined,
        pagina: paginaActual,
        tamanoPagina: TAMANO_PAGINA,
      });
      setPaginaData(res);
    } catch (error) {
      setErrorCarga(error);
    } finally {
      setCargando(false);
    }
  }, [filtroEstado, filtroRol, filtroPrograma, paginaActual]);

  useEffect(() => {
    void cargarUsuarios();
  }, [cargarUsuarios]);

  const usuariosVisibles = useMemo(() => {
    const q = busquedaRapida.trim().toLowerCase();
    if (!q) return paginaData.elementos;
    return paginaData.elementos.filter(
      (u) =>
        `${u.nombres} ${u.apellidos}`.toLowerCase().includes(q) ||
        u.emailLogin.toLowerCase().includes(q),
    );
  }, [paginaData.elementos, busquedaRapida]);

  function cambiarFiltroEstado(valor: string) {
    setFiltroEstado(valor as "" | EstadoUsuarioFiltroQuery);
    setPaginaActual(1);
  }

  function cambiarFiltroRol(valor: string) {
    setFiltroRol(valor);
    setPaginaActual(1);
  }

  function cambiarFiltroPrograma(valor: string) {
    setFiltroPrograma(valor);
    setPaginaActual(1);
  }

  function manejarUsuarioRegistrado(usuario: UsuarioInternoDto) {
    setMensajeExito(
      `Cuenta de ${usuario.nombres} ${usuario.apellidos} (${usuario.emailLogin}) registrada correctamente.`,
    );
    setPaginaActual(1);
    void cargarUsuarios();
  }

  function manejarAsignacionesActualizadas(usuario: UsuarioInternoDto) {
    setMensajeExito(
      `Roles y alcance de ${usuario.nombres} ${usuario.apellidos} actualizados correctamente.`,
    );
    void cargarUsuarios();
  }

  async function confirmarDesactivacion() {
    if (!usuarioDesactivar) return;

    setProcesandoEstado(true);
    setErrorEstado(null);
    try {
      const dto = await desactivarUsuarioInterno(usuarioDesactivar.id, {
        motivo: motivoDesactivacion.trim() || null,
        versionEsperada: usuarioDesactivar.version,
      });
      setUsuarioDesactivar(null);
      setMotivoDesactivacion("");
      setMensajeExito(
        `La cuenta de ${dto.nombres} ${dto.apellidos} fue desactivada y sus sesiones activas fueron cerradas.`,
      );
      void cargarUsuarios();
    } catch (error) {
      setErrorEstado(error);
    } finally {
      setProcesandoEstado(false);
    }
  }

  const primeraActivacion = usuarioActivar?.estado === "PENDIENTE_ACTIVACION";
  const accionActivacion = primeraActivacion ? "Activar cuenta" : "Reactivar cuenta";

  async function confirmarActivacion() {
    if (!usuarioActivar || procesandoEstado) return;

    setProcesandoEstado(true);
    setErrorActivar(null);
    setMensajeExito(null);
    try {
      const dto = await activarUsuarioInterno(usuarioActivar.id, {
        versionEsperada: usuarioActivar.version,
      });
      setUsuarioActivar(null);
      setMensajeExito(`La cuenta de ${dto.nombres} ${dto.apellidos} fue ${primeraActivacion ? "activada" : "reactivada"}.`);
      void cargarUsuarios();
    } catch (error) {
      setErrorActivar(error);
    } finally {
      setProcesandoEstado(false);
    }
  }

  const hayFiltros = Boolean(busquedaRapida || filtroEstado || filtroRol || filtroPrograma);

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <AdministracionSubnav />
        <button
          type="button"
          onClick={() => void cargarUsuarios()}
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
            Usuarios Internos
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Administra cuentas institucionales, enlaces universitarios, asignación de roles y
            alcance por programa de beca.
          </p>
        </div>

        <button
          type="button"
          onClick={() => setModalRegistroAbierto(true)}
          className="inline-flex shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
        >
          <UserPlus className="h-4 w-4" />
          Registrar usuario interno
        </button>
      </div>

      {mensajeExito && (
        <div
          role="status"
          className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-sm text-[#166534]"
        >
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
            <span className="font-medium">{textoVisible(mensajeExito)}</span>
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

      {/* Barra de filtros */}
      <div className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="grid grid-cols-1 items-end gap-4 md:grid-cols-12">
          <div className="md:col-span-4">
            <label
              htmlFor="filtro-busqueda-usuario"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Búsqueda rápida (página actual)
            </label>
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#64748B]" />
              <input
                id="filtro-busqueda-usuario"
                type="search"
                value={busquedaRapida}
                onChange={(e) => setBusquedaRapida(e.target.value)}
                placeholder="Filtrar resultados por nombre o correo..."
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] py-2 pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none"
              />
            </div>
          </div>

          <div className="md:col-span-2">
            <label
              htmlFor="filtro-estado-usuario"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Estado
            </label>
            <select
              id="filtro-estado-usuario"
              value={filtroEstado}
              onChange={(e) => cambiarFiltroEstado(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
            >
              <option value="">Todos</option>
              <option value="Activo">Activo</option>
              <option value="PendienteActivacion">Pendiente de activación</option>
              <option value="Inactivo">Inactivo</option>
            </select>
          </div>

          <div className="md:col-span-3">
            <label
              htmlFor="filtro-rol-usuario"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Rol
            </label>
            <select
              id="filtro-rol-usuario"
              value={filtroRol}
              onChange={(e) => cambiarFiltroRol(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
            >
              <option value="">Todos los roles</option>
              {rolesDisponibles.map((rol) => (
                <option key={rol.codigo} value={rol.codigo}>
                  {rol.nombre}
                </option>
              ))}
            </select>
          </div>

          <div className="md:col-span-3">
            <label
              htmlFor="filtro-programa-usuario"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Programa de Beca
            </label>
            <select
              id="filtro-programa-usuario"
              value={filtroPrograma}
              onChange={(e) => cambiarFiltroPrograma(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
            >
              <option value="">Todos los programas</option>
              {programasDisponibles.map((p) => (
                <option key={p.id} value={p.id}>
                  {p.nombre} ({p.codigo})
                </option>
              ))}
            </select>
          </div>
        </div>
      </div>

      {/* Tabla paginada */}
      <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="flex flex-col gap-2 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-2.5">
            <h2 className="font-display text-base font-semibold text-[#0F172A]">
              Directorio de Cuentas
            </h2>
            <span className="rounded-full bg-[#F1F5F9] px-2.5 py-0.5 text-xs font-medium text-[#475569] tabular-nums">
              {paginaData.totalRegistros}{" "}
              {paginaData.totalRegistros === 1 ? "registro" : "registros"}
            </span>
          </div>
          <span className="text-xs text-[#64748B]">Sincronizado con directorio institucional</span>
        </div>

        {cargando ? (
          <div className="space-y-3 p-5">
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
            <Skeleton className="h-11 w-full" />
          </div>
        ) : usuariosVisibles.length === 0 && Boolean(errorCarga) ? null : usuariosVisibles.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<Users className="h-5 w-5" />}
              title="No se encontraron cuentas"
              description={
                hayFiltros
                  ? "Ningún usuario coincide con los filtros seleccionados."
                  : "Aún no hay usuarios internos registrados."
              }
              action={
                hayFiltros ? (
                  <button
                    type="button"
                    onClick={() => {
                      setBusquedaRapida("");
                      setFiltroEstado("");
                      setFiltroRol("");
                      setFiltroPrograma("");
                      setPaginaActual(1);
                    }}
                    className="rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
                  >
                    Limpiar filtros
                  </button>
                ) : (
                  <button
                    type="button"
                    onClick={() => setModalRegistroAbierto(true)}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white hover:bg-[#EA580C]"
                  >
                    <UserPlus className="h-4 w-4" />
                    Registrar primer usuario
                  </button>
                )
              }
            />
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full border-collapse text-left">
                <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC]">
                  <tr>
                    <th className="px-5 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Nombre y Correo
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Tipo
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Estado
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Seguridad
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Roles
                    </th>
                    <th className="px-4 py-3 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Alcance
                    </th>
                    <th className="px-5 py-3 text-right text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      Acciones
                    </th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9]">
                  {usuariosVisibles.map((usuario) => {
                    const esCuentaPropia =
                      (sessionUserId !== "" && usuario.id.trim().toLowerCase() === sessionUserId) ||
                      (sessionUserEmail !== "" &&
                        usuario.emailLogin.trim().toLowerCase() === sessionUserEmail);

                    return (
                    <tr
                      key={usuario.id}
                      className="bg-white transition-colors hover:bg-[#F8FAFC]"
                    >
                      <td className="px-5 py-3.5">
                        <div className="flex flex-col">
                          <span className="text-sm font-medium text-[#0F172A]">
                            {textoVisible(usuario.nombres)} {textoVisible(usuario.apellidos)}
                          </span>
                          <span className="text-xs text-[#64748B]">{textoVisible(usuario.emailLogin, "Correo no disponible")}</span>
                        </div>
                      </td>
                      <td className="px-4 py-3.5">
                        {usuario.tipoUsuario === "ENLACE_INSTITUCIONAL" ? (
                          <Badge variant="info">Enlace Universitario</Badge>
                        ) : (
                          <Badge variant="neutral">Interno</Badge>
                        )}
                      </td>
                      <td className="px-4 py-3.5">
                        {usuario.estado === "ACTIVO" && <Badge variant="success">Activo</Badge>}
                        {usuario.estado === "PENDIENTE_ACTIVACION" && (
                          <Badge variant="warning">Pendiente de activación</Badge>
                        )}
                        {usuario.estado === "INACTIVO" && <Badge variant="neutral">Inactivo</Badge>}
                      </td>
                      <td className="px-4 py-3.5">
                        {!usuario.requiere2FA ? (
                          <Badge variant="neutral">Opcional</Badge>
                        ) : usuario.estado === "PENDIENTE_ACTIVACION" ? (
                          <Badge variant="warning">
                            <Clock className="h-3 w-3" />
                            2FA pendiente
                          </Badge>
                        ) : (
                          <Badge variant="success">
                            <ShieldCheck className="h-3 w-3" />
                            2FA activo
                          </Badge>
                        )}
                      </td>
                      <td className="px-4 py-3.5">
                        <div className="flex flex-wrap gap-1">
                          {usuario.rolesCodigos.map((codigo) => (
                            <span
                              key={codigo}
                              className={`inline-flex items-center rounded-md border px-2 py-0.5 text-[11px] font-medium ${
                                codigo === "DIRECCION"
                                  ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                                  : "border-[#E2E8F0] bg-[#F1F5F9] text-[#0F172A]"
                              }`}
                            >
                              {formatearNombreRol(codigo)}
                            </span>
                          ))}
                        </div>
                      </td>
                      <td className="whitespace-nowrap px-4 py-3.5 text-sm text-[#0F172A] tabular-nums">
                        {usuario.programaIds.length === 0
                          ? "Global"
                          : `${usuario.programaIds.length} ${usuario.programaIds.length === 1 ? "programa asignado" : "programas asignados"}`}
                      </td>
                      <td className="px-5 py-3.5 text-right">
                        <div className="inline-flex items-center justify-end gap-1.5">
                          <button
                            type="button"
                            onClick={() => setUsuarioGestionId(usuario.id)}
                            title="Gestionar roles y alcance"
                            aria-label={textoVisible(`Gestionar roles y alcance de ${usuario.nombres} ${usuario.apellidos}`)}
                            className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] transition-colors hover:bg-[#F1F5F9] hover:text-[#0F172A]"
                          >
                            <UserCog className="h-4 w-4" />
                          </button>

                          {(usuario.estado === "PENDIENTE_ACTIVACION" || usuario.estado === "INACTIVO") && (
                            <button
                              type="button"
                              onClick={() => {
                                setErrorActivar(null);
                                setUsuarioActivar(usuario);
                              }}
                              className="rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#166534] transition-colors hover:border-[#BBF7D0] hover:bg-[#DCFCE7]"
                            >
                              {usuario.estado === "PENDIENTE_ACTIVACION" ? "Activar cuenta" : "Reactivar"}
                            </button>
                          )}
                          {usuario.estado !== "INACTIVO" && (esCuentaPropia ? (
                            <button
                              type="button"
                              disabled
                              title="No puedes desactivar tu propia cuenta"
                              className="cursor-not-allowed rounded-lg border border-[#E2E8F0] bg-[#F1F5F9] px-2.5 py-1.5 text-xs font-medium text-[#94A3B8]"
                            >
                              Tu cuenta
                            </button>
                          ) : (
                            <button
                              type="button"
                              onClick={() => {
                                setErrorEstado(null);
                                setMotivoDesactivacion("");
                                setUsuarioDesactivar(usuario);
                              }}
                              className="rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-medium text-[#B91C1C] transition-colors hover:border-[#FECACA] hover:bg-[#FEE2E2]"
                            >
                              Desactivar
                            </button>
                          ))}
                        </div>
                      </td>
                    </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            <Pagination
              pagina={paginaData.pagina}
              tamanoPagina={paginaData.tamanoPagina}
              totalRegistros={paginaData.totalRegistros}
              onChangePagina={(nueva) => setPaginaActual(nueva)}
              etiquetaEntidad="usuarios internos"
            />
          </>
        )}
      </div>

      {/* Modal registrar usuario interno */}
      <UsuarioInternoModal
        open={modalRegistroAbierto}
        onClose={() => setModalRegistroAbierto(false)}
        rolesDisponibles={rolesDisponibles}
        programasDisponibles={programasDisponibles}
        cargandoProgramas={cargandoProgramas}
        onReintentarProgramas={() => void cargarProgramas()}
        onRegistrado={manejarUsuarioRegistrado}
      />

      {/* Modal gestionar roles y alcance */}
      <AsignacionesUsuarioModal
        usuarioId={usuarioGestionId}
        onClose={() => setUsuarioGestionId(null)}
        rolesDisponibles={rolesDisponibles}
        programasDisponibles={programasDisponibles}
        cargandoProgramas={cargandoProgramas}
        onReintentarProgramas={() => void cargarProgramas()}
        onActualizado={manejarAsignacionesActualizadas}
      />

      {/* Modal confirmar desactivación */}
      <Modal
        open={usuarioDesactivar !== null}
        onClose={procesandoEstado ? () => undefined : () => setUsuarioDesactivar(null)}
        title={`Desactivar cuenta de ${usuarioDesactivar?.nombres ?? ""} ${usuarioDesactivar?.apellidos ?? ""}`}
        subtitle="La cuenta quedará en estado Inactivo y sus sesiones activas se cerrarán de inmediato."
        eyebrow="Confirmar desactivación"
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setUsuarioDesactivar(null)}
              disabled={procesandoEstado}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarDesactivacion()}
              disabled={procesandoEstado}
              className="rounded-lg bg-[#DC2626] px-4 py-2 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {procesandoEstado ? "Desactivando..." : "Desactivar cuenta"}
            </button>
          </>
        }
      >
        <div className="space-y-3">
          <ProblemAlert
            error={humanizarErrorServidor(errorEstado, MAPA_NOMBRES_VACIO)}
            ocultarMetadatosTecnicos
            onDismiss={() => setErrorEstado(null)}
          />
          <div>
            <label
              htmlFor="motivo-desactivacion"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Motivo (opcional)
            </label>
            <textarea
              id="motivo-desactivacion"
              rows={3}
              value={motivoDesactivacion}
              onChange={(e) => setMotivoDesactivacion(e.target.value)}
              disabled={procesandoEstado}
              placeholder="Ej. Cese de funciones o cambio de área."
              maxLength={300}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
            />
          </div>
        </div>
      </Modal>

      {/* Modal de activación y reactivación */}
      <Modal
        open={usuarioActivar !== null}
        onClose={procesandoEstado ? () => undefined : () => setUsuarioActivar(null)}
        title={`${accionActivacion} de ${usuarioActivar?.nombres ?? ""} ${usuarioActivar?.apellidos ?? ""}`}
        subtitle={
          primeraActivacion
            ? "La cuenta quedará activa con los roles asignados. La persona deberá completar el primer acceso en Keycloak."
            : "La cuenta recuperará el acceso según sus roles asignados."
        }
        eyebrow={primeraActivacion ? "Confirmar activación" : "Confirmar reactivación"}
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setUsuarioActivar(null)}
              disabled={procesandoEstado}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarActivacion()}
              disabled={procesandoEstado}
              className="rounded-lg bg-[#16A34A] px-4 py-2 text-sm font-semibold text-white hover:bg-[#15803D] disabled:opacity-60"
            >
              {procesandoEstado ? (primeraActivacion ? "Activando…" : "Reactivando…") : accionActivacion}
            </button>
          </>
        }
      >
        <div className="space-y-3">
          <ProblemAlert
            error={humanizarErrorServidor(errorActivar, MAPA_NOMBRES_VACIO)}
            ocultarMetadatosTecnicos
            onDismiss={() => setErrorActivar(null)}
          />
          <p className="text-sm text-[#475569]">
            ¿Confirmas que deseas {primeraActivacion ? "activar" : "reactivar"} la cuenta de{" "}
            <strong className="text-[#0F172A]">
              {textoVisible(usuarioActivar?.nombres)} {textoVisible(usuarioActivar?.apellidos)}
            </strong>{" "}
            ({textoVisible(usuarioActivar?.emailLogin, "Correo no disponible")})?
          </p>
        </div>
      </Modal>
    </div>
  );
}

export function UsuariosInternosView() {
  return (
    <PermissionGate
      permission="usuarios:asignar_roles"
      fallback={
        <div className="space-y-6">
          <AdministracionSubnav />
          <EmptyState
            icon={<ShieldAlert className="h-5 w-5 text-[#D97706]" />}
            title="Acceso restringido a Usuarios Internos"
            description="Tu cuenta no tiene permisos administrativos para gestionar usuarios internos."
          />
        </div>
      }
    >
      <UsuariosInternosContenido />
    </PermissionGate>
  );
}
