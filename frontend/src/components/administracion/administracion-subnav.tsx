"use client";

import { useEffect, useLayoutEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { BellRing, CalendarDays, ShieldCheck, Users, type LucideIcon } from "lucide-react";
import { useSession } from "next-auth/react";
import { tieneAlgunPermiso } from "@/lib/auth/permissions";

interface AdministracionTabItem {
  href: string;
  label: string;
  icon: LucideIcon;
  permisos: readonly string[];
}

interface IndicadorPosicion {
  left: number;
  top: number;
  width: number;
  height: number;
}

const ADMINISTRACION_TABS: readonly AdministracionTabItem[] = [
  {
    href: "/administracion/calendario",
    label: "Calendario Académico",
    icon: CalendarDays,
    permisos: ["calendario:gestionar", "calendario:activar_periodo"],
  },
  {
    href: "/administracion/roles",
    label: "Roles y Permisos",
    icon: ShieldCheck,
    permisos: ["roles:gestionar"],
  },
  {
    href: "/administracion/usuarios",
    label: "Usuarios Internos",
    icon: Users,
    permisos: ["usuarios:asignar_roles"],
  },
  {
    href: "/administracion/recordatorios",
    label: "Recordatorios",
    icon: BellRing,
    permisos: ["mensajeria:atender_postulaciones"],
  },
];

// Guarda la última posición en memoria para animar el deslizamiento incluso si la subnav se remonta entre rutas.
let ultimaPosicionIndicador: IndicadorPosicion | null = null;

export function AdministracionSubnav() {
  const pathname = usePathname();
  const { data: session } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const tabsVisibles = ADMINISTRACION_TABS.filter((tab) =>
    tieneAlgunPermiso(permisos, tab.permisos),
  );
  const navRef = useRef<HTMLElement | null>(null);
  const linkRefs = useRef<Record<string, HTMLAnchorElement | null>>({});

  const [indicador, setIndicador] = useState<IndicadorPosicion | null>(
    () => ultimaPosicionIndicador,
  );
  const [animar, setAnimar] = useState(false);

  const tabActivo =
    tabsVisibles.find(
      ({ href }) => pathname === href || pathname.startsWith(`${href}/`),
    )?.href ?? tabsVisibles[0]?.href;

  useLayoutEffect(() => {
    if (!tabActivo) return;
    const activoEl = linkRefs.current[tabActivo];
    if (!activoEl) return;

    const siguiente: IndicadorPosicion = {
      left: activoEl.offsetLeft,
      top: activoEl.offsetTop,
      width: activoEl.offsetWidth,
      height: activoEl.offsetHeight,
    };

    const previo = ultimaPosicionIndicador;
    const cambioPosicion =
      previo !== null &&
      (previo.left !== siguiente.left ||
        previo.top !== siguiente.top ||
        previo.width !== siguiente.width ||
        previo.height !== siguiente.height);

    if (cambioPosicion) {
      setAnimar(false);
      setIndicador(previo);
      const raf = window.requestAnimationFrame(() => {
        setAnimar(true);
        setIndicador(siguiente);
        ultimaPosicionIndicador = siguiente;
      });
      return () => window.cancelAnimationFrame(raf);
    }

    setAnimar(false);
    setIndicador(siguiente);
    ultimaPosicionIndicador = siguiente;
  }, [tabActivo]);

  useEffect(() => {
    const actualizarPosicion = () => {
      if (!tabActivo) return;
      const activoEl = linkRefs.current[tabActivo];
      if (!activoEl) return;
      const siguiente: IndicadorPosicion = {
        left: activoEl.offsetLeft,
        top: activoEl.offsetTop,
        width: activoEl.offsetWidth,
        height: activoEl.offsetHeight,
      };
      setAnimar(false);
      setIndicador(siguiente);
      ultimaPosicionIndicador = siguiente;
    };

    window.addEventListener("resize", actualizarPosicion);
    return () => window.removeEventListener("resize", actualizarPosicion);
  }, [tabActivo]);

  if (tabsVisibles.length <= 1) {
    return null;
  }

  return (
    <nav
      ref={navRef}
      aria-label="Sub-navegación de Administración"
      className="relative inline-flex flex-wrap items-center gap-1.5 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs"
    >
      {indicador && (
        <span
          aria-hidden="true"
          style={{
            transform: `translate3d(${indicador.left}px, ${indicador.top}px, 0)`,
            width: `${indicador.width}px`,
            height: `${indicador.height}px`,
          }}
          className={`pointer-events-none absolute left-0 top-0 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] shadow-2xs ${
            animar
              ? "transition-[transform,width,height] duration-300 ease-[cubic-bezier(0.22,1,0.36,1)] motion-reduce:transition-none"
              : ""
          }`}
        />
      )}

      {tabsVisibles.map(({ href, label, icon: Icon }) => {
        const activo = href === tabActivo;
        if (tabsVisibles.length <= 1) {
    return null;
  }

  return (
          <Link
            key={href}
            ref={(el) => {
              linkRefs.current[href] = el;
            }}
            href={href}
            aria-current={activo ? "page" : undefined}
            className={`relative z-10 inline-flex items-center gap-2 rounded-lg border border-transparent px-3.5 py-2 text-sm transition-colors duration-200 ${
              activo
                ? "font-semibold text-[#EA580C]"
                : "font-medium text-[#475569] hover:bg-[#F8FAFC]/80 hover:text-[#0F172A]"
            }`}
          >
            <Icon className="h-4 w-4 shrink-0" />
            <span>{label}</span>
          </Link>
        );
      })}
    </nav>
  );
}
