"use client";

import { useEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  Building2,
  ClipboardList,
  FileText,
  GraduationCap,
  HeartHandshake,
  LogOut,
  Megaphone,
  Menu,
  MessageSquare,
  Scale,
  Settings2,
  ShieldCheck,
  TrendingUp,
  UserRound,
  Wallet,
  X,
  type LucideIcon,
} from "lucide-react";
import { signOut, useSession } from "next-auth/react";
import { limpiarBorradoresConvocatoriaLocal } from "@/components/convocatorias/convocatoria-modal";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";
import {
  formatearNombreRol,
  obtenerRolFuncionalPrincipal,
  obtenerRolesFuncionales,
} from "@/lib/auth/token";

interface NavItem {
  href: string;
  label: string;
  icon: LucideIcon;
  matchPrefixes?: readonly string[];
  soloEquipoInterno?: boolean;
  permisosVisibilidad?: readonly string[];
}

const ROLES_EXTERNOS_PORTAL = new Set(["POSTULANTE", "BECARIO"]);
const PERMISOS_SOLO_EXTERNOS = new Set([
  "convocatorias:leer",
  "programas:leer",
  "postulaciones:crear",
  "postulaciones:leer_propias",
]);

const PERMISOS_EVALUACION_COMITE = [
  "rubricas:gestionar",
  "comites:gestionar",
  "asignaciones:autorizar_excepcion",
  "evaluaciones:calificar",
  "conflictos_interes:gestionar",
] as const;

const PERMISOS_COMITES = [
  "comites:gestionar",
  "asignaciones:autorizar_excepcion",
] as const;

const PERMISOS_REVISION_POSTULACIONES = [
  "postulaciones:leer_todas",
  "postulaciones:revisar_documentos",
] as const;

const PERMISOS_MENSAJERIA = [
  "mensajeria:atender_postulaciones",
  "mensajeria:atender_becas",
] as const;

const PERMISOS_ADMISION = [
  "convocatorias:leer",
  ...PERMISOS_REVISION_POSTULACIONES,
] as const;

const PERMISOS_ADMINISTRACION = [
  "calendario:gestionar",
  "calendario:activar_periodo",
  "roles:gestionar",
  "usuarios:asignar_roles",
] as const;

function resolverHrefAdministracion(permissions: readonly string[]): string {
  if (
    tieneAlgunPermiso(permissions, ["calendario:gestionar", "calendario:activar_periodo"])
  ) {
    return "/administracion/calendario";
  }
  if (tienePermiso(permissions, "roles:gestionar")) {
    return "/administracion/roles";
  }
  if (tienePermiso(permissions, "usuarios:asignar_roles")) {
    return "/administracion/usuarios";
  }
  return "/administracion/calendario";
}

function resolverHrefAdmision(permissions: readonly string[]): string {
  if (tienePermiso(permissions, "convocatorias:leer")) {
    return "/convocatorias";
  }
  if (tieneAlgunPermiso(permissions, PERMISOS_REVISION_POSTULACIONES)) {
    return "/postulaciones";
  }
  return "/convocatorias";
}

function resolverHrefEvaluacionComite(permissions: readonly string[]): string {
  if (tienePermiso(permissions, "rubricas:gestionar")) {
    return "/rubricas";
  }
  if (tieneAlgunPermiso(permissions, PERMISOS_COMITES)) {
    return "/comites";
  }
  if (tienePermiso(permissions, "evaluaciones:calificar")) {
    return "/evaluaciones";
  }
  if (tienePermiso(permissions, "conflictos_interes:gestionar")) {
    return "/conflictos-interes";
  }
  return "/rubricas";
}

