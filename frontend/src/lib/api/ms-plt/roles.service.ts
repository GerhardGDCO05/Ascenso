import { apiDelete, apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ActualizarRolRequest,
  CrearRolRequest,
  PermisoDto,
  RolDto,
  RolResumenDto,
} from "@/lib/api/ms-plt/types";

export function listarPermisos(): Promise<PermisoDto[]> {
  return apiGet<PermisoDto[]>("plt", "api/v1/permisos");
}

export function listarRoles(): Promise<RolResumenDto[]> {
  return apiGet<RolResumenDto[]>("plt", "api/v1/roles");
}

export function obtenerRolPorId(rolId: string): Promise<RolDto> {
  return apiGet<RolDto>("plt", `api/v1/roles/${encodeURIComponent(rolId)}`);
}

export function crearRol(request: CrearRolRequest): Promise<RolDto> {
  return apiPost<RolDto>("plt", "api/v1/roles", request);
}

export function actualizarRol(rolId: string, request: ActualizarRolRequest): Promise<RolDto> {
  return apiPut<RolDto>("plt", `api/v1/roles/${encodeURIComponent(rolId)}`, request);
}

export function eliminarRol(rolId: string, versionEsperada?: number): Promise<void> {
  return apiDelete<void>("plt", `api/v1/roles/${encodeURIComponent(rolId)}`, {
    query: versionEsperada !== undefined ? { versionEsperada } : undefined,
  });
}
