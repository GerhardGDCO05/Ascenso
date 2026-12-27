"use client";

import { useEffect, useLayoutEffect, useRef, useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  BarChart3,
  ClipboardCheck,
  GraduationCap,
  History,
  LayoutGrid,
  Mail,
  PauseCircle,
  RefreshCw,
  Wallet,
  type LucideIcon,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";

interface BecaTabItem {
  href: string;
  label: string;
  icon: LucideIcon;
  exact?: boolean;
}

interface IndicadorPosicion {
  left: number;
  top: number;
  width: number;
  height: number;
}

const BECAS_TABS: readonly BecaTabItem[] = [
  { href: "/becas", label: "Panel", icon: LayoutGrid, exact: true },
  { href: "/becas/otorgamiento", label: "Otorgamiento", icon: ClipboardCheck },
  { href: "/becas/ofertas", label: "Ofertas", icon: Mail },
  { href: "/becas/otorgadas", label: "Becas otorgadas", icon: GraduationCap },
  { href: "/becas/desembolsos", label: "Desembolsos", icon: Wallet },
  { href: "/becas/renovaciones", label: "Renovaciones", icon: RefreshCw },
  { href: "/becas/pausas", label: "Pausas", icon: PauseCircle },
  { href: "/becas/historial", label: "Historial", icon: History },
  { href: "/becas/reportes", label: "Reportes", icon: BarChart3 },
];

// Conserva la última posición para animar el deslizamiento entre rutas aunque la subnav se remonte.
let ultimaPosicionIndicadorBecas: IndicadorPosicion | null = null;

export function BecasSubnav() {
  const pathname = usePathname();
  const { esEnlaceUniversidad, esAdminBeca, esAdminFinanciero, esAuditor } =
    usePermisosBeca();
  const navRef = useRef<HTMLElement | null>(null);
  const linkRefs = useRef<Record<string, HTMLAnchorElement | null>>({});

  const soloEnlaceUniversidad =
    esEnlaceUniversidad && !esAdminBeca && !esAdminFinanciero && !esAuditor;

  const tabsVisibles = soloEnlaceUniversidad
    ? BECAS_TABS.filter((tab) => tab.href === "/becas/reportes")
    : BECAS_TABS;

  const [indicador, setIndicador] = useState<IndicadorPosicion | null>(
    () => ultimaPosicionIndicadorBecas,
  );
  const [animar, setAnimar] = useState(false);

  const tabActivo =
    tabsVisibles.find((tab) =>
      tab.exact
        ? pathname === tab.href
        : pathname === tab.href || pathname.startsWith(`${tab.href}/`),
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

    const previo = ultimaPosicionIndicadorBecas;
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
        ultimaPosicionIndicadorBecas = siguiente;
      });
      return () => window.cancelAnimationFrame(raf);
    }

    setAnimar(false);
    setIndicador(siguiente);
    ultimaPosicionIndicadorBecas = siguiente;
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
      ultimaPosicionIndicadorBecas = siguiente;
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
      aria-label="Sub-navegación de Gestión de Becas"
      className="relative flex w-full max-w-full flex-wrap items-center gap-1 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs lg:inline-flex lg:w-auto"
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
            className={`relative z-10 inline-flex items-center gap-1.5 whitespace-nowrap rounded-lg border border-transparent px-3 py-1.5 text-xs transition-colors duration-200 sm:text-sm ${
              activo
                ? "font-semibold text-[#EA580C]"
                : "font-medium text-[#475569] hover:bg-[#F8FAFC]/80 hover:text-[#0F172A]"
            }`}
          >
            <Icon className="h-3.5 w-3.5 shrink-0 sm:h-4 sm:w-4" />
            <span>{label}</span>
          </Link>
        );
      })}
    </nav>
  );
}
