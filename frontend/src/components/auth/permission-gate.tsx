"use client";

import type { ReactNode } from "react";
import { useSession } from "next-auth/react";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

export interface PermissionGateProps {
  permission?: string;
  anyOf?: readonly string[];
  fallback?: ReactNode;
  children: ReactNode;
}

export function PermissionGate({
  permission,
  anyOf,
  fallback = null,
  children,
}: PermissionGateProps) {
  const { data: session } = useSession();
  const permisosUsuario = session?.user?.permissions ?? [];

  let autorizado = false;
  if (permission) {
    autorizado = tienePermiso(permisosUsuario, permission);
  } else if (anyOf && anyOf.length > 0) {
    autorizado = tieneAlgunPermiso(permisosUsuario, anyOf);
  }

  if (!autorizado) {
    return <>{fallback}</>;
  }

  return <>{children}</>;
}
