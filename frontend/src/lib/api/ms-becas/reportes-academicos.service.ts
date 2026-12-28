import { apiGet, apiPost } from "@/lib/api/client";
import {
  estadoMatriculaParaFormulario,
  normalizarConsecuencia,
  normalizarEstadoConsecuencia,
  normalizarEstadoMatricula,
  normalizarEstadoReporte,
  normalizarFuenteReporte,
  normalizarTipoCondicion,
} from "@/lib/api/ms-becas/catalogo";
import {
  agregarPdfAlFormulario,
  calcularSha256Hex,
  crearCabecerasComando,
  validarPdfBeca,
} from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  AplicarConsecuenciaRequest,
  ConfirmarEvaluacionRequest,
  ConsultaReportesAcademicosQuery,
  EvaluacionPermanenciaDto,
  PaginaReportesAcademicosDto,
  RegistrarReporteAcademicoRequest,
  ReporteAcademicoDto,
  ReporteAcademicoResumenDto,
} from "@/lib/api/ms-becas/types";

const BASE = "api/v1/becas";

function normalizarEvaluacion(
  dto: EvaluacionPermanenciaDto,
): EvaluacionPermanenciaDto {
  return {
    ...dto,
    detalleCondiciones: (dto.detalleCondiciones ?? []).map((detalle) => ({
      ...detalle,
      condicion: normalizarTipoCondicion(detalle.condicion),
    })),
    consecuenciaRecomendada: normalizarConsecuencia(dto.consecuenciaRecomendada),
    consecuenciaAplicada: normalizarConsecuencia(dto.consecuenciaAplicada),
    estadoConfirmacion: normalizarEstadoConsecuencia(dto.estadoConfirmacion),
  };
}

function normalizarReporte(dto: ReporteAcademicoDto): ReporteAcademicoDto {
  return {
    ...dto,
    estadoMatricula: normalizarEstadoMatricula(dto.estadoMatricula),
    fuenteEntrega: normalizarFuenteReporte(dto.fuenteEntrega),
    estado: normalizarEstadoReporte(dto.estado),
    evaluacion: dto.evaluacion ? normalizarEvaluacion(dto.evaluacion) : null,
  };
}

export async function registrarReporteAcademico(
  becaId: string,
  payload: RegistrarReporteAcademicoRequest,
  opciones?: OpcionesComandoBeca,
): Promise<ReporteAcademicoDto> {
  const hash = payload.hashSha256?.trim() || (await calcularSha256Hex(payload.archivo));
  const formulario = new FormData();

  formulario.append("periodoAcademicoId", payload.periodoAcademicoId);
  formulario.append("promedioPeriodo", String(payload.promedioPeriodo));
  formulario.append("materiasAprobadas", String(payload.materiasAprobadas));
  formulario.append("materiasReprobadas", String(payload.materiasReprobadas));
  formulario.append("materiasCursando", String(payload.materiasCursando));
  formulario.append("creditosAprobados", String(payload.creditosAprobados));
  formulario.append(
    "estadoMatricula",
    estadoMatriculaParaFormulario(payload.estadoMatricula),
  );
  formulario.append("universidadAliadaId", payload.universidadAliadaId);
  formulario.append("hashSha256", hash);

  if (
    payload.horasServicioCumplidas !== undefined &&
    payload.horasServicioCumplidas !== null
  ) {
    formulario.append("horasServicioCumplidas", String(payload.horasServicioCumplidas));
  }
  if ((payload.horasServicioCumplidas ?? 0) > 0) {
    if (payload.archivoServicio) {
      const error = await validarPdfBeca(payload.archivoServicio);
      if (error) throw new Error(error);
      agregarPdfAlFormulario(formulario, "archivoServicio", payload.archivoServicio);
      formulario.append(
        "hashComprobanteServicioSha256",
        await calcularSha256Hex(payload.archivoServicio),
      );
    } else if (payload.urlComprobanteServicio?.trim() && payload.hashComprobanteServicioSha256?.trim()) {
      formulario.append("urlComprobanteServicio", payload.urlComprobanteServicio.trim());
      formulario.append("hashComprobanteServicioSha256", payload.hashComprobanteServicioSha256.trim());
    } else {
      throw new Error("Adjunta el comprobante de las horas de servicio en formato PDF.");
    }
  }

  agregarPdfAlFormulario(formulario, "archivo", payload.archivo);

  const dto = await apiPost<ReporteAcademicoDto>(
    "becas",
    `${BASE}/${becaId}/reportes-academicos`,
    formulario,
    { headers: crearCabecerasComando(opciones) },
  );

  return normalizarReporte(dto);
}

