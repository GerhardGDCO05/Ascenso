"use client";

import { useState } from "react";
import Link from "next/link";
import { usePathname } from "next/navigation";
import {
  Building2,
  GraduationCap,
  HeartHandshake,
  Menu,
  Wallet,
  X,
  type LucideIcon,
} from "lucide-react";

interface NavItem {
  href: string;
  label: string;
  rf: string;
  icon: LucideIcon;
}

const NAV_ITEMS: NavItem[] = [
  { href: "/programas", label: "Programas", rf: "FR-11", icon: GraduationCap },
  { href: "/presupuesto", label: "Presupuesto", rf: "FR-12", icon: Wallet },
  { href: "/donantes", label: "Donantes", rf: "FR-13", icon: HeartHandshake },
  { href: "/universidades", label: "Universidades", rf: "FR-14", icon: Building2 },
];

export function Sidebar() {
  const pathname = usePathname();
  const [abiertoMovil, setAbiertoMovil] = useState(false);

  const contenidoNav = (
    <div className="flex h-full flex-col">
      <div className="flex h-16 items-center justify-between border-b border-slate-200 px-5">
        <Link href="/programas" className="flex items-center gap-2.5 font-semibold text-slate-900">
          <span className="flex h-8 w-8 items-center justify-center rounded-md bg-teal-700 text-sm font-bold text-white">
            A
          </span>
          <span>Ascenso</span>
        </Link>
        <button
          type="button"
          onClick={() => setAbiertoMovil(false)}
          className="rounded-md p-1.5 text-slate-500 hover:bg-slate-100 lg:hidden"
          aria-label="Cerrar menú"
        >
          <X className="h-5 w-5" />
        </button>
      </div>

      <nav className="flex-1 space-y-1 p-3" aria-label="Navegación principal">
        <p className="px-3 pb-1 pt-2 text-[11px] font-semibold uppercase tracking-wider text-slate-400">
          MS-PRG
        </p>
        {NAV_ITEMS.map(({ href, label, rf, icon: Icon }) => {
          const activo = pathname === href || pathname.startsWith(`${href}/`);
          return (
            <Link
              key={href}
              href={href}
              onClick={() => setAbiertoMovil(false)}
              className={`flex items-center justify-between rounded-md px-3 py-2 text-sm font-medium transition-colors ${
                activo
                  ? "bg-teal-50 text-teal-800"
                  : "text-slate-700 hover:bg-slate-100 hover:text-slate-900"
              }`}
            >
              <span className="flex items-center gap-2.5">
                <Icon className="h-4 w-4 shrink-0" />
                <span>{label}</span>
              </span>
              <span
                className={`rounded px-1.5 py-0.5 text-[10px] font-semibold ${
                  activo ? "bg-teal-100 text-teal-800" : "bg-slate-100 text-slate-500"
                }`}
              >
                {rf}
              </span>
            </Link>
          );
        })}
      </nav>

      <div className="border-t border-slate-200 px-4 py-3 text-xs text-slate-500">
        Portal base Next.js · listo para pantallas Stitch
      </div>
    </div>
  );

  return (
    <>
      <button
        type="button"
        onClick={() => setAbiertoMovil(true)}
        className="fixed left-3 top-3.5 z-30 rounded-md border border-slate-200 bg-white p-1.5 text-slate-700 shadow-xs hover:bg-slate-50 lg:hidden"
        aria-label="Abrir menú de navegación"
      >
        <Menu className="h-5 w-5" />
      </button>

      {abiertoMovil && (
        <div
          className="fixed inset-0 z-40 bg-slate-900/40 lg:hidden"
          onClick={() => setAbiertoMovil(false)}
          aria-hidden="true"
        />
      )}

      <aside
        className={`fixed inset-y-0 left-0 z-50 w-64 border-r border-slate-200 bg-white transition-transform lg:static lg:translate-x-0 ${
          abiertoMovil ? "translate-x-0" : "-translate-x-full"
        }`}
      >
        {contenidoNav}
      </aside>
    </>
  );
}
