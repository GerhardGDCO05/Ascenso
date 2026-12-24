import type { EstadoPostulacionCodigo } from "@/lib/api/ms-pos/postulante.types";

export interface PostulacionEquipoResumenDto {
  id: string;
  codigoPostulacion: string;
  postulanteId: string;
  nombrePostulante: string;
  documentoIdentidad: string;
  correoPostulante: string;
  convocatoriaId: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  estado: EstadoPostulacionCodigo;
  fechaEnvio: string;
  totalDocumentos: number;
  documentosAprobados: number;
  documentosPendientes: number;
  documentosRechazados: number;
  documentosPlazoVencido: number;
  requiereSubsanacion: boolean;
  version: number;
}

export interface ListaPaginadaPostulacionesDto {
  elementos: PostulacionEquipoResumenDto[];
  totalElementos: number;
  pagina: number;
  tamanioPagina: number;
  totalPaginas: number;
}

export interface FiltrosListadoPostulaciones {
  convocatoriaId?: string;
  estado?: EstadoPostulacionCodigo | "";
  busqueda?: string;
  pagina?: number;
  tamanioPagina?: number;
}

export interface RechazarDocumentoPayload {
  motivoRechazo: string;
  fechaLimiteCorreccion: string;
}

export interface ReabrirSubsanacionPayload {
  justificacion: string;
  nuevaFechaLimiteCorreccion: string;
}

export interface AnularElegibilidadPayload {
  justificacion: string;
  versionEsperada: number;
}
