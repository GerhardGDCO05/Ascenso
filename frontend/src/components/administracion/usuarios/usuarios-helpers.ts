import type { AsignacionRolSolicitudDto } from "@/lib/api/ms-plt/types";

export interface RolOpcionUi {
  codigo: string;
  nombre: string;
  exige2FA: boolean;
}

export const ROLES_CON_ALCANCE_PROGRAMA = new Set([
  "COORDINADOR_PROGRAMA",
  "MIEMBRO_COMITE",
]);

export const ROLES_BASE_INTERNOS_FALLBACK: readonly RolOpcionUi[] = [
  { codigo: "DIRECCION", nombre: "Dirección", exige2FA: true },
  { codigo: "COORDINADOR_PROGRAMA", nombre: "Coordinador de Programa", exige2FA: true },
  { codigo: "MIEMBRO_COMITE", nombre: "Miembro del Comité", exige2FA: true },
  { codigo: "ADMIN_FINANCIERO", nombre: "Administrador Financiero", exige2FA: true },
  { codigo: "AUDITOR_INTERNO", nombre: "Auditor Interno", exige2FA: true },
  { codigo: "AUDITOR_EXTERNO", nombre: "Auditor Externo", exige2FA: true },
  { codigo: "ENLACE_UNIVERSIDAD", nombre: "Enlace Universitario", exige2FA: false },
];

const GUID_REGEX =
  /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function esGuidValido(valor: string): boolean {
  return GUID_REGEX.test(valor.trim());
}

export function rolRequiereAlcancePrograma(codigoRol: string): boolean {
  return ROLES_CON_ALCANCE_PROGRAMA.has(codigoRol.trim().toUpperCase());
}

export function construirAsignacionesSolicitud(
  rolesSeleccionados: readonly string[],
  programaIdsSeleccionados: readonly string[],
): AsignacionRolSolicitudDto[] {
  return rolesSeleccionados.map((codigoRol) => ({
    codigoRol,
    programaIds: rolRequiereAlcancePrograma(codigoRol)
      ? [...programaIdsSeleccionados]
      : null,
  }));
}

export function acortarGuid(id: string): string {
  return id.length > 13 ? `${id.slice(0, 8)}…${id.slice(-4)}` : id;
}

export function obtenerIniciales(nombres: string, apellidos: string): string {
  const primera = nombres.trim()[0] ?? "";
  const segunda = apellidos.trim()[0] ?? "";
  const res = `${primera}${segunda}`.toUpperCase();
  return res || "US";
}
