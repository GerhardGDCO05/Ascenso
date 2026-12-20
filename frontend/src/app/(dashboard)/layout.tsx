import type { ReactNode } from "react";
import { AuthGuard } from "@/components/auth/auth-guard";
import { Topbar } from "@/components/layout/topbar";

export default function DashboardLayout({ children }: { children: ReactNode }) {
  return (
    <AuthGuard>
      <div className="flex min-h-screen flex-col bg-[#F8FAFC]">
        <Topbar />
        <main className="mx-auto w-full max-w-[1440px] flex-1 px-4 pb-12 pt-24 sm:px-6">
          {children}
        </main>
        <footer className="border-t border-[#E2E8F0] bg-white py-5">
          <div className="mx-auto flex w-full max-w-[1440px] flex-col items-center justify-between gap-2 px-4 text-xs text-[#64748B] sm:flex-row sm:px-6">
            <p>© 2026 ASCENSO · Administración de Programas de Becas y Presupuesto.</p>
            <p className="text-[#94A3B8]">Plataforma institucional de becas</p>
          </div>
        </footer>
      </div>
    </AuthGuard>
  );
}
