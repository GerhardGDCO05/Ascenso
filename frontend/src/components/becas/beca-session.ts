"use client";

import { useSession } from "next-auth/react";
import { tieneRol } from "@/lib/auth/permissions";

export const ROLES_BECA = {
  COORDINADOR_PROGRAMA: "COORDINADOR_PROGRAMA",
  DIRECCION: "DIRECCION",
  ADMIN_FINANCIERO: "ADMIN_FINANCIERO",
  BECARIO: "BECARIO",
  ENLACE_UNIVERSIDAD: "ENLACE_UNIVERSIDAD",
  POSTULANTE: "POSTULANTE",
} as const;

/**
 * Centraliza la lectura de roles de la sesión para habilitar acciones de
 * becas según las políticas del servicio. La autorización definitiva siempre
 * la aplica el backend.
 */
export function usePermisosBeca() {
  const { data: session, status } = useSession();
  const roles = session?.user?.roles ?? [];
  const cargandoSesion = status === "loading";

  const esCoordinador = tieneRol(roles, ROLES_BECA.COORDINADOR_PROGRAMA);
  const esDireccion = tieneRol(roles, ROLES_BECA.DIRECCION);
  const esAdminBeca = esCoordinador || esDireccion;
  const esAdminFinanciero = tieneRol(roles, ROLES_BECA.ADMIN_FINANCIERO);
  const esBecario = tieneRol(roles, ROLES_BECA.BECARIO);
  const esPostulante = tieneRol(roles, ROLES_BECA.POSTULANTE);
  const esEnlaceUniversidad = tieneRol(roles, ROLES_BECA.ENLACE_UNIVERSIDAD);

  return {
    roles,
    cargandoSesion,
    esCoordinador,
    esDireccion,
    esAdminBeca,
    esAdminFinanciero,
    esBecario,
    esPostulante,
    esEnlaceUniversidad,
    puedeGestionarDesembolsos: esAdminFinanciero || esCoordinador,
    puedeEntregarReporte: esBecario || esEnlaceUniversidad,
  };
}
