"use client";

import { textoVisible } from "@/lib/presentacion";
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent as ReactKeyboardEvent,
} from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  BarChart3,
  ScrollText,
  Bell,
  Building2,
  ChevronDown,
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
import { PERMISOS_MODULO_AUDITORIA, resolverHrefAuditoria } from "@/components/auditoria/auditoria-subnav";
import { limpiarBorradoresConvocatoriaLocal } from "@/components/convocatorias/convocatoria-modal";
import {
  EVENTO_NOTIFICACIONES_ACTUALIZADAS,
  esErrorSegundoFactorRequerido,
} from "@/components/notificaciones/notificaciones-utils";
import { contarMisNotificacionesNoLeidas } from "@/lib/api/ms-plt/notificaciones.service";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";
import {
  esBecarioEnRoles,
  esSesionExclusivamenteExterna,
  puedeVerModulosPrgInternos,
  puedeVerPanelBecas,
  resolverRutaInicioExterna,
} from "@/lib/auth/roles-portal";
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

const PERMISOS_EVALUACION_COMITE = [
  "rubricas:gestionar",
  "comites:gestionar",
  "asignaciones:autorizar_excepcion",
  "evaluaciones:calificar",
  "conflictos_interes:gestionar",
  "evaluaciones:leer_resultados",
  "evaluaciones:consolidar",
] as const;

