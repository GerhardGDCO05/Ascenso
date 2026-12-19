"use client";

import { useEffect, type ReactNode } from "react";
import { usePathname, useRouter } from "next/navigation";
import { useSession } from "next-auth/react";

export function AuthGuard({ children }: { children: ReactNode }) {
  const { data: session, status } = useSession();
  const router = useRouter();
  const pathname = usePathname();

  const sesionInvalida =
    status === "unauthenticated" || session?.error === "RefreshAccessTokenError";

  useEffect(() => {
    if (sesionInvalida) {
      const callbackUrl = encodeURIComponent(pathname || "/programas");
      router.replace(`/login?callbackUrl=${callbackUrl}`);
    }
  }, [sesionInvalida, pathname, router]);

  if (status === "loading" || sesionInvalida) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-slate-50 p-6">
        <div className="rounded-lg border border-slate-200 bg-white px-6 py-5 text-sm text-slate-600 shadow-xs">
          Verificando sesión institucional...
        </div>
      </div>
    );
  }

  return <>{children}</>;
}