const NAV_ITEMS: NavItem[] = [
  { href: "/becas", label: "Panel de Becas", icon: ClipboardList },
  { href: "/donantes", label: "Donantes y Aportes", icon: HeartHandshake, soloEquipoInterno: true },
  {
    href: "/universidades",
    label: "Universidades y Convenios",
    icon: Building2,
    soloEquipoInterno: true,
  },
  { href: "/programas", label: "Programas de Becas", icon: GraduationCap, soloEquipoInterno: true },
  {
    href: "/convocatorias",
    label: "Admisión",
    icon: Megaphone,
    matchPrefixes: ["/convocatorias", "/postulaciones"],
    soloEquipoInterno: true,
  },
  {
    href: "/presupuesto",
    label: "Control Presupuestario",
    icon: Wallet,
    soloEquipoInterno: true,
  },
  {
    href: "/rubricas",
    label: "Evaluación y Comité",
    icon: Scale,
    matchPrefixes: ["/rubricas", "/comites", "/evaluaciones", "/conflictos-interes"],
    soloEquipoInterno: true,
    permisosVisibilidad: PERMISOS_EVALUACION_COMITE,
  },
  {
    href: "/consultas",
    label: "Consultas",
    icon: MessageSquare,
    matchPrefixes: ["/consultas"],
    permisosVisibilidad: PERMISOS_MENSAJERIA,
  },
  {
    href: "/administracion/calendario",
    label: "Administración",
    icon: Settings2,
    matchPrefixes: ["/administracion"],
    soloEquipoInterno: true,
  },
];

const NAV_ITEMS_POSTULANTE: NavItem[] = [
  { href: "/convocatorias-abiertas", label: "Convocatorias", icon: Megaphone },
  {
    href: "/mis-postulaciones",
    label: "Mis Postulaciones",
    icon: FileText,
    matchPrefixes: ["/mis-postulaciones"],
  },
  {
    href: "/consultas",
    label: "Consultas",
    icon: MessageSquare,
    matchPrefixes: ["/consultas"],
  },
  { href: "/mi-perfil", label: "Mi Perfil", icon: UserRound },
];

const RUTAS_PORTAL_POSTULANTE = [
  "/convocatorias-abiertas",
  "/mis-postulaciones",
  "/mi-perfil",
];

function esSesionExclusivamenteExterna(
  rolesFuncionales: readonly string[],
  permissions: readonly string[],
): boolean {
  if (rolesFuncionales.length === 0) {
    return false;
  }

  const todosExternos = rolesFuncionales.every((rol) =>
    ROLES_EXTERNOS_PORTAL.has(rol.trim().toUpperCase()),
  );
  if (!todosExternos) {
    return false;
  }

  return permissions.every((permiso) => PERMISOS_SOLO_EXTERNOS.has(permiso));
}

function esSesionSoloPostulante(
  rolesFuncionales: readonly string[],
  permissions: readonly string[],
): boolean {
  if (rolesFuncionales.length === 0) {
    return false;
  }
  const todosPostulante = rolesFuncionales.every(
    (rol) => rol.trim().toUpperCase() === "POSTULANTE",
  );
  return todosPostulante && permissions.every((permiso) => PERMISOS_SOLO_EXTERNOS.has(permiso));
}

function esNavItemActivo(pathname: string, item: NavItem): boolean {
  const prefijos = item.matchPrefixes ?? [item.href];
  return prefijos.some((prefijo) => pathname === prefijo || pathname.startsWith(`${prefijo}/`));
}

