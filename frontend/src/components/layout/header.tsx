"use client";

import { useState } from "react";
import { LogOut, ShieldCheck } from "lucide-react";
import { signOut, useSession } from "next-auth/react";

export function Header() {
  const { data: session } = useSession();
  const [cerrandoSesion, setCerrandoSesion] = useState(false);

  const roles = session?.user?.roles ?? [];
  const permissions = session?.user?.permissions ?? [];
  const nombreMostrar = session?.user?.name ?? session?.user?.email ?? "Usuario institucional";

  async function manejarCerrarSesion() {
    setCerrandoSesion(true);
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
    <header className="flex h-16 shrink-0 items-center justify-between border-b border-slate-200 bg-white pl-14 pr-4 lg:px-6">
      <div className="min-w-0">
        <p className="truncate text-sm font-semibold text-slate-900">Plataforma de Becas Ascenso</p>
        <p className="hidden truncate text-xs text-slate-500 sm:block">
          Gestión de programas, presupuesto, donantes y universidades aliadas
        </p>
      </div>

      <div className="flex items-center gap-3">
        <div className="hidden text-right sm:block">
          <p className="text-sm font-medium text-slate-900">{nombreMostrar}</p>
          <p className="flex items-center justify-end gap-1 text-xs text-slate-500">
            <ShieldCheck className="h-3.5 w-3.5 text-teal-700" />
            <span>
              {roles.length > 0 ? roles.join(", ") : "Sin roles"} · {permissions.length} permisos
            </span>
          </p>
        </div>

        <button
          type="button"
          onClick={manejarCerrarSesion}
          disabled={cerrandoSesion}
          className="inline-flex items-center gap-1.5 rounded-md border border-slate-200 bg-white px-3 py-1.5 text-xs font-medium text-slate-700 transition-colors hover:bg-slate-50 disabled:cursor-not-allowed disabled:opacity-60"
        >
          <LogOut className="h-3.5 w-3.5" />
          <span>{cerrandoSesion ? "Saliendo..." : "Cerrar sesión"}</span>
        </button>
      </div>
    </header>
  );
}
