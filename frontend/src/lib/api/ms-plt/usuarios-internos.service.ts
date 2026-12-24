import { apiGet, apiPost, apiPut } from "@/lib/api/client";
import type {
  ActivarUsuarioInternoRequest,
  ActualizarAsignacionesUsuarioRequest,
  DesactivarUsuarioInternoRequest,
  EstadoUsuarioFiltroQuery,
  ListaPaginadaPltDto,
  RegistrarUsuarioInternoPayload,
  TipoUsuarioCodigo,
  TipoUsuarioValorSolicitud,
  UsuarioInternoDto,
  UsuarioInternoResumenDto,
} from "@/lib/api/ms-plt/types";

export interface FiltrosUsuariosInternos {
  estado?: EstadoUsuarioFiltroQuery;
  codigoRol?: string;
  programaId?: string;
  pagina?: number;
  tamanoPagina?: number;
}

function mapearTipoUsuarioASolicitud(tipo: TipoUsuarioCodigo): TipoUsuarioValorSolicitud {
  return tipo === "ENLACE_INSTITUCIONAL" ? 2 : 1;
}

export function listarUsuariosInternos(
  filtros: FiltrosUsuariosInternos = {},
  signal?: AbortSignal,
): Promise<ListaPaginadaPltDto<UsuarioInternoResumenDto>> {
  return apiGet<ListaPaginadaPltDto<UsuarioInternoResumenDto>>(
    "plt",
    "api/v1/usuarios-internos",
    {
      query: {
        estado: filtros.estado,
        codigoRol: filtros.codigoRol,
        programaId: filtros.programaId,
        pagina: filtros.pagina ?? 1,
        tamanoPagina: filtros.tamanoPagina ?? 20,
      },
      signal,
    },
  );
}

export function obtenerUsuarioInternoPorId(
  usuarioId: string,
  signal?: AbortSignal,
): Promise<UsuarioInternoDto> {
  return apiGet<UsuarioInternoDto>(
    "plt",
    `api/v1/usuarios-internos/${encodeURIComponent(usuarioId)}`,
    signal ? { signal } : undefined,
  );
}

/**
 * Registra un usuario interno en MS-PLT.
 * `MS-PLT` serializa el enum `TipoUsuario` como entero (`1 = Interno`, `2 = EnlaceInstitucional`).
 */
export function registrarUsuarioInterno(
  payload: RegistrarUsuarioInternoPayload,
): Promise<UsuarioInternoDto> {
  return apiPost<UsuarioInternoDto>("plt", "api/v1/usuarios-internos", {
    nombres: payload.nombres,
    apellidos: payload.apellidos,
    email: payload.email,
    tipoUsuario: mapearTipoUsuarioASolicitud(payload.tipoUsuario),
    solicitar2FA: payload.solicitar2FA,
    asignaciones: payload.asignaciones,
    tipoDocumento: payload.tipoDocumento ?? null,
    numeroDocumento: payload.numeroDocumento ?? null,
    telefono: payload.telefono ?? null,
  });
}

export function actualizarAsignacionesUsuario(
  usuarioId: string,
  request: ActualizarAsignacionesUsuarioRequest,
): Promise<UsuarioInternoDto> {
  return apiPut<UsuarioInternoDto>(
    "plt",
    `api/v1/usuarios-internos/${encodeURIComponent(usuarioId)}/asignaciones`,
    request,
  );
}

export function desactivarUsuarioInterno(
  usuarioId: string,
  request?: DesactivarUsuarioInternoRequest,
): Promise<UsuarioInternoDto> {
  return apiPost<UsuarioInternoDto>(
    "plt",
    `api/v1/usuarios-internos/${encodeURIComponent(usuarioId)}/desactivar`,
    request ?? {},
  );
}

export function activarUsuarioInterno(
  usuarioId: string,
  request?: ActivarUsuarioInternoRequest,
): Promise<UsuarioInternoDto> {
  return apiPost<UsuarioInternoDto>(
    "plt",
    `api/v1/usuarios-internos/${encodeURIComponent(usuarioId)}/activar`,
    request ?? {},
  );
}
