"use client";

import { useMemo } from "react";
import { useSession } from "next-auth/react";
import { tieneRol } from "@/lib/auth/permissions";
import {
  esSesionExclusivamenteExterna,
  puedeGenerarReporteBecas,
  puedeVerPanelBecas,
  tieneAlgunRolNormalizado,
} from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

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
  const roles = useMemo(() => session?.user?.roles ?? [], [session?.user?.roles]);
  const permissions = useMemo(
    () => session?.user?.permissions ?? [],
    [session?.user?.permissions],
  );
  const rolesFuncionales = useMemo(() => obtenerRolesFuncionales(roles), [roles]);
  const cargandoSesion = status === "loading";

  const esCoordinador = tieneRol(roles, ROLES_BECA.COORDINADOR_PROGRAMA);
  const esDireccion = tieneRol(roles, ROLES_BECA.DIRECCION);
  const esAdminBeca = esCoordinador || esDireccion;
  const esAdminFinanciero = tieneRol(roles, ROLES_BECA.ADMIN_FINANCIERO);
  const esBecario = tieneRol(roles, ROLES_BECA.BECARIO);
  const esPostulante = tieneRol(roles, ROLES_BECA.POSTULANTE);
  const esEnlaceUniversidad = tieneRol(roles, ROLES_BECA.ENLACE_UNIVERSIDAD);
  const esEvaluador = tieneAlgunRolNormalizado(rolesFuncionales, ["MIEMBRO_COMITE", "EVALUADOR"]);
  const esAuditor = tieneAlgunRolNormalizado(rolesFuncionales, [
    "AUDITOR_INTERNO",
    "AUDITOR_EXTERNO",
  ]);
  const esUsuarioExternoPortal = esSesionExclusivamenteExterna(rolesFuncionales, permissions);
  const puedeAccederPanelBecas =
    rolesFuncionales.length === 0 || puedeVerPanelBecas(rolesFuncionales);
  const puedeGenerarReportes = puedeGenerarReporteBecas(rolesFuncionales);

  return {
    roles,
    rolesFuncionales,
    permissions,
    cargandoSesion,
    esCoordinador,
    esDireccion,
    esAdminBeca,
    esAdminFinanciero,
    esBecario,
    esPostulante,
    esEnlaceUniversidad,
    esEvaluador,
    esAuditor,
    esUsuarioExternoPortal,
    puedeAccederPanelBecas,
    puedeGenerarReportes,
    puedeGestionarDesembolsos: esAdminFinanciero || esCoordinador,
    puedeEntregarReporte: esBecario || esEnlaceUniversidad,
  };
}
