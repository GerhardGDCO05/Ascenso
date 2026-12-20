"use client";

import { Suspense, useState } from "react";
import { useSearchParams } from "next/navigation";
import { Lock, LogIn } from "lucide-react";
import { signIn } from "next-auth/react";

function LoginCard() {
  const searchParams = useSearchParams();
  const callbackUrl = searchParams.get("callbackUrl") ?? "/programas";
  const [cargando, setCargando] = useState(false);

  async function manejarInicioSesion() {
    setCargando(true);
    await signIn("keycloak", { callbackUrl });
  }

  return (
    <div className="w-full max-w-md rounded-xl border border-slate-200 bg-white p-8 shadow-xs">
      <div className="mb-6 flex items-center gap-3">
        <span className="flex h-10 w-10 items-center justify-center rounded-lg bg-[#F97316] font-display text-lg font-bold text-white shadow-xs">
          A
        </span>
        <div>
          <h1 className="font-display text-lg font-semibold text-[#0F172A]">Portal Ascenso</h1>
          <p className="text-xs text-[#64748B]">Acceso institucional con Keycloak OIDC</p>
        </div>
      </div>

      <p className="mb-6 text-sm leading-relaxed text-[#475569]">
        Inicia sesión con tu cuenta institucional. Los roles internos con verificación en dos pasos
        (<code className="rounded bg-[#F1F5F9] px-1 py-0.5 text-xs">EXIGE_2FA</code>) completarán
        su código TOTP directamente en Keycloak.
      </p>

      <button
        type="button"
        onClick={manejarInicioSesion}
        disabled={cargando}
        className="flex w-full items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-70"
      >
        <LogIn className="h-4 w-4" />
        <span>{cargando ? "Redirigiendo a Keycloak..." : "Iniciar sesión con Keycloak"}</span>
      </button>

      <div className="mt-6 flex items-center gap-2 border-t border-slate-100 pt-4 text-xs text-slate-500">
        <Lock className="h-3.5 w-3.5 text-slate-400" />
        <span>Flujo Authorization Code + PKCE (S256) · Sesión BFF segura</span>
      </div>
    </div>
  );
}

export default function LoginPage() {
  return (
    <main className="flex min-h-screen items-center justify-center bg-slate-50 px-4 py-12">
      <Suspense
        fallback={
          <div className="rounded-xl border border-slate-200 bg-white px-6 py-5 text-sm text-slate-500">
            Cargando acceso...
          </div>
        }
      >
        <LoginCard />
      </Suspense>
    </main>
  );
}