export function Topbar() {
  const pathname = usePathname();
  const { data: session } = useSession();
  const [menuMovilAbierto, setMenuMovilAbierto] = useState(false);
  const [cerrandoSesion, setCerrandoSesion] = useState(false);
  const menuContenedorRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!menuMovilAbierto) return;

    function manejarTecla(event: KeyboardEvent) {
      if (event.key === "Escape") {
        setMenuMovilAbierto(false);
      }
    }

    function manejarClickFuera(event: MouseEvent) {
      if (
        menuContenedorRef.current &&
        !menuContenedorRef.current.contains(event.target as Node)
      ) {
        setMenuMovilAbierto(false);
      }
    }

    document.addEventListener("keydown", manejarTecla);
    document.addEventListener("mousedown", manejarClickFuera);
    return () => {
      document.removeEventListener("keydown", manejarTecla);
      document.removeEventListener("mousedown", manejarClickFuera);
    };
  }, [menuMovilAbierto]);

  const roles = session?.user?.roles ?? [];
  const permissions = session?.user?.permissions ?? [];
  const rolesFuncionales = obtenerRolesFuncionales(roles);
  const soloExterno = esSesionExclusivamenteExterna(rolesFuncionales, permissions);
  const soloPostulante = esSesionSoloPostulante(rolesFuncionales, permissions);
  const esBecario = rolesFuncionales.some((rol) => rol.trim().toUpperCase() === "BECARIO");
  const enRutaPortalPostulante = RUTAS_PORTAL_POSTULANTE.some(
    (ruta) => pathname === ruta || pathname.startsWith(`${ruta}/`),
  );
  const mostrarPortalPostulante = soloPostulante;
  const hrefAdmision = resolverHrefAdmision(permissions);
  const hrefEvaluacionComite = resolverHrefEvaluacionComite(permissions);
  const hrefAdministracion = resolverHrefAdministracion(permissions);
  const navItemsVisibles = mostrarPortalPostulante
    ? NAV_ITEMS_POSTULANTE
    : NAV_ITEMS.filter((item) => {
        if (item.label === "Admisión" && permissions.length > 0) {
          return tieneAlgunPermiso(permissions, PERMISOS_ADMISION);
        }
        if (item.label === "Consultas") {
          if (esBecario) {
            return true;
          }
          if (permissions.length > 0) {
            return tieneAlgunPermiso(permissions, PERMISOS_MENSAJERIA);
          }
          return !soloExterno;
        }
        if (item.label === "Administración" && permissions.length > 0) {
          return tieneAlgunPermiso(permissions, PERMISOS_ADMINISTRACION);
        }
        return (
          !soloExterno ||
          !item.soloEquipoInterno ||
          (item.permisosVisibilidad
            ? tieneAlgunPermiso(permissions, item.permisosVisibilidad)
            : false)
        );
      }).map((item) => {
        if (item.label === "Admisión") return { ...item, href: hrefAdmision };
        if (item.label === "Evaluación y Comité") return { ...item, href: hrefEvaluacionComite };
        if (item.label === "Administración") return { ...item, href: hrefAdministracion };
        return item;
      });
  const rolPrincipal = obtenerRolFuncionalPrincipal(roles);
  const rolPrincipalLabel = rolPrincipal ? formatearNombreRol(rolPrincipal) : null;
  const nombreMostrar =
    session?.user?.name?.trim() ||
    session?.user?.email?.trim() ||
    rolPrincipalLabel ||
    "Miembro del equipo";
  const iniciales =
    nombreMostrar
      .split(/\s+/)
      .filter(Boolean)
      .slice(0, 2)
      .map((p) => p[0]?.toUpperCase() ?? "")
      .join("") || "AS";

  async function manejarCerrarSesion() {
    setCerrandoSesion(true);
    limpiarBorradoresConvocatoriaLocal();
    try {
      const response = await fetch("/api/auth/federated-logout", { cache: "no-store" });
      const data = (await response.json()) as { url?: string };
      await signOut({ redirect: false });
      window.location.href = data.url ?? "/login";
    } catch {
      await signOut({ callbackUrl: "/login" });
    }
  }

  return (
    <header className="fixed inset-x-0 top-0 z-40 h-16 border-b border-[#E2E8F0] bg-white shadow-[0_1px_4px_rgba(15,23,42,0.03)]">
      <div
        ref={menuContenedorRef}
        className="relative mx-auto flex h-full w-full max-w-[1440px] items-center justify-between gap-4 px-4 sm:px-6"
      >
        <div className="flex min-w-0 flex-1 items-center gap-5 lg:gap-7">
          <Link
            href={mostrarPortalPostulante ? "/convocatorias-abiertas" : "/donantes"}
            className="flex shrink-0 items-center gap-2.5"
          >
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#F97316] text-white shadow-xs">
              <TrendingUp className="h-5 w-5" />
            </span>
            <span className="flex flex-col leading-none">
              <span className="font-display text-base font-bold tracking-tight text-[#0F172A]">
                ASCENSO
              </span>
              <span className="mt-0.5 inline-flex items-center rounded bg-[#F1F5F9] px-1.5 py-0.5 text-[10px] font-semibold uppercase tracking-wider text-[#475569]">
                {mostrarPortalPostulante || enRutaPortalPostulante
                  ? "Portal del Postulante"
                  : "Gestión de Becas"}
              </span>
            </span>
          </Link>

          <nav
            className={`hidden min-w-0 items-center gap-1 overflow-hidden ${
              mostrarPortalPostulante ? "md:flex" : "2xl:flex"
            }`}
            aria-label="Navegación principal"
          >
            {navItemsVisibles.map((item) => {
              const { href, label, icon: Icon } = item;
              const activo = esNavItemActivo(pathname, item);
              return (
                <Link
                  key={label}
                  href={href}
                  aria-current={activo ? "page" : undefined}
                  className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg px-3 py-2 text-sm transition-colors ${
                    activo
                      ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C]"
                      : "border border-transparent font-medium text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                  }`}
                >
                  <Icon className="h-4 w-4 shrink-0" />
                  <span>{label}</span>
                </Link>
              );
            })}
          </nav>
        </div>

        <div className="flex shrink-0 items-center gap-3">
          <div className="hidden items-center gap-2.5 xl:flex">
            <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-[#F97316] text-xs font-bold text-white">
              {iniciales}
            </span>
            <div className="max-w-[200px] text-left">
              <p className="truncate text-xs font-semibold text-[#0F172A]">{nombreMostrar}</p>
              <p className="flex items-center gap-1 truncate text-[11px] text-[#64748B]">
                <ShieldCheck className="h-3 w-3 shrink-0 text-[#F97316]" />
                <span className="truncate">
                  {mostrarPortalPostulante
                    ? "Postulante"
                    : `${rolPrincipalLabel ?? "Sin rol asignado"} · ${permissions.length} perm.`}
                </span>
              </p>
            </div>
          </div>

          <button
            type="button"
            onClick={manejarCerrarSesion}
            disabled={cerrandoSesion}
            className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
            title="Cerrar sesión"
          >
            <LogOut className="h-3.5 w-3.5 text-[#475569]" />
            <span className="hidden md:inline">{cerrandoSesion ? "Saliendo..." : "Cerrar sesión"}</span>
          </button>

          <button
            type="button"
            onClick={() => setMenuMovilAbierto((prev) => !prev)}
            className={`inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] ${
              mostrarPortalPostulante ? "md:hidden" : "2xl:hidden"
            }`}
            aria-label={menuMovilAbierto ? "Cerrar menú" : "Abrir menú"}
            aria-expanded={menuMovilAbierto}
          >
            {menuMovilAbierto ? <X className="h-5 w-5" /> : <Menu className="h-5 w-5" />}
          </button>
        </div>

        {menuMovilAbierto && (
          <div
            className={`absolute right-4 top-[calc(100%+0.5rem)] z-50 w-[calc(100vw-2rem)] rounded-xl border border-[#E2E8F0] bg-white p-2 shadow-xl sm:right-6 sm:w-72 ${
              mostrarPortalPostulante ? "md:hidden" : "2xl:hidden"
            }`}
          >
            <nav className="flex flex-col gap-1" aria-label="Navegación principal">
              {navItemsVisibles.map((item) => {
                const { href, label, icon: Icon } = item;
                const activo = esNavItemActivo(pathname, item);
                return (
                  <Link
                    key={label}
                    href={href}
                    onClick={() => setMenuMovilAbierto(false)}
                    aria-current={activo ? "page" : undefined}
                    className={`flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm transition-colors ${
                      activo
                        ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C]"
                        : "border border-transparent font-medium text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                    }`}
                  >
                    <Icon className="h-4 w-4 shrink-0" />
                    <span>{label}</span>
                  </Link>
                );
              })}
            </nav>
            <div className="mt-2 border-t border-[#F1F5F9] px-2 pt-2 text-xs text-[#64748B] xl:hidden">
              <p className="font-semibold text-[#0F172A]">{nombreMostrar}</p>
              <p className="mt-0.5">
                {mostrarPortalPostulante
                  ? "Postulante"
                  : `${
                      rolesFuncionales.length > 0
                        ? rolesFuncionales.map(formatearNombreRol).join(", ")
                        : "Sin rol asignado"
                    } · ${permissions.length} permisos`}
              </p>
            </div>
          </div>
        )}
      </div>
    </header>
  );
}