export async function evaluarReporteAcademico(
  becaId: string,
  reporteId: string,
  opciones?: OpcionesComandoBeca,
): Promise<EvaluacionPermanenciaDto> {
  const dto = await apiPost<EvaluacionPermanenciaDto>(
    "becas",
    `${BASE}/${becaId}/reportes-academicos/${reporteId}/evaluaciones`,
    undefined,
    { headers: crearCabecerasComando(opciones) },
  );
  return normalizarEvaluacion(dto);
}

export async function aplicarConsecuenciaPermanencia(
  becaId: string,
  reporteId: string,
  payload: AplicarConsecuenciaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<EvaluacionPermanenciaDto> {
  const dto = await apiPost<EvaluacionPermanenciaDto>(
    "becas",
    `${BASE}/${becaId}/reportes-academicos/${reporteId}/consecuencia`,
    { codigoOtp: payload.codigoOtp?.trim() || null },
    { headers: crearCabecerasComando(opciones) },
  );
  return normalizarEvaluacion(dto);
}

export async function confirmarEvaluacionPermanencia(
  becaId: string,
  reporteId: string,
  payload: ConfirmarEvaluacionRequest,
  opciones?: OpcionesComandoBeca,
): Promise<EvaluacionPermanenciaDto> {
  const dto = await apiPost<EvaluacionPermanenciaDto>(
    "becas",
    `${BASE}/${becaId}/reportes-academicos/${reporteId}/evaluaciones/confirmacion`,
    payload,
    { headers: crearCabecerasComando(opciones) },
  );
  return normalizarEvaluacion(dto);
}

export async function obtenerReporteAcademico(
  becaId: string,
  reporteId: string,
): Promise<ReporteAcademicoDto> {
  const dto = await apiGet<ReporteAcademicoDto>(
    "becas",
    `${BASE}/${becaId}/reportes-academicos/${reporteId}`,
  );
  return normalizarReporte(dto);
}

export async function obtenerEvaluacionPermanencia(
  becaId: string,
  reporteId: string,
): Promise<EvaluacionPermanenciaDto> {
  const dto = await apiGet<EvaluacionPermanenciaDto>(
    "becas",
    `${BASE}/${becaId}/reportes-academicos/${reporteId}/evaluacion`,
  );
  return normalizarEvaluacion(dto);
}

/**
 * Lista de forma paginada y filtrada los reportes académicos visibles según el rol y alcance.
 */
export async function consultarReportesAcademicos(
  params: ConsultaReportesAcademicosQuery = {},
): Promise<PaginaReportesAcademicosDto> {
  const dto = await apiGet<PaginaReportesAcademicosDto>(
    "becas",
    `${BASE}/reportes-academicos`,
    {
      query: {
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 10,
        busqueda: params.busqueda,
        programaBecaId: params.programaBecaId,
        periodoAcademicoId: params.periodoAcademicoId,
        becaId: params.becaId,
        estado: params.estado,
      },
    },
  );

  return {
    ...dto,
    items: (dto.items ?? []).map((item: ReporteAcademicoResumenDto) => ({
      ...item,
      estadoMatricula: normalizarEstadoMatricula(item.estadoMatricula),
      fuenteEntrega: normalizarFuenteReporte(item.fuenteEntrega),
      estado: normalizarEstadoReporte(item.estado),
      evaluacion: item.evaluacion ? normalizarEvaluacion(item.evaluacion) : null,
    })),
  };
}

export function resolverDestinoReporte(codigoBeca: string) {
  return apiGet<{
    becaId: string;
    programaBecaId: string;
    periodoAcademicoId: string;
    universidadAliadaId: string;
  }>("becas", `${BASE}/reportes-academicos/destino`, { query: { codigoBeca } });
}
