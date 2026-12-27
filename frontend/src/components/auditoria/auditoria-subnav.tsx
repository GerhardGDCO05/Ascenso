"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { FileArchive, HeartHandshake, ScrollText, type LucideIcon } from "lucide-react";
import { useSession } from "next-auth/react";
import { tieneAlgunPermiso } from "@/lib/auth/permissions";

interface AuditoriaTabItem {
  href: string;
  label: string;
  icon: LucideIcon;
  permisos: readonly string[];
}

/** Pestañas del módulo de Auditoría y Reportería (`MS-AUD`, integrante 5). */
export const AUDITORIA_TABS: readonly AuditoriaTabItem[] = [
  {
    href: "/auditoria",
    label: "Bitácora de decisiones",
    icon: ScrollText,
    permisos: ["auditoria:leer"],
  },
  {
    href: "/auditoria/impacto-donantes",
    label: "Impacto a donantes",
    icon: HeartHandshake,
    permisos: ["reportes:leer_impacto_donante"],
  },
  {
    href: "/auditoria/externa",
    label: "Auditoría externa",
    icon: FileArchive,
    permisos: ["auditoria:exportar_externa"],
  },
];

/** Primera pestaña del módulo que la sesión puede abrir. */
export function resolverHrefAuditoria(permissions: readonly string[]): string {
  return AUDITORIA_TABS.find((tab) => tieneAlgunPermiso(permissions, tab.permisos))?.href ?? "/auditoria";
}

/** Permisos que habilitan al menos una pestaña del módulo. */
export const PERMISOS_MODULO_AUDITORIA = AUDITORIA_TABS.flatMap((tab) => tab.permisos);

export function AuditoriaSubnav() {
  const pathname = usePathname();
  const { data: session, status } = useSession();
  const permissions = session?.user?.permissions ?? [];

  const tabsVisibles =
    status === "loading"
      ? AUDITORIA_TABS
      : AUDITORIA_TABS.filter((tab) => tieneAlgunPermiso(permissions, tab.permisos));

  if (tabsVisibles.length === 0) {
    return null;
  }

  return (
    <nav
      aria-label="Sub-navegación de Auditoría y Reportería"
      className="flex flex-wrap items-center gap-2 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs"
    >
      {tabsVisibles.map(({ href, label, icon: Icon }) => {
        const activo = href === "/auditoria" ? pathname === href : pathname === href || pathname.startsWith(`${href}/`);
        return (
          <Link
            key={href}
            href={href}
            aria-current={activo ? "page" : undefined}
            className={`inline-flex items-center gap-2 rounded-lg px-3.5 py-2 text-sm transition-colors ${
              activo
                ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C] shadow-2xs"
                : "border border-transparent font-medium text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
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
