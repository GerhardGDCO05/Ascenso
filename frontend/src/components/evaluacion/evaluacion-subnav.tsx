"use client";

import Link from "next/link";
import { usePathname } from "next/navigation";
import { ClipboardCheck, Users, type LucideIcon } from "lucide-react";

interface EvaluacionTabItem {
  href: string;
  label: string;
  description: string;
  icon: LucideIcon;
}

const EVALUACION_TABS: readonly EvaluacionTabItem[] = [
  {
    href: "/rubricas",
    label: "Rúbricas de Evaluación",
    description: "Criterios, pesos porcentuales, publicación y clonación",
    icon: ClipboardCheck,
  },
  {
    href: "/comites",
    label: "Comités y Asignaciones",
    description: "Conformación, carga de evaluadores y excepciones",
    icon: Users,
  },
];

export function EvaluacionSubnav() {
  const pathname = usePathname();

  return (
    <nav
      aria-label="Sub-navegación de Evaluación y Comité"
      className="flex flex-wrap items-center gap-2 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs"
    >
      {EVALUACION_TABS.map(({ href, label, icon: Icon }) => {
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