const PERMISOS_RANKING = [
  "evaluaciones:leer_resultados",
  "evaluaciones:consolidar",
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
  "mensajeria:atender_postulaciones",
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
  if (tienePermiso(permissions, "mensajeria:atender_postulaciones")) {
    return "/administracion/recordatorios";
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
  if (tieneAlgunPermiso(permissions, PERMISOS_RANKING)) {
    return "/ranking";
  }
  return "/rubricas";
}

const NAV_ITEMS: NavItem[] = [
  { href: "/becas", label: "Panel de Becas", icon: ClipboardList, soloEquipoInterno: true },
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
    matchPrefixes: ["/rubricas", "/comites", "/evaluaciones", "/conflictos-interes", "/ranking"],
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
    href: "/auditoria",
    label: "Auditoría",
    icon: ScrollText,
    matchPrefixes: ["/auditoria"],
    soloEquipoInterno: true,
    permisosVisibilidad: PERMISOS_MODULO_AUDITORIA,
  },
  {
    href: "/indicadores",
    label: "Indicadores",
    icon: BarChart3,
    matchPrefixes: ["/indicadores"],
    soloEquipoInterno: true,
    permisosVisibilidad: ["reportes:leer_institucional"],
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
    href: "/mis-ofertas",
    label: "Mis Ofertas",
    icon: ClipboardList,
    matchPrefixes: ["/mis-ofertas"],
  },
  {
    href: "/mis-becas",
    label: "Mis Becas",
    icon: GraduationCap,
    matchPrefixes: ["/mis-becas"],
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
  "/mis-ofertas",
  "/mis-becas",
  "/mi-perfil",
];

function esNavItemActivo(pathname: string, item: NavItem): boolean {
  const prefijos = item.matchPrefixes ?? [item.href];
  return prefijos.some((prefijo) => pathname === prefijo || pathname.startsWith(`${prefijo}/`));
}

const GAP_NAV_PX = 4;
const COOLDOWN_FOCO_NOTIFICACIONES_MS = 20_000;

export function Topbar() {
  const pathname = usePathname();
  const { data: session, status: sessionStatus } = useSession();
  const [menuMovilAbierto, setMenuMovilAbierto] = useState(false);
  const [menuMasAbierto, setMenuMasAbierto] = useState(false);
  const [indicesVisibles, setIndicesVisibles] = useState<number[] | null>(null);
  const [cerrandoSesion, setCerrandoSesion] = useState(false);
  const [conteoNoLeidas, setConteoNoLeidas] = useState<number | null>(null);
  const menuContenedorRef = useRef<HTMLDivElement>(null);
  const navDesktopRef = useRef<HTMLElement>(null);
  const medicionNavRef = useRef<HTMLDivElement>(null);
  const menuMasContenedorRef = useRef<HTMLDivElement>(null);
  const botonMasRef = useRef<HTMLButtonElement>(null);
  const itemsMenuMasRef = useRef<Array<HTMLAnchorElement | null>>([]);
  const focoPendienteMasRef = useRef<"first" | "last" | null>(null);
  const bloqueadoPor2FaRef = useRef(false);
  const ultimaConsultaFocoRef = useRef(0);
  const peticionConteoActivaRef = useRef(false);

  useEffect(() => {
    setMenuMasAbierto(false);
    setMenuMovilAbierto(false);
  }, [pathname]);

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

  useEffect(() => {
    if (!menuMasAbierto) return;

    function manejarTecla(event: KeyboardEvent) {
      if (event.key === "Escape") {
        event.preventDefault();
        setMenuMasAbierto(false);
        botonMasRef.current?.focus();
      }
    }

    function manejarClickFuera(event: MouseEvent) {
      if (
        menuMasContenedorRef.current &&
        !menuMasContenedorRef.current.contains(event.target as Node)
      ) {
        setMenuMasAbierto(false);
      }
    }

    document.addEventListener("keydown", manejarTecla);
    document.addEventListener("mousedown", manejarClickFuera);
    return () => {
      document.removeEventListener("keydown", manejarTecla);
      document.removeEventListener("mousedown", manejarClickFuera);
    };
  }, [menuMasAbierto]);

  const roles = useMemo(() => session?.user?.roles ?? [], [session?.user?.roles]);
  const permissions = useMemo(
    () => session?.user?.permissions ?? [],
    [session?.user?.permissions],
  );
  const rolesFuncionales = useMemo(() => obtenerRolesFuncionales(roles), [roles]);
  const soloExterno = useMemo(
    () => esSesionExclusivamenteExterna(rolesFuncionales, permissions),
    [rolesFuncionales, permissions],
  );
  const esPostulante = useMemo(
    () => rolesFuncionales.some((rol) => rol.trim().toUpperCase() === "POSTULANTE"),
    [rolesFuncionales],
  );
  const esBecario = useMemo(() => esBecarioEnRoles(rolesFuncionales), [rolesFuncionales]);
  const enRutaPortalPostulante = RUTAS_PORTAL_POSTULANTE.some(
    (ruta) => pathname === ruta || pathname.startsWith(`${ruta}/`),
  );
  const mostrarPortalPostulante = soloExterno;
  const etiquetaPortalExterno =
    soloExterno && esBecario && !esPostulante ? "Portal del Becario" : "Portal del Postulante";
  const rolCortoPortalExterno =
    soloExterno && esBecario && !esPostulante
      ? "Becario"
      : soloExterno && esBecario && esPostulante
        ? "Postulante y Becario"
        : "Postulante";
  const hrefInicioPortal = useMemo(
    () => resolverRutaInicioExterna(rolesFuncionales),
    [rolesFuncionales],
  );
  // RF-29 / RF-30: la campana también avisa al postulante y al becario de sus hitos y plazos.
  const mostrarCampanaNotificaciones = sessionStatus === "authenticated";
  const enNotificaciones =
    pathname === "/notificaciones" || pathname.startsWith("/notificaciones/");

  useEffect(() => {
    bloqueadoPor2FaRef.current = false;
  }, [session?.user?.id]);

  const cargarConteoNoLeidas = useCallback(
    async (origen: "navegacion" | "evento" | "foco") => {
      if (
        !mostrarCampanaNotificaciones ||
        bloqueadoPor2FaRef.current ||
        peticionConteoActivaRef.current
      ) {
        return;
      }

      const ahora = Date.now();
      if (origen === "foco" && ahora - ultimaConsultaFocoRef.current < COOLDOWN_FOCO_NOTIFICACIONES_MS) {
        return;
      }

      peticionConteoActivaRef.current = true;
      ultimaConsultaFocoRef.current = ahora;

      try {
        const total = await contarMisNotificacionesNoLeidas();
        setConteoNoLeidas(Math.max(0, total));
      } catch (error) {
        if (esErrorSegundoFactorRequerido(error)) {
          bloqueadoPor2FaRef.current = true;
          setConteoNoLeidas(null);
        }
      } finally {
        peticionConteoActivaRef.current = false;
      }
    },
    [mostrarCampanaNotificaciones],
  );

  useEffect(() => {
    if (!mostrarCampanaNotificaciones) {
      setConteoNoLeidas(null);
      return;
    }

    void cargarConteoNoLeidas("navegacion");
  }, [mostrarCampanaNotificaciones, pathname, cargarConteoNoLeidas]);

  useEffect(() => {
    if (!mostrarCampanaNotificaciones) {
      return;
    }

    function manejarEventoActualizacion() {
      void cargarConteoNoLeidas("evento");
    }

    function manejarFocoVentana() {
      void cargarConteoNoLeidas("foco");
    }

    function manejarCambioVisibilidad() {
      if (document.visibilityState === "visible") {
        void cargarConteoNoLeidas("foco");
      }
    }

    window.addEventListener(EVENTO_NOTIFICACIONES_ACTUALIZADAS, manejarEventoActualizacion);
    window.addEventListener("focus", manejarFocoVentana);
    document.addEventListener("visibilitychange", manejarCambioVisibilidad);

    return () => {
      window.removeEventListener(EVENTO_NOTIFICACIONES_ACTUALIZADAS, manejarEventoActualizacion);
      window.removeEventListener("focus", manejarFocoVentana);
      document.removeEventListener("visibilitychange", manejarCambioVisibilidad);
    };
  }, [mostrarCampanaNotificaciones, cargarConteoNoLeidas]);
  const hrefAdmision = resolverHrefAdmision(permissions);
  const hrefEvaluacionComite = resolverHrefEvaluacionComite(permissions);
  const hrefAdministracion = resolverHrefAdministracion(permissions);
  const hrefAuditoria = resolverHrefAuditoria(permissions);
  const navItemsVisibles = useMemo(
    () =>
      mostrarPortalPostulante
        ? NAV_ITEMS_POSTULANTE
        : NAV_ITEMS.filter((item) => {
            if (item.label === "Panel de Becas") {
              return rolesFuncionales.length === 0 || puedeVerPanelBecas(rolesFuncionales);
            }
            if (
              item.label === "Donantes y Aportes" ||
              item.label === "Universidades y Convenios" ||
              item.label === "Control Presupuestario"
            ) {
              return rolesFuncionales.length === 0 || puedeVerModulosPrgInternos(rolesFuncionales);
            }
            if (item.label === "Admisión" && permissions.length > 0) {
              return tieneAlgunPermiso(permissions, PERMISOS_ADMISION);
            }
            if (item.label === "Evaluación y Comité" && permissions.length > 0) {
              return tieneAlgunPermiso(permissions, PERMISOS_EVALUACION_COMITE);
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
            if (item.label === "Indicadores") {
              return tienePermiso(permissions, "reportes:leer_institucional");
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
            if (item.label === "Evaluación y Comité") {
              return { ...item, href: hrefEvaluacionComite };
            }
            if (item.label === "Administración") return { ...item, href: hrefAdministracion };
            if (item.label === "Auditoría") return { ...item, href: hrefAuditoria };
            return item;
          }),
    [
      mostrarPortalPostulante,
      rolesFuncionales,
      permissions,
      soloExterno,
      esBecario,
      hrefAdmision,
      hrefEvaluacionComite,
      hrefAdministracion,
      hrefAuditoria,
    ],
  );

  const recalcularItemsVisibles = useCallback(() => {
    if (mostrarPortalPostulante) {
      setIndicesVisibles(null);
      return;
    }

    const navEl = navDesktopRef.current;
    const medicionEl = medicionNavRef.current;
    if (!navEl || !medicionEl) {
      return;
    }

    const anchoDisponible = Math.floor(navEl.getBoundingClientRect().width);
    if (anchoDisponible <= 0) {
      return;
    }

    const nodosItems = Array.from(
      medicionEl.querySelectorAll<HTMLElement>("[data-nav-measure-item]"),
    );
    const nodoMas = medicionEl.querySelector<HTMLElement>("[data-nav-measure-more]");
    const total = navItemsVisibles.length;

    if (nodosItems.length !== total) {
      return;
    }

    const anchos = nodosItems.map((nodo) => Math.ceil(nodo.getBoundingClientRect().width));
    const anchoMas = nodoMas ? Math.ceil(nodoMas.getBoundingClientRect().width) : 76;

    const calcularAncho = (indices: readonly number[]) =>
      indices.reduce((acc, idx) => acc + (anchos[idx] ?? 0), 0) +
      GAP_NAV_PX * Math.max(0, indices.length - 1);

    const todosLosIndices = navItemsVisibles.map((_, idx) => idx);
    if (calcularAncho(todosLosIndices) <= anchoDisponible) {
      setIndicesVisibles(null);
      setMenuMasAbierto(false);
      return;
    }

    const limiteConMas = Math.max(0, anchoDisponible - anchoMas - GAP_NAV_PX);
    const visibles: number[] = [];

    // 1. Incluir todos los ítems posibles respetando el orden original
    for (let i = 0; i < total; i += 1) {
      const candidato = [...visibles, i];
      if (calcularAncho(candidato) <= limiteConMas) {
        visibles.push(i);
      }
    }

    // 2. Garantizar que el ítem activo permanezca visible
    const indiceActivo = navItemsVisibles.findIndex((item) => esNavItemActivo(pathname, item));
    if (indiceActivo >= 0 && !visibles.includes(indiceActivo)) {
      while (visibles.length > 0 && calcularAncho([...visibles, indiceActivo]) > limiteConMas) {
        visibles.pop();
      }
      visibles.push(indiceActivo);

      // 3. Aprovechar el espacio liberado tras incluir el ítem activo
      for (let i = 0; i < total; i += 1) {
        if (visibles.includes(i)) continue;
        if (calcularAncho([...visibles, i]) <= limiteConMas) {
          visibles.push(i);
        }
      }
    }

    visibles.sort((a, b) => a - b);

    setIndicesVisibles((prev) => {
      if (prev && prev.length === visibles.length && prev.every((v, idx) => v === visibles[idx])) {
        return prev;
      }
      return visibles;
    });
  }, [mostrarPortalPostulante, navItemsVisibles, pathname]);

  useEffect(() => {
    if (mostrarPortalPostulante) {
      setIndicesVisibles(null);
      return;
    }

    let cancelado = false;
    recalcularItemsVisibles();

    if (typeof document !== "undefined" && document.fonts?.ready) {
      void document.fonts.ready.then(() => {
        if (!cancelado) {
          recalcularItemsVisibles();
        }
      });
    }

    const navEl = navDesktopRef.current;
    if (!navEl || typeof ResizeObserver === "undefined") {
      return () => {
        cancelado = true;
      };
    }

    const observer = new ResizeObserver(() => {
      recalcularItemsVisibles();
    });
    observer.observe(navEl);

    return () => {
      cancelado = true;
      observer.disconnect();
    };
  }, [mostrarPortalPostulante, recalcularItemsVisibles]);

  const { itemsBarraEscritorio, itemsMenuMas } = useMemo(() => {
    if (mostrarPortalPostulante || indicesVisibles === null) {
      return {
        itemsBarraEscritorio: navItemsVisibles,
        itemsMenuMas: [] as NavItem[],
      };
    }

    const conjuntoVisibles = new Set(indicesVisibles);
    const barra = indicesVisibles
      .map((indice) => navItemsVisibles[indice])
      .filter((item): item is NavItem => item !== undefined);
    const sobrantes = navItemsVisibles.filter((_, indice) => !conjuntoVisibles.has(indice));

    return {
      itemsBarraEscritorio: barra,
      itemsMenuMas: sobrantes,
    };
  }, [mostrarPortalPostulante, indicesVisibles, navItemsVisibles]);

  useEffect(() => {
    if (!menuMasAbierto || itemsMenuMas.length === 0) {
      focoPendienteMasRef.current = null;
      return;
    }

    if (focoPendienteMasRef.current) {
      const indiceObjetivo =
        focoPendienteMasRef.current === "last" ? itemsMenuMas.length - 1 : 0;
      focoPendienteMasRef.current = null;
      itemsMenuMasRef.current[indiceObjetivo]?.focus();
    }
  }, [menuMasAbierto, itemsMenuMas.length]);

  function manejarTeclaBotonMas(event: ReactKeyboardEvent<HTMLButtonElement>) {
    if (event.key === "ArrowDown") {
      event.preventDefault();
      focoPendienteMasRef.current = "first";
      setMenuMasAbierto(true);
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      focoPendienteMasRef.current = "last";
      setMenuMasAbierto(true);
    } else if (event.key === "Escape" && menuMasAbierto) {
      event.preventDefault();
      setMenuMasAbierto(false);
    }
  }

  function manejarTeclaItemMas(
    event: ReactKeyboardEvent<HTMLAnchorElement>,
    indice: number,
  ) {
    const total = itemsMenuMas.length;
    if (total === 0) return;

    if (event.key === "ArrowDown") {
      event.preventDefault();
      itemsMenuMasRef.current[(indice + 1) % total]?.focus();
    } else if (event.key === "ArrowUp") {
      event.preventDefault();
      itemsMenuMasRef.current[(indice - 1 + total) % total]?.focus();
    } else if (event.key === "Home") {
      event.preventDefault();
      itemsMenuMasRef.current[0]?.focus();
    } else if (event.key === "End") {
      event.preventDefault();
      itemsMenuMasRef.current[total - 1]?.focus();
    } else if (event.key === "Escape") {
      event.preventDefault();
      setMenuMasAbierto(false);
      botonMasRef.current?.focus();
    } else if (event.key === "Tab") {
      setMenuMasAbierto(false);
    }
  }

  const hayActivoEnMenuMas = itemsMenuMas.some((item) => esNavItemActivo(pathname, item));
  const rolPrincipal = obtenerRolFuncionalPrincipal(roles);
  const rolPrincipalLabel = rolPrincipal ? formatearNombreRol(rolPrincipal) : null;
  const nombreMostrar =
    textoVisible(session?.user?.name) ||
    textoVisible(session?.user?.email) ||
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
            href={
              mostrarPortalPostulante
                ? hrefInicioPortal
                : (navItemsVisibles[0]?.href ?? "/programas")
            }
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
                  ? etiquetaPortalExterno
                  : "Gestión de Becas"}
              </span>
            </span>
          </Link>

          <nav
            ref={navDesktopRef}
            className={`hidden min-w-0 flex-1 items-center gap-1 ${
              mostrarPortalPostulante ? "md:flex" : "xl:flex"
            }`}
            aria-label="Navegación principal"
          >
            {itemsBarraEscritorio.map((item) => {
              const { href, label, icon: Icon } = item;
              const activo = esNavItemActivo(pathname, item);
              return (
                <Link
                  key={label}
                  href={href}
                  aria-current={activo ? "page" : undefined}
                  className={`inline-flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-lg px-2.5 py-2 text-sm transition-colors ${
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

            {!mostrarPortalPostulante && itemsMenuMas.length > 0 && (
              <div ref={menuMasContenedorRef} className="relative shrink-0">
                <button
                  ref={botonMasRef}
                  type="button"
                  aria-haspopup="menu"
                  aria-expanded={menuMasAbierto}
                  aria-controls="topbar-menu-mas"
                  onClick={() => setMenuMasAbierto((prev) => !prev)}
                  onKeyDown={manejarTeclaBotonMas}
                  className={`inline-flex shrink-0 items-center gap-1 whitespace-nowrap rounded-lg px-2.5 py-2 text-sm transition-colors ${
                    hayActivoEnMenuMas || menuMasAbierto
                      ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C]"
                      : "border border-transparent font-medium text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                  }`}
                >
                  <span>Más</span>
                  <ChevronDown
                    className={`h-4 w-4 shrink-0 transition-transform ${
                      menuMasAbierto ? "rotate-180" : ""
                    }`}
                  />
                </button>

                {menuMasAbierto && (
                  <div
                    id="topbar-menu-mas"
                    role="menu"
                    aria-label="Más módulos de navegación"
                    className="absolute right-0 top-[calc(100%+0.5rem)] z-50 min-w-[230px] rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xl"
                  >
                    {itemsMenuMas.map((item, indice) => {
                      const { href, label, icon: Icon } = item;
                      const activo = esNavItemActivo(pathname, item);
                      return (
                        <Link
                          key={label}
                          ref={(nodo) => {
                            itemsMenuMasRef.current[indice] = nodo;
                          }}
                          href={href}
                          role="menuitem"
                          onClick={() => setMenuMasAbierto(false)}
                          onKeyDown={(event) => manejarTeclaItemMas(event, indice)}
                          aria-current={activo ? "page" : undefined}
                          className={`flex items-center gap-2.5 rounded-lg px-3 py-2 text-sm transition-colors focus:outline-none focus-visible:ring-2 focus-visible:ring-[#F97316] ${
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
                  </div>
                )}
              </div>
            )}
          </nav>
        </div>

        {!mostrarPortalPostulante && (
          <div
            aria-hidden="true"
            className="pointer-events-none invisible absolute top-0 left-0 h-0 w-full overflow-hidden"
          >
            <div
              ref={medicionNavRef}
              className="flex w-max items-center gap-1 whitespace-nowrap"
            >
              {navItemsVisibles.map((item) => {
                const { label, icon: Icon } = item;
                const activo = esNavItemActivo(pathname, item);
                return (
                  <span
                    key={label}
                    data-nav-measure-item={label}
                    className={`inline-flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-lg border border-transparent px-2.5 py-2 text-sm ${
                      activo ? "font-semibold" : "font-medium"
                    }`}
                  >
                    <Icon className="h-4 w-4 shrink-0" />
                    <span>{label}</span>
                  </span>
                );
              })}
              <span
                data-nav-measure-more="true"
                className="inline-flex shrink-0 items-center gap-1 whitespace-nowrap rounded-lg border border-transparent px-2.5 py-2 text-sm font-medium"
              >
                <span>Más</span>
                <ChevronDown className="h-4 w-4 shrink-0" />
              </span>
            </div>
          </div>
        )}

        <div className="flex shrink-0 items-center gap-3">
          {mostrarCampanaNotificaciones && (
            <Link
              href="/notificaciones"
              aria-current={enNotificaciones ? "page" : undefined}
              aria-label={
                conteoNoLeidas !== null && conteoNoLeidas > 0
                  ? `Notificaciones (${conteoNoLeidas > 99 ? "más de 99" : conteoNoLeidas} sin leer)`
                  : "Notificaciones"
              }
              title="Bandeja de notificaciones"
              className={`relative inline-flex h-9 w-9 shrink-0 items-center justify-center rounded-lg border transition-colors ${
                enNotificaciones
                  ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                  : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
              }`}
            >
              <Bell className="h-4 w-4" />
              {conteoNoLeidas !== null && conteoNoLeidas > 0 && (
                <span className="absolute -right-1.5 -top-1.5 flex h-[18px] min-w-[18px] items-center justify-center rounded-full bg-[#F97316] px-1 text-[10px] font-bold leading-none text-white shadow-xs tabular-nums">
                  {conteoNoLeidas > 99 ? "99+" : conteoNoLeidas}
                </span>
              )}
            </Link>
          )}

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
                    ? rolCortoPortalExterno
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
              mostrarPortalPostulante ? "md:hidden" : "xl:hidden"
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
              mostrarPortalPostulante ? "md:hidden" : "xl:hidden"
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
                  ? rolCortoPortalExterno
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
