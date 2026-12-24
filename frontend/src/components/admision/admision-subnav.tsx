"use client";

import { useEffect, useLayoutEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import { useSession } from "next-auth/react";
import { FileCheck2, Megaphone, type LucideIcon } from "lucide-react";
import { tieneAlgunPermiso } from "@/lib/auth/permissions";

interface AdmisionTabItem {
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

const ADMISION_TABS: readonly AdmisionTabItem[] = [
  {
    href: "/convocatorias",
    label: "Convocatorias",
    icon: Megaphone,
    permisos: ["convocatorias:leer"],
  },
  {
    href: "/postulaciones",
    label: "Revisión de Postulaciones",
    icon: FileCheck2,
    permisos: ["postulaciones:leer_todas", "postulaciones:revisar_documentos"],
  },
];

// Conserva la última posición para animar el deslizamiento entre rutas aunque la subnav se remonte.
let ultimaPosicionIndicadorAdmision: IndicadorPosicion | null = null;

export function AdmisionSubnav() {
  const pathname = usePathname();
  const { data: session, status } = useSession();
  const navRef = useRef<HTMLElement | null>(null);
  const linkRefs = useRef<Record<string, HTMLAnchorElement | null>>({});

  const tabsVisibles = useMemo(() => {
    const permisos = session?.user?.permissions ?? [];
    if (status === "loading" || permisos.length === 0) {
      return ADMISION_TABS;
    }
    return ADMISION_TABS.filter((tab) => tieneAlgunPermiso(permisos, tab.permisos));
  }, [session?.user?.permissions, status]);

  const [indicador, setIndicador] = useState<IndicadorPosicion | null>(
    () => ultimaPosicionIndicadorAdmision,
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

    const previo = ultimaPosicionIndicadorAdmision;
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
        ultimaPosicionIndicadorAdmision = siguiente;
      });
      return () => window.cancelAnimationFrame(raf);
    }

    setAnimar(false);
    setIndicador(siguiente);
    ultimaPosicionIndicadorAdmision = siguiente;
  }, [tabActivo, tabsVisibles.length]);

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
      ultimaPosicionIndicadorAdmision = siguiente;
    };

    window.addEventListener("resize", actualizarPosicion);
    return () => window.removeEventListener("resize", actualizarPosicion);
  }, [tabActivo]);

  if (status !== "loading" && tabsVisibles.length <= 1) {
    return null;
  }

  return (
    <nav
      ref={navRef}
      aria-label="Sub-navegación de Admisión"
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
