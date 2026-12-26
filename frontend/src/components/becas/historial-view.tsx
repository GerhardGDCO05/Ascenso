"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { AlertTriangle, Eye, Loader2, Search, ShieldCheck } from "lucide-react";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";
import {
  BecaSectionShell,
  crearFiltrosDesdeConfig,
  type BecaKpiValor,
} from "@/components/becas/beca-section-shell";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoRolBeca,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  etiquetaCodigo,
  normalizarEstadoBeca,
  normalizarEstadoCompromiso,
  normalizarEstadoOferta,
  normalizarTipoCierreBeca,
  normalizarTipoEntidadHistorial,
  varianteEstado,
} from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFechaHora,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  errorVisibleBeca,
  textoVisibleBeca,
} from "@/lib/api/ms-becas/http";
import { obtenerBeca } from "@/lib/api/ms-becas/becas.service";
import {
  buscarBecariosHistorial,
  obtenerFichaHistorialBecario,
  obtenerMiHistorialBecario,
} from "@/lib/api/ms-becas/historial.service";
import type {
  BecaDto,
  EstadoBecaAuditoriaDto,
  FichaHistorialAuditoriaDto,
  HechoHistorialAuditoriaDto,
  HistorialEstadoBecaDto,
  HistorialEventoDto,
  PaginaResultadoAuditoriaDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA_BECARIOS = 10;
const TAMANO_PAGINA_HECHOS = 10;
const COLUMNAS_HECHOS = ["Fecha", "Evento", "Beca", "Actor", "Estado", "Detalle"];
const configBase = configuracionesBecas.historial;

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

function normalizarEstadoHecho(estado?: string | null): string | null {
  if (!estado) {
    return null;
  }

  return normalizarEstadoBeca(estado);
}

function mapearEventoBeca(beca: BecaDto, evento: HistorialEstadoBecaDto): HistorialEventoDto {
  return {
    historialId: evento.historialId,
    becaId: beca.becaId,
    codigoBeca: beca.codigoBeca || null,
    tipoEntidad: normalizarTipoEntidadHistorial(evento.tipoEntidad),
    estadoBecaAnterior: evento.estadoBecaAnterior
      ? normalizarEstadoBeca(evento.estadoBecaAnterior)
      : null,
    estadoBecaNuevo: evento.estadoBecaNuevo
      ? normalizarEstadoBeca(evento.estadoBecaNuevo)
      : null,
    estadoOfertaAnterior: evento.estadoOfertaAnterior
      ? normalizarEstadoOferta(evento.estadoOfertaAnterior)
      : null,
    estadoOfertaNuevo: evento.estadoOfertaNuevo
      ? normalizarEstadoOferta(evento.estadoOfertaNuevo)
      : null,
    estadoCompromisoAnterior: evento.estadoCompromisoAnterior
      ? normalizarEstadoCompromiso(evento.estadoCompromisoAnterior)
      : null,
    estadoCompromisoNuevo: evento.estadoCompromisoNuevo
      ? normalizarEstadoCompromiso(evento.estadoCompromisoNuevo)
      : null,
    fechaCambio: evento.fechaCambio,
    usuarioAutorId: evento.usuarioAutorId,
    motivo: evento.motivo,
    justificacionDetallada: evento.justificacionDetallada,
    estadoTerminalIrreversible: evento.estadoTerminalIrreversible,
  };
}

function estadoPrincipalEvento(evento: HistorialEventoDto): string | null {
  return (
    evento.estadoBecaNuevo ??
    evento.estadoOfertaNuevo ??
    evento.estadoCompromisoNuevo ??
    null
  );
}

export function HistorialView() {
  const { esBecario, esAdminBeca, esAdminFinanciero, cargandoSesion } = usePermisosBeca();
  const esAdminHistorial = esAdminBeca || esAdminFinanciero;
  const modoBecarioPropio = !esAdminHistorial && esBecario;

  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [errorFiltro, setErrorFiltro] = useState<string | null>(null);

  const [becarios, setBecarios] =
    useState<PaginaResultadoAuditoriaDto<EstadoBecaAuditoriaDto> | null>(null);
  const [miHistorial, setMiHistorial] =
    useState<PaginaResultadoAuditoriaDto<HechoHistorialAuditoriaDto> | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [postulanteIdInput, setPostulanteIdInput] = useState("");
  const [periodoFichaInput, setPeriodoFichaInput] = useState("");
  const [paginaFicha, setPaginaFicha] = useState(1);
  const [ficha, setFicha] = useState<FichaHistorialAuditoriaDto | null>(null);
  const [cargandoFicha, setCargandoFicha] = useState(false);
  const [errorFicha, setErrorFicha] = useState<unknown>(null);
  const [errorValidacionFicha, setErrorValidacionFicha] = useState<string | null>(null);

  const [becaIdInput, setBecaIdInput] = useState("");
  const [beca, setBeca] = useState<BecaDto | null>(null);
  const [cargandoBeca, setCargandoBeca] = useState(false);
  const [errorBeca, setErrorBeca] = useState<unknown>(null);
  const [errorValidacionBeca, setErrorValidacionBeca] = useState<string | null>(null);

  const cargarLista = useCallback(async () => {
    if (cargandoSesion) {
      return;
    }

    if (!esAdminHistorial && !modoBecarioPropio) {
      setCargandoLista(false);
      setBecarios(null);
      setMiHistorial(null);
      return;
    }

    setCargandoLista(true);
    setErrorLista(null);
    setErrorFiltro(null);

    try {
      if (esAdminHistorial) {
        const programaId = idFiltro(filtrosAplicados["Programa"]);
        const periodoId = idFiltro(filtrosAplicados["Periodo académico"]);

        if (!programaId && !periodoId) {
          setBecarios(null);
          setMiHistorial(null);
          setCargandoLista(false);
          return;
        }

        if (programaId && !esGuidValido(programaId)) {
          setErrorFiltro("El filtro de programa debe ser un identificador válido.");
          setCargandoLista(false);
          return;
        }

        if (periodoId && !esGuidValido(periodoId)) {
          setErrorFiltro("El filtro de periodo académico debe ser un identificador válido.");
          setCargandoLista(false);
          return;
        }

        const respuesta = await buscarBecariosHistorial({
          programaId,
          periodoId,
          pagina,
          tamanoPagina: TAMANO_PAGINA_BECARIOS,
        });
        setBecarios(respuesta);
        setMiHistorial(null);
      } else {
        const respuesta = await obtenerMiHistorialBecario({
          pagina,
          tamanoPagina: TAMANO_PAGINA_HECHOS,
        });
        setMiHistorial(respuesta);
        setBecarios(null);
      }
    } catch (err) {
      setBecarios(null);
      setMiHistorial(null);
      setErrorLista(errorVisibleBeca(err));
    } finally {
      setCargandoLista(false);
    }
  }, [cargandoSesion, esAdminHistorial, modoBecarioPropio, pagina, filtrosAplicados]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  const cargarFicha = useCallback(
    async (postulanteId: string, periodoId?: string, paginaSolicitada = 1) => {
      const idLimpio = postulanteId.trim();
      const periodoLimpio = periodoId?.trim() || undefined;

      if (!esGuidValido(idLimpio)) {
        setErrorValidacionFicha("Ingresa un identificador de postulante válido (UUID).");
        return;
      }

      if (periodoLimpio && !esGuidValido(periodoLimpio)) {
        setErrorValidacionFicha("El periodo académico opcional debe ser un identificador válido (UUID).");
        return;
      }

      setCargandoFicha(true);
      setErrorValidacionFicha(null);
      setErrorFicha(null);
      try {
        const data = await obtenerFichaHistorialBecario(idLimpio, {
          periodoId: periodoLimpio,
          pagina: paginaSolicitada,
          tamanoPagina: TAMANO_PAGINA_HECHOS,
        });
        setFicha(data);
        setPostulanteIdInput(data.postulanteEstudianteId);
        setPaginaFicha(data.hechos.pagina);
      } catch (err) {
        setFicha(null);
        setErrorFicha(errorVisibleBeca(err));
      } finally {
        setCargandoFicha(false);
      }
    },
    [],
  );

  const cargarBeca = useCallback(async (id: string) => {
    const limpio = id.trim();
    if (!esGuidValido(limpio)) {
      setErrorValidacionBeca("Ingresa un identificador de beca válido (UUID).");
      return;
    }

    setCargandoBeca(true);
    setErrorValidacionBeca(null);
    setErrorBeca(null);
    try {
      const data = await obtenerBeca(limpio);
      setBeca(data);
      setBecaIdInput(data.becaId);
    } catch (err) {
      setBeca(null);
      setErrorBeca(errorVisibleBeca(err));
    } finally {
      setCargandoBeca(false);
    }
  }, []);

  const faltaFiltroInicial =
    esAdminHistorial &&
    !idFiltro(filtrosAplicados["Programa"]) &&
    !idFiltro(filtrosAplicados["Periodo académico"]);

  const configActiva = useMemo(
    () =>
      modoBecarioPropio
        ? {
            ...configBase,
            filters: [],
            columns: COLUMNAS_HECHOS,
          }
        : faltaFiltroInicial
          ? {
              ...configBase,
              emptyTitle: "Ingresa un programa o periodo académico",
              emptyDescription:
                "Indica el identificador del programa de becas o del periodo académico y presiona Aplicar filtros para consultar el historial institucional.",
            }
          : configBase,
    [modoBecarioPropio, faltaFiltroInicial],
  );

  const elementosBecarios = useMemo(() => becarios?.elementos ?? [], [becarios]);
  const elementosMiHistorial = useMemo(() => miHistorial?.elementos ?? [], [miHistorial]);
  const eventosBeca = useMemo(
    () => (beca ? beca.historial.map((evento) => mapearEventoBeca(beca, evento)) : []),
    [beca],
  );

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (esAdminHistorial) {
      if (!becarios) {
        return [
          { value: "—", footer: "Becas encontradas" },
          { value: "—", footer: "Activas u otorgadas" },
          { value: "—", footer: "Ficha consultada" },
          { value: "—", footer: "Alertas de doble beneficio" },
        ];
      }

      const vigentes = elementosBecarios.filter((item) => {
        const estado = normalizarEstadoBeca(item.estadoActual);
        return estado === "ACTIVA" || estado === "OTORGADA" || estado === "RENOVADA";
      }).length;
      const hechosFicha = ficha ? ficha.hechos.totalElementos : null;
      const alertasDoble = ficha ? ficha.alertasDobleBeneficio.length : null;

      return [
        { value: String(becarios.totalElementos), footer: "Becas en el historial" },
        { value: String(vigentes), footer: "Vigentes en la página actual" },
        {
          value: hechosFicha !== null ? String(hechosFicha) : "—",
          footer: "Hechos en la ficha abierta",
        },
        {
          value: alertasDoble !== null ? String(alertasDoble) : "—",
          footer: "Alertas de doble beneficio",
        },
      ];
    }

    if (modoBecarioPropio && miHistorial) {
      const cambios = elementosMiHistorial.filter(
        (h) => h.estadoAnterior !== null && h.estadoAnterior !== h.estadoNuevo,
      ).length;
      const conOtp = elementosMiHistorial.filter((h) => h.operacionConOtp).length;
      const terminales = elementosMiHistorial.filter((h) => h.estadoTerminalIrreversible).length;

      return [
        { value: String(miHistorial.totalElementos), footer: "Hechos en tu historial" },
        { value: String(cambios), footer: "Transiciones en esta página" },
        { value: String(conOtp), footer: "Operaciones con OTP" },
        { value: String(terminales), footer: "Eventos terminales irreversibles" },
      ];
    }

    return [
      { value: "—", footer: "Línea de tiempo" },
      { value: "—", footer: "Activas u otorgadas" },
      { value: "—", footer: "Transiciones registradas" },
      { value: "—", footer: "Requieren seguimiento" },
    ];
  }, [
    esAdminHistorial,
    modoBecarioPropio,
    becarios,
    miHistorial,
    elementosBecarios,
    elementosMiHistorial,
    ficha,
  ]);

  function manejarAplicarFiltros() {
    const programa = idFiltro(filtros["Programa"]);
    const periodo = idFiltro(filtros["Periodo académico"]);

    if (esAdminHistorial && !programa && !periodo) {
      setErrorLista(null);
      setErrorFiltro(
        "Ingresa al menos un identificador de programa o de periodo académico para consultar el historial.",
      );
      return;
    }

    setErrorFiltro(null);
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function renderFilaHechoAuditoria(hecho: HechoHistorialAuditoriaDto, index: number) {
    const tipo = normalizarTipoEntidadHistorial(hecho.tipoEntidad);
    const estadoAnterior = normalizarEstadoHecho(hecho.estadoAnterior);
    const estadoNuevo = normalizarEstadoHecho(hecho.estadoNuevo);

    return (
      <tr
        key={`${hecho.entidadReferenciaId}-${hecho.fechaHecho}-${index}`}
        className="hover:bg-[#F8FAFC]"
      >
        <td className="whitespace-nowrap px-4 py-3">
          {formatearFechaHora(hecho.fechaHecho)}
        </td>
        <td className="px-4 py-3">
          <div className="font-semibold text-[#0F172A]">{etiquetaCodigo(tipo)}</div>
          <div className="text-[11px] text-[#64748B]">
            {estadoAnterior
              ? `De ${etiquetaCodigo(estadoAnterior)} a ${etiquetaCodigo(estadoNuevo)}`
              : etiquetaCodigo(estadoNuevo)}
          </div>
        </td>
        <td className="px-4 py-3">
          <div className="font-mono text-[11px] font-semibold text-[#0F172A]">
            {truncarGuid(hecho.becaId)}
          </div>
          <div className="font-mono text-[10px] text-[#64748B]">
            Per. {truncarGuid(hecho.periodoAcademicoId)}
          </div>
        </td>
        <td className="whitespace-nowrap px-4 py-3">
          <div className="font-mono text-[11px]">{truncarGuid(hecho.usuarioAutorId)}</div>
          {hecho.operacionConOtp && (
            <span className="mt-1 inline-flex items-center gap-1 rounded bg-[#ECFDF5] px-1.5 py-0.5 text-[10px] font-semibold text-[#047857]">
              <ShieldCheck className="h-3 w-3" />
              OTP
            </span>
          )}
        </td>
        <td className="whitespace-nowrap px-4 py-3">
          <div className="flex flex-col items-start gap-1">
            {estadoNuevo ? (
              <Badge variant={varianteEstado(estadoNuevo)} dot>
                {etiquetaCodigo(estadoNuevo)}
              </Badge>
            ) : (
              <span className="text-[#94A3B8]">—</span>
            )}
            {hecho.estadoTerminalIrreversible && (
              <Badge variant="danger">Terminal</Badge>
            )}
          </div>
        </td>
        <td className="max-w-[320px] px-4 py-3">
          <div className="font-medium text-[#0F172A]">
            {textoVisibleBeca(hecho.motivoJustificado)}
          </div>
        </td>
      </tr>
    );
  }

  function renderFilaBecario(item: EstadoBecaAuditoriaDto) {
    const estado = normalizarEstadoBeca(item.estadoActual);
    return (
      <tr key={`${item.becaId}-${item.periodoAcademicoId}`} className="hover:bg-[#F8FAFC]">
        <td className="whitespace-nowrap px-4 py-3">
          {formatearFechaHora(item.fechaUltimoCambio)}
        </td>
        <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px] font-semibold text-[#0F172A]">
          {truncarGuid(item.postulanteEstudianteId)}
        </td>
        <td className="px-4 py-3">
          <div className="font-mono text-[11px] font-semibold text-[#0F172A]">
            {truncarGuid(item.becaId)}
          </div>
          <div className="font-mono text-[10px] text-[#64748B]">
            Cadena {truncarGuid(item.cadenaBecaId)}
          </div>
        </td>
        <td className="px-4 py-3">
          <div className="font-mono text-[11px] text-[#0F172A]">
            Prog. {truncarGuid(item.programaBecaId)}
          </div>
          <div className="font-mono text-[10px] text-[#64748B]">
            Per. {truncarGuid(item.periodoAcademicoId)}
          </div>
        </td>
        <td className="whitespace-nowrap px-4 py-3">
          <Badge variant={varianteEstado(estado)} dot>
            {etiquetaCodigo(estado)}
          </Badge>
        </td>
        <td className="whitespace-nowrap px-4 py-3">
          <button
            type="button"
            onClick={() => {
              setPostulanteIdInput(item.postulanteEstudianteId);
              void cargarFicha(item.postulanteEstudianteId, periodoFichaInput, 1);
            }}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <Eye className="h-3.5 w-3.5" />
            Ver ficha
          </button>
        </td>
      </tr>
    );
  }

  function renderFilaEventoBeca(evento: HistorialEventoDto) {
    const estado = estadoPrincipalEvento(evento);
    return (
      <tr key={evento.historialId} className="hover:bg-[#F8FAFC]">
        <td className="whitespace-nowrap px-4 py-3">
          {formatearFechaHora(evento.fechaCambio)}
        </td>
        <td className="px-4 py-3">
          <div className="font-semibold text-[#0F172A]">
            {etiquetaCodigo(evento.tipoEntidad)}
          </div>
          <div className="text-[11px] text-[#64748B]">
            {evento.estadoBecaAnterior || evento.estadoOfertaAnterior || evento.estadoCompromisoAnterior
              ? `De ${etiquetaCodigo(
                  evento.estadoBecaAnterior ??
                    evento.estadoOfertaAnterior ??
                    evento.estadoCompromisoAnterior,
                )} a ${etiquetaCodigo(estado)}`
              : etiquetaCodigo(estado)}
          </div>
        </td>
        <td className="px-4 py-3">
          <div className="font-mono text-[11px] font-semibold text-[#0F172A]">
            {evento.codigoBeca ?? truncarGuid(evento.becaId)}
          </div>
          <div className="font-mono text-[10px] text-[#64748B]">
            {truncarGuid(evento.becaId)}
          </div>
        </td>
        <td className="whitespace-nowrap px-4 py-3 font-mono text-[11px]">
          {truncarGuid(evento.usuarioAutorId)}
        </td>
        <td className="whitespace-nowrap px-4 py-3">
          {estado ? (
            <Badge variant={varianteEstado(estado)} dot>
              {etiquetaCodigo(estado)}
            </Badge>
          ) : (
            <span className="text-[#94A3B8]">—</span>
          )}
        </td>
        <td className="max-w-[320px] px-4 py-3">
          <div className="font-medium text-[#0F172A]">
            {textoVisibleBeca(evento.motivo)}
          </div>
          {evento.justificacionDetallada && (
            <div className="mt-0.5 text-[11px] leading-relaxed text-[#64748B]">
              {textoVisibleBeca(evento.justificacionDetallada)}
            </div>
          )}
        </td>
      </tr>
    );
  }

  const avisoLista = errorFiltro ? (
    <div className="rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-xs font-medium text-[#B91C1C]">
      {errorFiltro}
    </div>
  ) : errorLista ? (
    <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
  ) : undefined;

  const hayRegistros = esAdminHistorial
    ? elementosBecarios.length > 0
    : elementosMiHistorial.length > 0;

  const paginacion = esAdminHistorial
    ? becarios && elementosBecarios.length > 0
      ? {
          pagina: becarios.pagina,
          tamanoPagina: becarios.tamanoPagina,
          totalRegistros: becarios.totalElementos,
          onChangePagina: setPagina,
          etiquetaEntidad: "becas",
        }
      : undefined
    : miHistorial && elementosMiHistorial.length > 0
      ? {
          pagina: miHistorial.pagina,
          tamanoPagina: miHistorial.tamanoPagina,
          totalRegistros: miHistorial.totalElementos,
          onChangePagina: setPagina,
          etiquetaEntidad: "hechos",
        }
      : undefined;

  return (
    <BecaSectionShell
      config={configActiva}
      kpis={kpis}
      estado={
        cargandoLista || cargandoSesion
          ? { label: "Consultando historial...", variant: "neutral" }
          : becarios || miHistorial
            ? {
                label: modoBecarioPropio ? "Mi historial conectado" : "Historial conectado",
                variant: "success",
              }
            : faltaFiltroInicial
              ? { label: "Esperando filtro", variant: "neutral" }
              : errorLista
                ? { label: "Error de consulta", variant: "danger" }
                : { label: configBase.status, variant: configBase.statusVariant }
      }
      filtros={
        modoBecarioPropio
          ? []
          : crearFiltrosDesdeConfig(configActiva, filtros, (label, valor) => {
              setFiltros((prev) => ({ ...prev, [label]: valor }));
              if (errorFiltro) setErrorFiltro(null);
            })
      }
      onAplicarFiltros={modoBecarioPropio ? undefined : manejarAplicarFiltros}
      aplicandoFiltros={cargandoLista}
      avisoSuperior={
        !cargandoSesion && !esBecario && !esAdminHistorial ? (
          <AvisoRolBeca mensaje="No cuentas con permisos para consultar este historial." />
        ) : undefined
      }
      avisoLista={avisoLista}
      cargando={cargandoLista || cargandoSesion}
      hayRegistros={hayRegistros}
      mostrarEstadoVacio={!errorLista && !errorFiltro}
      paginacion={paginacion}
      descripcionTabla={
        modoBecarioPropio
          ? "Línea de tiempo cronológica de tus becas registradas"
          : "Último estado conocido por beca y persona en el historial institucional"
      }
      despuesTabla={
        <div className="space-y-6">
          {esAdminHistorial && (
            <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
              <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
                <div>
                  <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                    Ficha integral por persona
                  </h2>
                  <p className="mt-0.5 text-xs text-[#64748B]">
                    Consulta todas las becas de una persona, su línea de tiempo cronológica y
                    posibles alertas de doble beneficio.
                  </p>
                </div>
                <Badge variant="neutral">Consulta auditable</Badge>
              </div>

              <form
                onSubmit={(event) => {
                  event.preventDefault();
                  void cargarFicha(postulanteIdInput, periodoFichaInput, 1);
                }}
                className="mt-4 grid gap-3 sm:grid-cols-[1fr_1fr_auto] sm:items-start"
              >
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="historial-postulante-id">
                    Identificador del postulante
                  </label>
                  <div className="relative mt-1">
                    <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                    <input
                      id="historial-postulante-id"
                      type="text"
                      value={postulanteIdInput}
                      onChange={(event) => setPostulanteIdInput(event.target.value)}
                      placeholder="UUID del postulante"
                      className={`${CLASE_CAMPO_BECA} mt-0 pl-9 font-mono`}
                    />
                  </div>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="historial-ficha-periodo-id">
                    Periodo académico (opcional)
                  </label>
                  <input
                    id="historial-ficha-periodo-id"
                    type="text"
                    value={periodoFichaInput}
                    onChange={(event) => setPeriodoFichaInput(event.target.value)}
                    placeholder="UUID del periodo"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                  />
                </div>
                <button
                  type="submit"
                  disabled={cargandoFicha}
                  className={`${CLASE_BOTON_PRIMARIO} sm:mt-6`}
                >
                  {cargandoFicha && <Loader2 className="h-4 w-4 animate-spin" />}
                  Consultar ficha
                </button>
              </form>

              {errorValidacionFicha && (
                <p className="mt-2 text-xs font-medium text-[#DC2626]">{errorValidacionFicha}</p>
              )}

              {Boolean(errorFicha) && (
                <ProblemAlert
                  error={errorFicha}
                  onDismiss={() => setErrorFicha(null)}
                  className="mt-4"
                />
              )}

              {ficha && !cargandoFicha && (
                <div className="mt-5 space-y-5 border-t border-[#F1F5F9] pt-5">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div>
                      <h3 className="text-base font-bold text-[#0F172A]">
                        Postulante {truncarGuid(ficha.postulanteEstudianteId)}
                      </h3>
                      <p className="mt-0.5 font-mono text-[11px] text-[#64748B]">
                        {ficha.postulanteEstudianteId}
                      </p>
                    </div>
                    <div className="flex flex-wrap items-center gap-2">
                      <Badge variant="neutral">
                        {ficha.becas.length} beca{ficha.becas.length === 1 ? "" : "s"}
                      </Badge>
                      <Badge variant="neutral">
                        {ficha.hechos.totalElementos} hecho
                        {ficha.hechos.totalElementos === 1 ? "" : "s"}
                      </Badge>
                      {ficha.tieneConflictoDobleBeneficio && (
                        <Badge variant="danger" dot>
                          Conflicto de doble beneficio
                        </Badge>
                      )}
                    </div>
                  </div>

                  {ficha.alertasDobleBeneficio.length > 0 && (
                    <div className="rounded-lg border border-[#FCD34D] bg-[#FFFBEB] p-4">
                      <div className="flex items-start gap-2.5">
                        <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#B45309]" />
                        <div className="space-y-1.5 text-xs text-[#92400E]">
                          <p className="font-semibold text-[#78350F]">
                            Alerta de doble beneficio detectada ({ficha.alertasDobleBeneficio.length}{" "}
                            periodo{ficha.alertasDobleBeneficio.length === 1 ? "" : "s"})
                          </p>
                          <ul className="space-y-1">
                            {ficha.alertasDobleBeneficio.map((alerta) => (
                              <li key={alerta.periodoAcademicoId} className="font-mono text-[11px]">
                                Periodo {truncarGuid(alerta.periodoAcademicoId)} ·{" "}
                                {alerta.becaIds.length} becas activas (
                                {alerta.becaIds.map(truncarGuid).join(", ")})
                              </li>
                            ))}
                          </ul>
                        </div>
                      </div>
                    </div>
                  )}

                  <div>
                    <h4 className="mb-2 text-xs font-semibold uppercase tracking-wide text-[#64748B]">
                      Becas de la persona y último estado
                    </h4>
                    {ficha.becas.length === 0 ? (
                      <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                        No hay becas registradas para esta persona.
                      </p>
                    ) : (
                      <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-3">
                        {ficha.becas.map((item) => {
                          const estado = normalizarEstadoBeca(item.estadoActual);
                          return (
                            <div
                              key={`${item.becaId}-${item.periodoAcademicoId}`}
                              className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5"
                            >
                              <div className="flex items-center justify-between gap-2">
                                <span className="font-mono text-xs font-semibold text-[#0F172A]">
                                  {truncarGuid(item.becaId)}
                                </span>
                                <Badge variant={varianteEstado(estado)} dot>
                                  {etiquetaCodigo(estado)}
                                </Badge>
                              </div>
                              <div className="mt-2 space-y-1 text-[11px] text-[#64748B]">
                                <div className="font-mono">
                                  Cadena: {truncarGuid(item.cadenaBecaId)}
                                </div>
                                <div className="font-mono">
                                  Programa: {truncarGuid(item.programaBecaId)}
                                </div>
                                <div className="font-mono">
                                  Periodo: {truncarGuid(item.periodoAcademicoId)}
                                </div>
                                <div>
                                  Último cambio: {formatearFechaHora(item.fechaUltimoCambio)}
                                </div>
                              </div>
                            </div>
                          );
                        })}
                      </div>
                    )}
                  </div>

                  <div>
                    <h4 className="mb-2 text-xs font-semibold uppercase tracking-wide text-[#64748B]">
                      Línea de tiempo de hechos
                    </h4>
                    {ficha.hechos.elementos.length === 0 ? (
                      <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                        No se registran hechos para esta ficha en el periodo seleccionado.
                      </p>
                    ) : (
                      <>
                        <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
                          <table className="min-w-full text-left text-xs">
                            <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                              <tr>
                                {COLUMNAS_HECHOS.map((column) => (
                                  <th
                                    key={column}
                                    className="whitespace-nowrap px-4 py-2.5 font-bold"
                                  >
                                    {column}
                                  </th>
                                ))}
                              </tr>
                            </thead>
                            <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                              {ficha.hechos.elementos.map(renderFilaHechoAuditoria)}
                            </tbody>
                          </table>
                        </div>
                        {ficha.hechos.totalElementos > ficha.hechos.tamanoPagina && (
                          <div className="mt-3">
                            <Pagination
                              pagina={paginaFicha}
                              tamanoPagina={ficha.hechos.tamanoPagina}
                              totalRegistros={ficha.hechos.totalElementos}
                              onChangePagina={(nuevaPagina) => {
                                void cargarFicha(
                                  ficha.postulanteEstudianteId,
                                  periodoFichaInput,
                                  nuevaPagina,
                                );
                              }}
                              etiquetaEntidad="hechos"
                            />
                          </div>
                        )}
                      </>
                    )}
                  </div>
                </div>
              )}
            </section>
          )}

          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
            <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
              <div>
                <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                  Historial de una beca
                </h2>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  Ingresa el identificador de la beca para consultar sus eventos y transiciones
                  registradas.
                </p>
              </div>
              <Badge variant="neutral">Consulta directa</Badge>
            </div>

            <form
              onSubmit={(event) => {
                event.preventDefault();
                void cargarBeca(becaIdInput);
              }}
              className="mt-4 flex flex-col gap-2 sm:flex-row sm:items-start"
            >
              <div className="flex-1">
                <label className={CLASE_ETIQUETA_BECA} htmlFor="historial-beca-id">
                  Identificador de la beca
                </label>
                <div className="relative mt-1">
                  <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                  <input
                    id="historial-beca-id"
                    type="text"
                    value={becaIdInput}
                    onChange={(event) => setBecaIdInput(event.target.value)}
                    placeholder="UUID de la beca"
                    className={`${CLASE_CAMPO_BECA} mt-0 pl-9 font-mono`}
                  />
                </div>
                {errorValidacionBeca && (
                  <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorValidacionBeca}</p>
                )}
              </div>
              <button
                type="submit"
                disabled={cargandoBeca}
                className={`${CLASE_BOTON_PRIMARIO} sm:mt-6`}
              >
                {cargandoBeca && <Loader2 className="h-4 w-4 animate-spin" />}
                Consultar historial
              </button>
            </form>

            {Boolean(errorBeca) && (
              <ProblemAlert
                error={errorBeca}
                onDismiss={() => setErrorBeca(null)}
                className="mt-4"
              />
            )}

            {beca && !cargandoBeca && (
              <div className="mt-5 space-y-4 border-t border-[#F1F5F9] pt-5">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="text-base font-bold text-[#0F172A]">
                        {beca.codigoBeca || `Beca ${truncarGuid(beca.becaId)}`}
                      </h3>
                      <Badge variant={varianteEstado(normalizarEstadoBeca(beca.estado))} dot>
                        {etiquetaCodigo(normalizarEstadoBeca(beca.estado))}
                      </Badge>
                    </div>
                    <p className="mt-1 font-mono text-[11px] text-[#64748B]">{beca.becaId}</p>
                  </div>
                  <Badge variant="neutral">
                    {eventosBeca.length} evento{eventosBeca.length === 1 ? "" : "s"}
                  </Badge>
                </div>

                <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                  <DatoResumenBeca label="Estudiante">
                    <span className="font-mono">{truncarGuid(beca.postulanteEstudianteId)}</span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Programa">
                    {beca.nombrePrograma ?? truncarGuid(beca.programaBecaId)}
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Periodo vigente">
                    <span className="font-mono">{truncarGuid(beca.periodoVigenteActualId)}</span>
                  </DatoResumenBeca>
                  <DatoResumenBeca label="Tipo de cierre">
                    {beca.tipoCierre ? etiquetaCodigo(normalizarTipoCierreBeca(beca.tipoCierre)) : "—"}
                  </DatoResumenBeca>
                </div>

                {eventosBeca.length === 0 ? (
                  <p className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                    La beca consultada no tiene eventos de historial registrados.
                  </p>
                ) : (
                  <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
                    <table className="min-w-full text-left text-xs">
                      <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                        <tr>
                          {COLUMNAS_HECHOS.map((column) => (
                            <th key={column} className="whitespace-nowrap px-4 py-2.5 font-bold">
                              {column}
                            </th>
                          ))}
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                        {eventosBeca.map(renderFilaEventoBeca)}
                      </tbody>
                    </table>
                  </div>
                )}
              </div>
            )}
          </section>
        </div>
      }
    >
      {esAdminHistorial
        ? elementosBecarios.map(renderFilaBecario)
        : elementosMiHistorial.map(renderFilaHechoAuditoria)}
    </BecaSectionShell>
  );
}
