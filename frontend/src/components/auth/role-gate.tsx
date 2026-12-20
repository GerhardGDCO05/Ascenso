"use client";

import type { ReactNode } from "react";
import { useSession } from "next-auth/react";
import { tieneRol } from "@/lib/auth/permissions";

export type RolEvaluacion = "COORDINADOR_PROGRAMA" | "DIRECCION" | "MIEMBRO_COMITE";

export interface RoleGateProps {
  role?: RolEvaluacion;
  anyOf?: readonly RolEvaluacion[];
  fallback?: ReactNode;
  children: ReactNode;
}

export function RoleGate({ role, anyOf, fallback = null, children }: RoleGateProps) {
  const { data: session } = useSession();
  const rolesUsuario = session?.user?.roles ?? [];

  let autorizado = false;
  if (role) {
    autorizado = tieneRol(rolesUsuario, role);
  } else if (anyOf && anyOf.length > 0) {
    autorizado = anyOf.some((rolRequerido) => tieneRol(rolesUsuario, rolRequerido));
  }

  if (!autorizado) {
    return <>{fallback}</>;
  }

  return <>{children}</>;
}
