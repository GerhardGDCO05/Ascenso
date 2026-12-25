"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  ClipboardCheck,
  FileCheck2,
  ShieldAlert,
  Trophy,
  Users,
  type LucideIcon,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { tieneAlgunPermiso } from "@/lib/auth/permissions";

interface EvaluacionTabItem {
  href: string;
  label: string;
  description: string;
  icon: LucideIcon;
  permisos: readonly string[];
}

const EVALUACION_TABS: readonly EvaluacionTabItem[] = [
  {
    href: "/rubricas",
    label: "Rúbricas de Evaluación",
    description: "Criterios, pesos porcentuales, publicación y clonación",
    icon: ClipboardCheck,
    permisos: ["rubricas:gestionar", "evaluaciones:calificar"],
  },
  {
    href: "/comites",
    label: "Comités y Asignaciones",
    description: "Conformación, carga de evaluadores y excepciones",
    icon: Users,
    permisos: ["comites:gestionar", "asignaciones:autorizar_excepcion"],
  },
  {
    href: "/evaluaciones",
    label: "Evaluaciones",
    description: "Bandeja ciega, calificación por criterios y supervisión",
    icon: FileCheck2,
    permisos: ["evaluaciones:calificar", "comites:gestionar"],
  },
  {
    href: "/conflictos-interes",
    label: "Conflictos de Interés",
    description: "Declaración irreversible, alertas operativas y autoridad delegada",
    icon: ShieldAlert,
    permisos: ["conflictos_interes:gestionar", "comites:gestionar"],
  },
  {
    href: "/ranking",
    label: "Ranking y Selección",
    description: "Consolidación de puntuaciones, corte por cupo y lista de espera",
    icon: Trophy,
    permisos: ["evaluaciones:leer_resultados", "evaluaciones:consolidar"],
  },
];

export function EvaluacionSubnav() {
  const pathname = usePathname();
  const { data: session, status } = useSession();
  const permissions = session?.user?.permissions ?? [];

  const tabsVisibles =
    status === "loading"
      ? EVALUACION_TABS
      : EVALUACION_TABS.filter((tab) => tieneAlgunPermiso(permissions, tab.permisos));

  if (tabsVisibles.length === 0) {
    return null;
  }

  return (
    <nav
      aria-label="Sub-navegación de Evaluación y Comité"
      className="flex flex-wrap items-center gap-2 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs"
    >
      {tabsVisibles.map(({ href, label, icon: Icon }) => {
        const activo = pathname === href || pathname.startsWith(`${href}/`);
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
