import { apiGet, apiPost } from "@/lib/api/client";
import { aCodigoEnum } from "@/lib/api/ms-becas/catalogo";
import { crearCabecerasComando } from "@/lib/api/ms-becas/http";
import type { OpcionesComandoBeca } from "@/lib/api/ms-becas/http";
import type {
  ActualizarDatosPagoRequest,
  CalendarioDesembolsoDto,
  ConfirmarDesembolsoRequest,
  ConsultaDesembolsosQuery,
  DesembolsoDto,
  PaginaDesembolsosDto,
  ProgramarCalendarioRequest,
  RegistrarEjecucionRequest,
  RegistrarIncidenciaRequest,
} from "@/lib/api/ms-becas/types";

const BASE = "api/v1/becas";

export function programarCalendarioDesembolso(
  becaId: string,
  payload: ProgramarCalendarioRequest,
  opciones?: OpcionesComandoBeca,
): Promise<string> {
  const body = {
    periodoAcademicoId: payload.periodoAcademicoId,
    frecuencia: aCodigoEnum(payload.frecuencia),
    destinatario: aCodigoEnum(payload.destinatario),
    montoMaximoAprobadoPeriodo: payload.montoMaximoAprobadoPeriodo,
    fechaInicio: payload.fechaInicio,
    fechaFin: payload.fechaFin,
    cuotas: payload.cuotas.map((cuota) => ({
      numeroCuota: cuota.numeroCuota,
      fechaProgramada: cuota.fechaProgramada,
      monto: cuota.monto,
    })),
  };

  return apiPost<string>("becas", `${BASE}/${becaId}/calendarios-desembolso`, body, {
    headers: crearCabecerasComando(opciones),
  });
}

export function consultarCalendariosDesembolso(
  becaId: string,
  params: { pagina?: number; tamanoPagina?: number } = {},
): Promise<CalendarioDesembolsoDto[]> {
  return apiGet<CalendarioDesembolsoDto[]>(
    "becas",
    `${BASE}/${becaId}/calendarios-desembolso`,
    {
      query: {
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 50,
      },
    },
  );
}

export function actualizarDatosPagoBecario(
  becaId: string,
  payload: ActualizarDatosPagoRequest,
  opciones?: OpcionesComandoBeca,
): Promise<string> {
  const body = {
    nombreBanco: payload.nombreBanco,
    codigoBanco: payload.codigoBanco,
    tipoCuenta: aCodigoEnum(payload.tipoCuenta),
    numeroCuenta: payload.numeroCuenta,
    documentoTitular: payload.documentoTitular,
    codigoOtp: payload.codigoOtp,
  };

  return apiPost<string>("becas", `${BASE}/${becaId}/datos-pago`, body, {
    headers: crearCabecerasComando(opciones),
  });
}

export function consultarCuotasDesembolso(
  calendarioId: string,
  params: { pagina?: number; tamanoPagina?: number } = {},
): Promise<DesembolsoDto[]> {
  return apiGet<DesembolsoDto[]>(
    "becas",
    `${BASE}/calendarios-desembolso/${calendarioId}/cuotas`,
    {
      query: {
        pagina: params.pagina ?? 1,
        tamanoPagina: params.tamanoPagina ?? 50,
      },
    },
  );
}

export function registrarEjecucionDesembolso(
  calendarioId: string,
  numeroCuota: number,
  payload: RegistrarEjecucionRequest,
  opciones?: OpcionesComandoBeca,
): Promise<DesembolsoDto> {
  const body = {
    monto: payload.monto,
    fechaEjecucion: payload.fechaEjecucion,
    destinatario: aCodigoEnum(payload.destinatario),
    datosPagoBecarioId: payload.datosPagoBecarioId?.trim() || null,
    cuentaDestinoCifrada: payload.cuentaDestinoCifrada,
    metodoPago: aCodigoEnum(payload.metodoPago),
    referenciaBancaria: payload.referenciaBancaria,
  };

  return apiPost<DesembolsoDto>(
    "becas",
    `${BASE}/calendarios-desembolso/${calendarioId}/cuotas/${numeroCuota}/ejecucion`,
    body,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function registrarIncidenciaDesembolso(
  calendarioId: string,
  numeroCuota: number,
  payload: RegistrarIncidenciaRequest,
  opciones?: OpcionesComandoBeca,
): Promise<string> {
  const body = {
    estado: aCodigoEnum(payload.estado),
    motivo: payload.motivo,
    observacionBanco: payload.observacionBanco,
  };

  return apiPost<string>(
    "becas",
    `${BASE}/calendarios-desembolso/${calendarioId}/cuotas/${numeroCuota}/incidencias`,
    body,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function resolverIncidenciaDesembolso(
  calendarioId: string,
  numeroCuota: number,
  incidenciaId: string,
  opciones?: OpcionesComandoBeca,
): Promise<DesembolsoDto> {
  return apiPost<DesembolsoDto>(
    "becas",
    `${BASE}/calendarios-desembolso/${calendarioId}/cuotas/${numeroCuota}/incidencias/${incidenciaId}/resolver`,
    undefined,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function reintentarDesembolso(
  calendarioId: string,
  numeroCuota: number,
  opciones?: OpcionesComandoBeca,
): Promise<DesembolsoDto> {
  return apiPost<DesembolsoDto>(
    "becas",
    `${BASE}/calendarios-desembolso/${calendarioId}/cuotas/${numeroCuota}/reintentar`,
    undefined,
    { headers: crearCabecerasComando(opciones) },
  );
}

export function confirmarDesembolso(
  calendarioId: string,
  numeroCuota: number,
  payload: ConfirmarDesembolsoRequest,
  opciones?: OpcionesComandoBeca,
): Promise<DesembolsoDto> {
  return apiPost<DesembolsoDto>(
    "becas",
    `${BASE}/calendarios-desembolso/${calendarioId}/cuotas/${numeroCuota}/confirmar`,
    { codigoOtp: payload.codigoOtp },
    { headers: crearCabecerasComando(opciones) },
  );
}

/**
 * Endpoint planificado: listado transversal de desembolsos para la vista
 * operativa. El backend actual solo expone calendarios y cuotas por beca.
 */
export function consultarDesembolsos(
  params: ConsultaDesembolsosQuery = {},
): Promise<PaginaDesembolsosDto> {
  return apiGet<PaginaDesembolsosDto>("becas", `${BASE}/desembolsos`, {
    query: {
      pagina: params.pagina ?? 1,
      tamanoPagina: params.tamanoPagina ?? 20,
      busqueda: params.busqueda,
      estado: params.estado,
      periodoAcademicoId: params.periodoAcademicoId,
      becaId: params.becaId,
    },
  });
}
