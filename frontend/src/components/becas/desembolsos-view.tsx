"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { Loader2, Plus, Search, Trash2 } from "lucide-react";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";
import {
  BecaSectionShell,
  crearFiltrosDesdeConfig,
  type BecaKpiValor,
} from "@/components/becas/beca-section-shell";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoExitoBeca,
  AvisoPendienteContrato,
  AvisoRolBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFecha,
  formatearMonedaUsd,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
} from "@/lib/api/ms-becas/http";
import {
  actualizarDatosPagoBecario,
  confirmarDesembolso,
  consultarCalendariosDesembolso,
  consultarCuotasDesembolso,
  consultarDesembolsos,
  programarCalendarioDesembolso,
  registrarEjecucionDesembolso,
  registrarIncidenciaDesembolso,
  reintentarDesembolso,
  resolverIncidenciaDesembolso,
} from "@/lib/api/ms-becas/desembolsos.service";
import type {
  CalendarioDesembolsoDto,
  DesembolsoDto,
  FrecuenciaDesembolso,
  DestinatarioPago,
  PaginaDesembolsosDto,
  ProgramarCalendarioRequest,
  TipoCuentaBancaria,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.desembolsos;

type AccionDesembolso =
  | "programar"
  | "datos-pago"
  | "ejecutar"
  | "incidencia"
  | "resolver"
  | "reintentar"
  | "confirmar";

interface CuotaFormulario {
  numeroCuota: string;
  fechaProgramada: string;
  monto: string;
}

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

function etiquetaAccion(accion: AccionDesembolso | null): string {
  switch (accion) {
    case "programar":
      return "Programar calendario de desembolso";
    case "datos-pago":
      return "Actualizar datos de pago";
    case "ejecutar":
      return "Registrar ejecución de cuota";
    case "incidencia":
      return "Registrar incidencia de desembolso";
    case "resolver":
      return "Resolver incidencia de desembolso";
    case "reintentar":
      return "Reintentar desembolso";
    case "confirmar":
      return "Confirmar desembolso";
    default:
      return "";
  }
}

function cuotaVacia(numero = 1): CuotaFormulario {
  return { numeroCuota: String(numero), fechaProgramada: "", monto: "" };
}

export function DesembolsosView() {
  const { puedeGestionarDesembolsos, cargandoSesion } = usePermisosBeca();

  // Listado transversal planificado
  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaDesembolsosDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  // Consulta real por beca
  const [becaIdInput, setBecaIdInput] = useState("");
  const [becaIdConsultada, setBecaIdConsultada] = useState<string | null>(null);
  const [calendarios, setCalendarios] = useState<CalendarioDesembolsoDto[] | null>(null);
  const [cargandoCalendarios, setCargandoCalendarios] = useState(false);
  const [errorCalendarios, setErrorCalendarios] = useState<unknown>(null);
  const [errorValidacionBeca, setErrorValidacionBeca] = useState<string | null>(null);

  const [calendarioSeleccionado, setCalendarioSeleccionado] =
    useState<CalendarioDesembolsoDto | null>(null);
  const [cuotas, setCuotas] = useState<DesembolsoDto[]>([]);
  const [cargandoCuotas, setCargandoCuotas] = useState(false);
  const [errorCuotas, setErrorCuotas] = useState<unknown>(null);

  const [incidenciasRegistradas, setIncidenciasRegistradas] = useState<Record<string, string>>({});

  // Modales
  const [accionModal, setAccionModal] = useState<AccionDesembolso | null>(null);
  const [cuotaSeleccionada, setCuotaSeleccionada] = useState<DesembolsoDto | null>(null);
  const [procesandoAccion, setProcesandoAccion] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Programar calendario
  const [programarBecaId, setProgramarBecaId] = useState("");
  const [periodoAcademicoId, setPeriodoAcademicoId] = useState("");
  const [frecuencia, setFrecuencia] = useState<FrecuenciaDesembolso>("MENSUAL");
  const [destinatario, setDestinatario] = useState<DestinatarioPago>("BECARIO");
  const [montoMaximoPeriodo, setMontoMaximoPeriodo] = useState("");
  const [fechaInicioCalendario, setFechaInicioCalendario] = useState("");
  const [fechaFinCalendario, setFechaFinCalendario] = useState("");
  const [cuotasFormulario, setCuotasFormulario] = useState<CuotaFormulario[]>([cuotaVacia()]);

  // Datos de pago
  const [pagoBecaId, setPagoBecaId] = useState("");
  const [nombreBanco, setNombreBanco] = useState("");
  const [codigoBanco, setCodigoBanco] = useState("");
  const [tipoCuenta, setTipoCuenta] = useState<TipoCuentaBancaria>("AHORRO");
  const [numeroCuenta, setNumeroCuenta] = useState("");
  const [documentoTitular, setDocumentoTitular] = useState("");
  const [codigoOtpPago, setCodigoOtpPago] = useState("");
  const [autorizacionOtpPago, setAutorizacionOtpPago] = useState("");

  // Ejecución
  const [montoEjecucion, setMontoEjecucion] = useState("");
  const [fechaEjecucion, setFechaEjecucion] = useState("");
  const [destinatarioEjecucion, setDestinatarioEjecucion] =
    useState<DestinatarioPago>("BECARIO");
  const [datosPagoBecarioId, setDatosPagoBecarioId] = useState("");
  const [cuentaDestinoCifrada, setCuentaDestinoCifrada] = useState("");
  const [referenciaBancaria, setReferenciaBancaria] = useState("");

  // Incidencia
  const [estadoIncidencia, setEstadoIncidencia] = useState<"FALLIDO" | "DEVUELTO">("FALLIDO");
  const [motivoIncidencia, setMotivoIncidencia] = useState("");
  const [observacionBanco, setObservacionBanco] = useState("");
  const [incidenciaIdManual, setIncidenciaIdManual] = useState("");

  // Confirmación
  const [codigoOtpConfirmacion, setCodigoOtpConfirmacion] = useState("");
  const [autorizacionOtpConfirmacion, setAutorizacionOtpConfirmacion] = useState("");

  const cargarLista = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarDesembolsos({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar desembolso"]),
        estado: idFiltro(filtrosAplicados["Estado"]),
        periodoAcademicoId: idFiltro(filtrosAplicados["Periodo académico"]),
      });
      setDatos(respuesta);
    } catch (err) {
      setDatos(null);
      setErrorLista(errorVisibleBeca(err));
    } finally {
      setCargandoLista(false);
    }
  }, [pagina, filtrosAplicados]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  const cargarCuotas = useCallback(async (calendarioId: string) => {
    setCargandoCuotas(true);
    setErrorCuotas(null);
    try {
      const respuesta = await consultarCuotasDesembolso(calendarioId);
      setCuotas(Array.isArray(respuesta) ? respuesta : []);
    } catch (err) {
      setCuotas([]);
      setErrorCuotas(errorVisibleBeca(err));
    } finally {
      setCargandoCuotas(false);
    }
  }, []);

  const cargarCalendarios = useCallback(
    async (id: string, mantenerMensaje = false) => {
      const limpio = id.trim();
      if (!esGuidValido(limpio)) {
        setErrorValidacionBeca("Ingresa un identificador de beca válido (UUID).");
        return;
      }

      setCargandoCalendarios(true);
      setErrorValidacionBeca(null);
      setErrorCalendarios(null);
      if (!mantenerMensaje) setMensajeExito(null);
      try {
        const respuesta = await consultarCalendariosDesembolso(limpio);
        const lista = Array.isArray(respuesta) ? respuesta : [];
        setBecaIdConsultada(limpio);
        setCalendarios(lista);
        setBecaIdInput(limpio);
        const primero = lista[0] ?? null;
        setCalendarioSeleccionado(primero);
        if (primero) {
          await cargarCuotas(primero.id);
        } else {
          setCuotas([]);
          setErrorCuotas(null);
        }
      } catch (err) {
        setCalendarios(null);
        setCalendarioSeleccionado(null);
        setCuotas([]);
        setErrorCalendarios(errorVisibleBeca(err));
      } finally {
        setCargandoCalendarios(false);
      }
    },
    [cargarCuotas],
  );

  async function seleccionarCalendario(calendario: CalendarioDesembolsoDto) {
    setCalendarioSeleccionado(calendario);
    await cargarCuotas(calendario.id);
  }

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const desembolsos = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Se habilitará con el listado de desembolsos" },
        { value: "—", footer: "Pagos confirmados" },
        { value: "—", footer: "Requieren revisión" },
        { value: "—", footer: "Estado presupuestario" },
      ];
    }

    const programados = desembolsos.filter((d) => d.estado === "PROGRAMADO").length;
    const ejecutados = desembolsos.filter((d) => d.estado === "PAGADO_CONFIRMADO").length;
    const conIncidencia = desembolsos.filter(
      (d) => d.estado === "FALLIDO" || d.estado === "DEVUELTO",
    ).length;

    return [
      { value: String(programados), footer: "Programados en la página visible" },
      { value: String(ejecutados), footer: "Confirmados en la página visible" },
      { value: String(conIncidencia), footer: "Fallidos o devueltos en la página" },
      { value: "—", footer: "Sin dato presupuestario en el contrato" },
    ];
  }, [datos, desembolsos]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  function abrirModal(accion: AccionDesembolso, cuota?: DesembolsoDto) {
    setAccionModal(accion);
    setCuotaSeleccionada(cuota ?? null);
    setErrorAccion(null);

    const becaActual = becaIdConsultada ?? (becaIdInput.trim() || "");
    setProgramarBecaId(becaActual);
    setPeriodoAcademicoId("");
    setFrecuencia("MENSUAL");
    setDestinatario("BECARIO");
    setMontoMaximoPeriodo("");
    setFechaInicioCalendario("");
    setFechaFinCalendario("");
    setCuotasFormulario([cuotaVacia()]);

    setPagoBecaId(becaActual);
    setNombreBanco("");
    setCodigoBanco("");
    setTipoCuenta("AHORRO");
    setNumeroCuenta("");
    setDocumentoTitular("");
    setCodigoOtpPago("");
    setAutorizacionOtpPago("");

    setMontoEjecucion(cuota ? String(cuota.montoProgramado) : "");
    setFechaEjecucion("");
    setDestinatarioEjecucion("BECARIO");
    setDatosPagoBecarioId("");
    setCuentaDestinoCifrada("");
    setReferenciaBancaria("");

    setEstadoIncidencia("FALLIDO");
    setMotivoIncidencia("");
    setObservacionBanco("");

    const clave = cuota && calendarioSeleccionado
      ? `${calendarioSeleccionado.id}:${cuota.numeroCuota}`
      : "";
    setIncidenciaIdManual((clave && incidenciasRegistradas[clave]) || "");

    setCodigoOtpConfirmacion("");
    setAutorizacionOtpConfirmacion("");
  }

  function actualizarCuota(indice: number, campo: keyof CuotaFormulario, valor: string) {
    setCuotasFormulario((prev) =>
      prev.map((cuota, i) => (i === indice ? { ...cuota, [campo]: valor } : cuota)),
    );
  }

  async function refrescarTrasOperacion(becaId?: string) {
    const objetivo = becaId ?? becaIdConsultada;
    if (objetivo) {
      await cargarCalendarios(objetivo, true);
    }
    if (!consultaPendiente) {
      void cargarLista();
    }
  }

  async function manejarAccion(event: FormEvent) {
    event.preventDefault();
    if (!accionModal) return;
    setErrorAccion(null);
    setProcesandoAccion(true);

    try {
      if (accionModal === "programar") {
        const becaId = programarBecaId.trim();
        const periodoId = periodoAcademicoId.trim();
        if (!esGuidValido(becaId)) {
          throw new Error("Ingresa un identificador de beca válido (UUID).");
        }
        if (!esGuidValido(periodoId)) {
          throw new Error("Ingresa un identificador de periodo académico válido (UUID).");
        }
        if (!fechaInicioCalendario || !fechaFinCalendario) {
          throw new Error("Indica las fechas de inicio y fin del calendario.");
        }
        if (fechaFinCalendario < fechaInicioCalendario) {
          throw new Error("La fecha de fin no puede ser anterior a la fecha de inicio.");
        }
        const montoMaximo = Number(montoMaximoPeriodo);
        if (!Number.isFinite(montoMaximo) || montoMaximo < 0) {
          throw new Error("El monto máximo aprobado debe ser un número mayor o igual a cero.");
        }
        if (cuotasFormulario.length === 0) {
          throw new Error("Agrega al menos una cuota al calendario.");
        }

        const vistos = new Set<number>();
        const cuotas = cuotasFormulario.map((cuota, indice) => {
          const numero = Number(cuota.numeroCuota);
          const monto = Number(cuota.monto);
          if (!Number.isInteger(numero) || numero <= 0) {
            throw new Error(`La cuota ${indice + 1} requiere un número entero mayor a cero.`);
          }
          if (vistos.has(numero)) {
            throw new Error(`El número de cuota ${numero} está repetido.`);
          }
          vistos.add(numero);
          if (!cuota.fechaProgramada) {
            throw new Error(`Indica la fecha programada de la cuota ${numero}.`);
          }
          if (!Number.isFinite(monto) || monto <= 0) {
            throw new Error(`El monto de la cuota ${numero} debe ser mayor a cero.`);
          }
          return { numeroCuota: numero, fechaProgramada: cuota.fechaProgramada, monto };
        });

        const payload: ProgramarCalendarioRequest = {
          periodoAcademicoId: periodoId,
          frecuencia,
          destinatario,
          montoMaximoAprobadoPeriodo: montoMaximo,
          fechaInicio: fechaInicioCalendario,
          fechaFin: fechaFinCalendario,
          cuotas,
        };
        const calendarioId = await programarCalendarioDesembolso(becaId, payload);
        setMensajeExito(
          `Calendario programado correctamente. Identificador: ${truncarGuid(calendarioId)}.`,
        );
        setAccionModal(null);
        await cargarCalendarios(becaId, true);
      } else if (accionModal === "datos-pago") {
        const becaId = pagoBecaId.trim();
        if (!esGuidValido(becaId)) {
          throw new Error("Ingresa un identificador de beca válido (UUID).");
        }
        const autorizacionOtpId = autorizacionOtpPago.trim();
        if (!esGuidValido(autorizacionOtpId)) {
          throw new Error("Ingresa un identificador de autorización OTP válido (UUID).");
        }
        if (
          !nombreBanco.trim() ||
          !codigoBanco.trim() ||
          !numeroCuenta.trim() ||
          !documentoTitular.trim() ||
          !codigoOtpPago.trim()
        ) {
          throw new Error("Completa todos los datos bancarios y el código OTP.");
        }

        const datosPagoId = await actualizarDatosPagoBecario(
          becaId,
          {
            nombreBanco: nombreBanco.trim(),
            codigoBanco: codigoBanco.trim(),
            tipoCuenta,
            numeroCuenta: numeroCuenta.trim(),
            documentoTitular: documentoTitular.trim(),
            codigoOtp: codigoOtpPago.trim(),
          },
          { autorizacionOtpId },
        );
        setMensajeExito(
          `Datos de pago actualizados. Identificador: ${truncarGuid(datosPagoId)}.`,
        );
        setAccionModal(null);
        await refrescarTrasOperacion(becaId);
      } else if (accionModal === "ejecutar") {
        if (!calendarioSeleccionado || !cuotaSeleccionada) {
          throw new Error("Selecciona una cuota del calendario para registrar su ejecución.");
        }
        const monto = Number(montoEjecucion);
        if (!Number.isFinite(monto) || monto <= 0) {
          throw new Error("El monto ejecutado debe ser mayor a cero.");
        }
        if (!fechaEjecucion) {
          throw new Error("Indica la fecha de ejecución.");
        }
        if (destinatarioEjecucion === "INSTITUCION" && !cuentaDestinoCifrada.trim()) {
          throw new Error("La cuenta destino cifrada es obligatoria para pagos a institución.");
        }
        if (!referenciaBancaria.trim()) {
          throw new Error("Ingresa la referencia bancaria.");
        }
        if (datosPagoBecarioId.trim() && !esGuidValido(datosPagoBecarioId.trim())) {
          throw new Error("El identificador de datos de pago debe ser un UUID válido.");
        }

        const resultado = await registrarEjecucionDesembolso(
          calendarioSeleccionado.id,
          cuotaSeleccionada.numeroCuota,
          {
            monto,
            fechaEjecucion,
            destinatario: destinatarioEjecucion,
            datosPagoBecarioId: datosPagoBecarioId.trim() || null,
            cuentaDestinoCifrada: cuentaDestinoCifrada.trim(),
            metodoPago: "TRANSFERENCIA_BANCARIA",
            referenciaBancaria: referenciaBancaria.trim(),
          },
        );
        setMensajeExito(
          `Ejecución registrada en la cuota ${resultado.numeroCuota}. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setAccionModal(null);
        await refrescarTrasOperacion();
      } else if (accionModal === "incidencia") {
        if (!calendarioSeleccionado || !cuotaSeleccionada) {
          throw new Error("Selecciona una cuota del calendario para registrar la incidencia.");
        }
        if (!motivoIncidencia.trim()) {
          throw new Error("Describe el motivo de la incidencia.");
        }
        if (!observacionBanco.trim()) {
          throw new Error("Ingresa la observación del banco.");
        }

        const incidenciaId = await registrarIncidenciaDesembolso(
          calendarioSeleccionado.id,
          cuotaSeleccionada.numeroCuota,
          {
            estado: estadoIncidencia,
            motivo: motivoIncidencia.trim(),
            observacionBanco: observacionBanco.trim(),
          },
        );
        const clave = `${calendarioSeleccionado.id}:${cuotaSeleccionada.numeroCuota}`;
        setIncidenciasRegistradas((prev) => ({ ...prev, [clave]: incidenciaId }));
        setMensajeExito(
          `Incidencia registrada en la cuota ${cuotaSeleccionada.numeroCuota}. Identificador: ${truncarGuid(incidenciaId)}.`,
        );
        setAccionModal(null);
        await refrescarTrasOperacion();
      } else if (accionModal === "resolver") {
        if (!calendarioSeleccionado || !cuotaSeleccionada) {
          throw new Error("Selecciona una cuota del calendario para resolver la incidencia.");
        }
        const incidenciaId = incidenciaIdManual.trim();
        if (!esGuidValido(incidenciaId)) {
          throw new Error("Ingresa un identificador de incidencia válido (UUID).");
        }

        const resultado = await resolverIncidenciaDesembolso(
          calendarioSeleccionado.id,
          cuotaSeleccionada.numeroCuota,
          incidenciaId,
        );
        const clave = `${calendarioSeleccionado.id}:${cuotaSeleccionada.numeroCuota}`;
        setIncidenciasRegistradas((prev) => {
          const copia = { ...prev };
          delete copia[clave];
          return copia;
        });
        setMensajeExito(
          `Incidencia resuelta en la cuota ${resultado.numeroCuota}. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setAccionModal(null);
        await refrescarTrasOperacion();
      } else if (accionModal === "reintentar") {
        if (!calendarioSeleccionado || !cuotaSeleccionada) {
          throw new Error("Selecciona una cuota del calendario para reintentar el desembolso.");
        }

        const resultado = await reintentarDesembolso(
          calendarioSeleccionado.id,
          cuotaSeleccionada.numeroCuota,
        );
        setMensajeExito(
          `Reintento registrado. Desembolso ${truncarGuid(resultado.id)} · Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setAccionModal(null);
        await refrescarTrasOperacion();
      } else if (accionModal === "confirmar") {
        if (!calendarioSeleccionado || !cuotaSeleccionada) {
          throw new Error("Selecciona una cuota del calendario para confirmar el desembolso.");
        }
        const codigoOtp = codigoOtpConfirmacion.trim();
        const autorizacionOtpId = autorizacionOtpConfirmacion.trim();
        if (!codigoOtp) {
          throw new Error("Ingresa el código OTP de confirmación.");
        }
        if (!esGuidValido(autorizacionOtpId)) {
          throw new Error("Ingresa un identificador de autorización OTP válido (UUID).");
        }

        const resultado = await confirmarDesembolso(
          calendarioSeleccionado.id,
          cuotaSeleccionada.numeroCuota,
          { codigoOtp },
          { autorizacionOtpId },
        );
        setMensajeExito(
          `Cuota ${resultado.numeroCuota} confirmada. Estado: ${etiquetaCodigo(resultado.estado)}.`,
        );
        setAccionModal(null);
        await refrescarTrasOperacion();
      }
    } catch (err) {
      setErrorAccion(errorVisibleBeca(err));
    } finally {
      setProcesandoAccion(false);
    }
  }

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar el listado de desembolsos"
            : "Listado general de desembolsos pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Puedes consultar los calendarios de una beca por identificador cuando el servicio esté disponible."
            : "El servicio aún no expone el listado transversal de desembolsos. Mientras tanto, consulta los calendarios y cuotas de una beca por identificador."
        }
        onReintentar={() => void cargarLista()}
        reintentando={cargandoLista}
      />
    ) : (
      <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
    )
  ) : undefined;

  const claveIncidencia =
    calendarioSeleccionado && cuotaSeleccionada
      ? `${calendarioSeleccionado.id}:${cuotaSeleccionada.numeroCuota}`
      : "";

  const totalCuotasFormulario = cuotasFormulario.reduce(
    (total, cuota) => total + (Number(cuota.monto) || 0),
    0,
  );

  return (
    <>
      <BecaSectionShell
        config={config}
        kpis={kpis}
        estado={
          cargandoLista
            ? { label: "Consultando desembolsos...", variant: "neutral" }
            : datos
              ? { label: "Listado conectado", variant: "success" }
              : consultaPendiente
                ? { label: "Listado pendiente", variant: "warning" }
                : errorLista
                  ? { label: "Error de consulta", variant: "danger" }
                  : { label: config.status, variant: config.statusVariant }
        }
        filtros={crearFiltrosDesdeConfig(config, filtros, (label, valor) =>
          setFiltros((prev) => ({ ...prev, [label]: valor })),
        )}
        onAplicarFiltros={manejarAplicarFiltros}
        aplicandoFiltros={cargandoLista}
        onAccionPrimaria={() => abrirModal("programar")}
        accionPrimariaDeshabilitada={!puedeGestionarDesembolsos}
        accionPrimariaTitulo={
          puedeGestionarDesembolsos
            ? "Programar un calendario de desembolso por beca"
            : !cargandoSesion
              ? "Requiere rol de administración financiera o coordinación"
              : undefined
        }
        accionesExtra={[
          {
            label: "Datos de pago",
            onClick: () => abrirModal("datos-pago"),
            disabled: !puedeGestionarDesembolsos,
            title: puedeGestionarDesembolsos
              ? "Actualizar datos bancarios con OTP"
              : "Requiere rol de administración financiera o coordinación",
          },
        ]}
        avisoSuperior={
          <>
            {mensajeExito && (
              <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
            )}
            {!cargandoSesion && !puedeGestionarDesembolsos && (
              <AvisoRolBeca mensaje="La consulta de calendarios y las operaciones de desembolso requieren rol de administración financiera o coordinación con segundo factor activo." />
            )}
          </>
        }
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={desembolsos.length > 0}
        mostrarEstadoVacio={!errorLista}
        paginacion={
          datos && desembolsos.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "desembolsos",
              }
            : undefined
        }
        descripcionTabla="Listado transversal de desembolsos y calendarios por beca"
        despuesTabla={
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
            <div className="flex flex-col justify-between gap-2 sm:flex-row sm:items-start">
              <div>
                <h2 className="font-display text-lg font-semibold text-[#0F172A]">
                  Calendarios y cuotas por beca
                </h2>
                <p className="mt-0.5 text-xs text-[#64748B]">
                  Ingresa el identificador de la beca para consultar sus calendarios, registrar
                  ejecuciones, incidencias y confirmaciones.
                </p>
              </div>
              <Badge variant="neutral">Consulta directa</Badge>
            </div>

            <form
              onSubmit={(event) => {
                event.preventDefault();
                void cargarCalendarios(becaIdInput);
              }}
              className="mt-4 flex flex-col gap-2 sm:flex-row sm:items-start"
            >
              <div className="flex-1">
                <label className={CLASE_ETIQUETA_BECA} htmlFor="desembolso-beca-id">
                  Identificador de la beca
                </label>
                <div className="relative mt-1">
                  <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
                  <input
                    id="desembolso-beca-id"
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
                disabled={cargandoCalendarios}
                className={`${CLASE_BOTON_PRIMARIO} sm:mt-6`}
              >
                {cargandoCalendarios && <Loader2 className="h-4 w-4 animate-spin" />}
                Consultar calendarios
              </button>
            </form>

            {Boolean(errorCalendarios) && (
              <ProblemAlert
                error={errorCalendarios}
                onDismiss={() => setErrorCalendarios(null)}
                className="mt-4"
              />
            )}

            {calendarios && calendarios.length === 0 && (
              <p className="mt-4 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#64748B]">
                La beca consultada no tiene calendarios de desembolso registrados.
              </p>
            )}

            {calendarios && calendarios.length > 0 && (
              <div className="mt-5 space-y-4 border-t border-[#F1F5F9] pt-5">
                <div className="flex flex-wrap gap-2">
                  {calendarios.map((calendario) => {
                    const activo = calendarioSeleccionado?.id === calendario.id;
                    return (
                      <button
                        key={calendario.id}
                        type="button"
                        onClick={() => void seleccionarCalendario(calendario)}
                        className={`rounded-lg border px-3 py-2 text-left text-xs transition-colors ${
                          activo
                            ? "border-[#F97316] bg-[#FFF7ED]"
                            : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <span className="block font-semibold text-[#0F172A]">
                          {truncarGuid(calendario.id)}
                        </span>
                        <span className="mt-0.5 block text-[#64748B]">
                          {etiquetaCodigo(calendario.estado)} · {calendario.numeroCuotas} cuotas
                        </span>
                      </button>
                    );
                  })}
                </div>

                {calendarioSeleccionado && (
                  <div className="space-y-4">
                    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
                      <DatoResumenBeca label="Calendario">
                        <span className="font-mono">
                          {truncarGuid(calendarioSeleccionado.id)}
                        </span>
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Periodo académico">
                        <span className="font-mono">
                          {truncarGuid(calendarioSeleccionado.periodoAcademicoId)}
                        </span>
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Frecuencia y destinatario">
                        {etiquetaCodigo(calendarioSeleccionado.frecuencia)} ·{" "}
                        {etiquetaCodigo(calendarioSeleccionado.destinatario)}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Monto aprobado del periodo">
                        {formatearMonedaUsd(calendarioSeleccionado.montoMaximoAprobadoPeriodo)}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Suma de cuotas programadas">
                        {formatearMonedaUsd(calendarioSeleccionado.sumaCuotasProgramadas)}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Número de cuotas">
                        {calendarioSeleccionado.numeroCuotas}
                      </DatoResumenBeca>
                      <DatoResumenBeca label="Estado del calendario">
                        <Badge variant={varianteEstado(calendarioSeleccionado.estado)} dot>
                          {etiquetaCodigo(calendarioSeleccionado.estado)}
                        </Badge>
                      </DatoResumenBeca>
                    </div>

                    {Boolean(errorCuotas) && (
                      <ProblemAlert
                        error={errorCuotas}
                        onDismiss={() => setErrorCuotas(null)}
                      />
                    )}

                    {cargandoCuotas ? (
                      <div className="flex items-center gap-2 text-xs text-[#64748B]">
                        <Loader2 className="h-4 w-4 animate-spin text-[#F97316]" />
                        Consultando cuotas...
                      </div>
                    ) : cuotas.length === 0 ? (
                      <p className="text-xs text-[#64748B]">
                        El calendario no tiene cuotas para mostrar.
                      </p>
                    ) : (
                      <div className="overflow-x-auto rounded-lg border border-[#E2E8F0]">
                        <table className="min-w-full text-left text-xs">
                          <thead className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] uppercase tracking-wide text-[#64748B]">
                            <tr>
                              <th className="px-3 py-2.5 font-bold">Cuota</th>
                              <th className="px-3 py-2.5 font-bold">Fecha programada</th>
                              <th className="px-3 py-2.5 font-bold">Monto programado</th>
                              <th className="px-3 py-2.5 font-bold">Monto ejecutado</th>
                              <th className="px-3 py-2.5 font-bold">Estado</th>
                              <th className="px-3 py-2.5 font-bold">Acciones</th>
                            </tr>
                          </thead>
                          <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">
                            {cuotas.map((cuota) => {
                              const clave = `${calendarioSeleccionado.id}:${cuota.numeroCuota}`;
                              const incidenciaConocida = incidenciasRegistradas[clave];
                              const puedeEjecutar = cuota.estado === "PROGRAMADO";
                              const puedeIncidencia =
                                cuota.estado === "PROGRAMADO" || cuota.estado === "EN_PROCESO";
                              const puedeResolver =
                                Boolean(incidenciaConocida) ||
                                cuota.estado === "FALLIDO" ||
                                cuota.estado === "DEVUELTO";
                              const puedeReintentar =
                                cuota.estado === "FALLIDO" || cuota.estado === "DEVUELTO";
                              const puedeConfirmar = cuota.estado === "EN_PROCESO";

                              return (
                                <tr key={cuota.id} className="hover:bg-[#F8FAFC]">
                                  <td className="whitespace-nowrap px-3 py-3 font-semibold text-[#0F172A]">
                                    #{cuota.numeroCuota}
                                  </td>
                                  <td className="whitespace-nowrap px-3 py-3">
                                    {formatearFecha(cuota.fechaProgramada)}
                                  </td>
                                  <td className="whitespace-nowrap px-3 py-3">
                                    {formatearMonedaUsd(cuota.montoProgramado)}
                                  </td>
                                  <td className="whitespace-nowrap px-3 py-3">
                                    {cuota.montoEjecutado !== null
                                      ? formatearMonedaUsd(cuota.montoEjecutado)
                                      : "—"}
                                  </td>
                                  <td className="whitespace-nowrap px-3 py-3">
                                    <Badge variant={varianteEstado(cuota.estado)} dot>
                                      {etiquetaCodigo(cuota.estado)}
                                    </Badge>
                                  </td>
                                  <td className="px-3 py-3">
                                    <div className="flex flex-wrap gap-1.5">
                                      {puedeEjecutar && (
                                        <button
                                          type="button"
                                          onClick={() => abrirModal("ejecutar", cuota)}
                                          disabled={!puedeGestionarDesembolsos}
                                          title="Registrar ejecución de la cuota"
                                          className={CLASE_BOTON_SECUNDARIO}
                                        >
                                          Ejecutar
                                        </button>
                                      )}
                                      {puedeIncidencia && (
                                        <button
                                          type="button"
                                          onClick={() => abrirModal("incidencia", cuota)}
                                          disabled={!puedeGestionarDesembolsos}
                                          title="Registrar fallo o devolución"
                                          className={CLASE_BOTON_SECUNDARIO}
                                        >
                                          Incidencia
                                        </button>
                                      )}
                                      {puedeResolver && (
                                        <button
                                          type="button"
                                          onClick={() => abrirModal("resolver", cuota)}
                                          disabled={!puedeGestionarDesembolsos}
                                          title="Resolver la incidencia registrada"
                                          className={CLASE_BOTON_SECUNDARIO}
                                        >
                                          Resolver
                                        </button>
                                      )}
                                      {puedeReintentar && (
                                        <button
                                          type="button"
                                          onClick={() => abrirModal("reintentar", cuota)}
                                          disabled={!puedeGestionarDesembolsos}
                                          title="Reintentar el desembolso"
                                          className={CLASE_BOTON_SECUNDARIO}
                                        >
                                          Reintentar
                                        </button>
                                      )}
                                      {puedeConfirmar && (
                                        <button
                                          type="button"
                                          onClick={() => abrirModal("confirmar", cuota)}
                                          disabled={!puedeGestionarDesembolsos}
                                          title="Confirmar el desembolso con OTP"
                                          className={CLASE_BOTON_SECUNDARIO}
                                        >
                                          Confirmar
                                        </button>
                                      )}
                                      {!puedeEjecutar &&
                                        !puedeIncidencia &&
                                        !puedeResolver &&
                                        !puedeReintentar &&
                                        !puedeConfirmar && (
                                          <span className="text-[#94A3B8]">Sin acciones</span>
                                        )}
                                    </div>
                                  </td>
                                </tr>
                              );
                            })}
                          </tbody>
                        </table>
                      </div>
                    )}
                  </div>
                )}
              </div>
            )}
          </section>
        }
      >
        {desembolsos.map((item) => (
          <tr key={item.id} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-semibold text-[#0F172A]">
                {item.codigoBeca ?? truncarGuid(item.becaId)}
              </div>
              {item.becaId && (
                <div className="font-mono text-[10px] text-[#64748B]">
                  {truncarGuid(item.becaId)}
                </div>
              )}
            </td>
            <td className="px-4 py-3">
              <div className="font-medium text-[#0F172A]">
                {item.nombrePrograma ?? "Programa sin nombre"}
              </div>
              {item.periodoAcademicoId && (
                <div className="font-mono text-[10px] text-[#64748B]">
                  {truncarGuid(item.periodoAcademicoId)}
                </div>
              )}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {formatearFecha(item.fechaProgramada)}
            </td>
            <td className="whitespace-nowrap px-4 py-3 font-medium text-[#0F172A]">
              {formatearMonedaUsd(item.montoEjecutado ?? item.montoProgramado)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">#{item.numeroCuota}</td>
            <td className="whitespace-nowrap px-4 py-3">
              <Badge variant={varianteEstado(item.estado)} dot>
                {etiquetaCodigo(item.estado)}
              </Badge>
            </td>
          </tr>
        ))}
      </BecaSectionShell>

      <Modal
        open={accionModal !== null}
        onClose={() => {
          if (!procesandoAccion) setAccionModal(null);
        }}
        title={etiquetaAccion(accionModal)}
        subtitle={
          cuotaSeleccionada
            ? `Cuota #${cuotaSeleccionada.numeroCuota} · ${etiquetaCodigo(cuotaSeleccionada.estado)}`
            : undefined
        }
        eyebrow="Gestión de desembolsos"
        maxWidthClass={accionModal === "programar" ? "max-w-3xl" : "max-w-xl"}
        footer={
          <>
            <button
              type="button"
              onClick={() => setAccionModal(null)}
              disabled={procesandoAccion}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-accion-desembolso"
              disabled={procesandoAccion}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesandoAccion && <Loader2 className="h-4 w-4 animate-spin" />}
              {accionModal === "programar"
                ? "Programar calendario"
                : accionModal === "datos-pago"
                  ? "Actualizar datos"
                  : accionModal === "ejecutar"
                    ? "Registrar ejecución"
                    : accionModal === "incidencia"
                      ? "Registrar incidencia"
                      : accionModal === "resolver"
                        ? "Resolver incidencia"
                        : accionModal === "reintentar"
                          ? "Reintentar desembolso"
                          : "Confirmar desembolso"}
            </button>
          </>
        }
      >
        <form
          id="form-accion-desembolso"
          onSubmit={(event) => void manejarAccion(event)}
          className="space-y-4"
        >
          {Boolean(errorAccion) && (
            <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />
          )}

          {accionModal === "programar" && (
            <>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-beca-id">
                    Beca <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="programar-beca-id"
                    type="text"
                    value={programarBecaId}
                    onChange={(event) => setProgramarBecaId(event.target.value)}
                    placeholder="UUID de la beca"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-periodo-id">
                    Periodo académico <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="programar-periodo-id"
                    type="text"
                    value={periodoAcademicoId}
                    onChange={(event) => setPeriodoAcademicoId(event.target.value)}
                    placeholder="UUID del periodo académico"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-frecuencia">
                    Frecuencia
                  </label>
                  <select
                    id="programar-frecuencia"
                    value={frecuencia}
                    onChange={(event) =>
                      setFrecuencia(event.target.value as FrecuenciaDesembolso)
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="MENSUAL">Mensual</option>
                    <option value="SEMESTRAL">Semestral</option>
                  </select>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-destinatario">
                    Destinatario
                  </label>
                  <select
                    id="programar-destinatario"
                    value={destinatario}
                    onChange={(event) =>
                      setDestinatario(event.target.value as DestinatarioPago)
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="BECARIO">Becario</option>
                    <option value="INSTITUCION">Institución</option>
                  </select>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-monto-maximo">
                    Monto máximo aprobado del periodo <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="programar-monto-maximo"
                    type="number"
                    min={0}
                    step="0.01"
                    value={montoMaximoPeriodo}
                    onChange={(event) => setMontoMaximoPeriodo(event.target.value)}
                    placeholder="0.00"
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div className="grid grid-cols-2 gap-3">
                  <div>
                    <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-inicio">
                      Inicio <span className="text-[#EF4444]">*</span>
                    </label>
                    <input
                      id="programar-inicio"
                      type="date"
                      value={fechaInicioCalendario}
                      onChange={(event) => setFechaInicioCalendario(event.target.value)}
                      className={CLASE_CAMPO_BECA}
                      required
                    />
                  </div>
                  <div>
                    <label className={CLASE_ETIQUETA_BECA} htmlFor="programar-fin">
                      Fin <span className="text-[#EF4444]">*</span>
                    </label>
                    <input
                      id="programar-fin"
                      type="date"
                      value={fechaFinCalendario}
                      onChange={(event) => setFechaFinCalendario(event.target.value)}
                      className={CLASE_CAMPO_BECA}
                      required
                    />
                  </div>
                </div>
              </div>

              <div className="rounded-lg border border-[#E2E8F0] p-3.5">
                <div className="flex items-center justify-between gap-2">
                  <div>
                    <p className="text-xs font-semibold text-[#0F172A]">Cuotas programadas</p>
                    <p className="mt-0.5 text-[11px] text-[#64748B]">
                      Suma de cuotas: {formatearMonedaUsd(totalCuotasFormulario)}
                    </p>
                  </div>
                  <button
                    type="button"
                    onClick={() =>
                      setCuotasFormulario((prev) => [
                        ...prev,
                        cuotaVacia(prev.length + 1),
                      ])
                    }
                    className={CLASE_BOTON_SECUNDARIO}
                  >
                    <Plus className="h-3.5 w-3.5" />
                    Agregar cuota
                  </button>
                </div>

                <div className="mt-3 space-y-2">
                  {cuotasFormulario.map((cuota, indice) => (
                    <div
                      key={indice}
                      className="grid gap-2 sm:grid-cols-[90px_1fr_1fr_auto] sm:items-end"
                    >
                      <div>
                        <label className="text-[11px] font-semibold text-[#475569]">Número</label>
                        <input
                          type="number"
                          min={1}
                          step={1}
                          value={cuota.numeroCuota}
                          onChange={(event) =>
                            actualizarCuota(indice, "numeroCuota", event.target.value)
                          }
                          className={CLASE_CAMPO_BECA}
                          required
                        />
                      </div>
                      <div>
                        <label className="text-[11px] font-semibold text-[#475569]">Fecha</label>
                        <input
                          type="date"
                          value={cuota.fechaProgramada}
                          onChange={(event) =>
                            actualizarCuota(indice, "fechaProgramada", event.target.value)
                          }
                          className={CLASE_CAMPO_BECA}
                          required
                        />
                      </div>
                      <div>
                        <label className="text-[11px] font-semibold text-[#475569]">Monto</label>
                        <input
                          type="number"
                          min={0.01}
                          step="0.01"
                          value={cuota.monto}
                          onChange={(event) =>
                            actualizarCuota(indice, "monto", event.target.value)
                          }
                          className={CLASE_CAMPO_BECA}
                          required
                        />
                      </div>
                      <button
                        type="button"
                        onClick={() =>
                          setCuotasFormulario((prev) => prev.filter((_, i) => i !== indice))
                        }
                        disabled={cuotasFormulario.length === 1}
                        title="Quitar cuota"
                        className="mb-0.5 inline-flex h-10 w-10 items-center justify-center rounded-lg border border-[#E2E8F0] text-[#64748B] hover:bg-[#FEF2F2] hover:text-[#DC2626] disabled:opacity-40"
                      >
                        <Trash2 className="h-4 w-4" />
                      </button>
                    </div>
                  ))}
                </div>
              </div>
            </>
          )}

          {accionModal === "datos-pago" && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-beca-id">
                  Beca <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="pago-beca-id"
                  type="text"
                  value={pagoBecaId}
                  onChange={(event) => setPagoBecaId(event.target.value)}
                  placeholder="UUID de la beca"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-banco-nombre">
                    Nombre del banco <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pago-banco-nombre"
                    type="text"
                    value={nombreBanco}
                    onChange={(event) => setNombreBanco(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-banco-codigo">
                    Código del banco <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pago-banco-codigo"
                    type="text"
                    value={codigoBanco}
                    onChange={(event) => setCodigoBanco(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-tipo-cuenta">
                    Tipo de cuenta
                  </label>
                  <select
                    id="pago-tipo-cuenta"
                    value={tipoCuenta}
                    onChange={(event) =>
                      setTipoCuenta(event.target.value as TipoCuentaBancaria)
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="AHORRO">Ahorro</option>
                    <option value="CORRIENTE">Corriente</option>
                  </select>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-numero-cuenta">
                    Número de cuenta <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pago-numero-cuenta"
                    type="text"
                    value={numeroCuenta}
                    onChange={(event) => setNumeroCuenta(event.target.value)}
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-documento-titular">
                    Documento del titular <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pago-documento-titular"
                    type="text"
                    value={documentoTitular}
                    onChange={(event) => setDocumentoTitular(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-otp">
                    Código OTP <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="pago-otp"
                    type="text"
                    value={codigoOtpPago}
                    onChange={(event) => setCodigoOtpPago(event.target.value)}
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                    required
                  />
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="pago-autorizacion-otp">
                  Autorización OTP <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="pago-autorizacion-otp"
                  type="text"
                  value={autorizacionOtpPago}
                  onChange={(event) => setAutorizacionOtpPago(event.target.value)}
                  placeholder="UUID de autorización OTP"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
                <p className="mt-1 text-[11px] text-[#64748B]">
                  Requiere rol de administración financiera o coordinación con segundo factor
                  activo.
                </p>
              </div>
            </>
          )}

          {accionModal === "ejecutar" && cuotaSeleccionada && (
            <>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-monto">
                    Monto ejecutado <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="ejecucion-monto"
                    type="number"
                    min={0.01}
                    step="0.01"
                    value={montoEjecucion}
                    onChange={(event) => setMontoEjecucion(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-fecha">
                    Fecha de ejecución <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="ejecucion-fecha"
                    type="date"
                    value={fechaEjecucion}
                    onChange={(event) => setFechaEjecucion(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-destinatario">
                    Destinatario
                  </label>
                  <select
                    id="ejecucion-destinatario"
                    value={destinatarioEjecucion}
                    onChange={(event) =>
                      setDestinatarioEjecucion(event.target.value as DestinatarioPago)
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="BECARIO">Becario</option>
                    <option value="INSTITUCION">Institución</option>
                  </select>
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-datos-pago">
                    Datos de pago del becario
                  </label>
                  <input
                    id="ejecucion-datos-pago"
                    type="text"
                    value={datosPagoBecarioId}
                    onChange={(event) => setDatosPagoBecarioId(event.target.value)}
                    placeholder="UUID opcional"
                    className={`${CLASE_CAMPO_BECA} font-mono`}
                  />
                </div>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-cuenta">
                  Cuenta destino cifrada{" "}
                  {destinatarioEjecucion === "INSTITUCION" && (
                    <span className="text-[#EF4444]">*</span>
                  )}
                </label>
                <input
                  id="ejecucion-cuenta"
                  type="text"
                  value={cuentaDestinoCifrada}
                  onChange={(event) => setCuentaDestinoCifrada(event.target.value)}
                  placeholder="Dato cifrado de la cuenta destino"
                  className={CLASE_CAMPO_BECA}
                />
              </div>
              <div className="grid gap-3 sm:grid-cols-2">
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-metodo">
                    Método de pago
                  </label>
                  <input
                    id="ejecucion-metodo"
                    type="text"
                    value="Transferencia bancaria"
                    readOnly
                    className={`${CLASE_CAMPO_BECA} bg-[#F8FAFC]`}
                  />
                </div>
                <div>
                  <label className={CLASE_ETIQUETA_BECA} htmlFor="ejecucion-referencia">
                    Referencia bancaria <span className="text-[#EF4444]">*</span>
                  </label>
                  <input
                    id="ejecucion-referencia"
                    type="text"
                    value={referenciaBancaria}
                    onChange={(event) => setReferenciaBancaria(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                    required
                  />
                </div>
              </div>
            </>
          )}

          {accionModal === "incidencia" && cuotaSeleccionada && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="incidencia-estado">
                  Estado de la cuota <span className="text-[#EF4444]">*</span>
                </label>
                <select
                  id="incidencia-estado"
                  value={estadoIncidencia}
                  onChange={(event) =>
                    setEstadoIncidencia(event.target.value as "FALLIDO" | "DEVUELTO")
                  }
                  className={CLASE_CAMPO_BECA}
                >
                  <option value="FALLIDO">Fallido</option>
                  <option value="DEVUELTO">Devuelto</option>
                </select>
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="incidencia-motivo">
                  Motivo <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="incidencia-motivo"
                  type="text"
                  value={motivoIncidencia}
                  onChange={(event) => setMotivoIncidencia(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="incidencia-observacion">
                  Observación del banco <span className="text-[#EF4444]">*</span>
                </label>
                <textarea
                  id="incidencia-observacion"
                  value={observacionBanco}
                  onChange={(event) => setObservacionBanco(event.target.value)}
                  className={CLASE_AREA_BECA}
                  required
                />
              </div>
            </>
          )}

          {accionModal === "resolver" && cuotaSeleccionada && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="resolver-incidencia-id">
                  Identificador de la incidencia <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="resolver-incidencia-id"
                  type="text"
                  value={incidenciaIdManual}
                  onChange={(event) => setIncidenciaIdManual(event.target.value)}
                  placeholder="UUID de la incidencia"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
                <p className="mt-1 text-[11px] text-[#64748B]">
                  {claveIncidencia && incidenciasRegistradas[claveIncidencia]
                    ? "Se completó el identificador de la incidencia registrada en esta sesión."
                    : "Si registraste la incidencia en esta sesión, el identificador se completa automáticamente."}
                </p>
              </div>
            </>
          )}

          {accionModal === "reintentar" && cuotaSeleccionada && (
            <p className="text-sm leading-6 text-[#475569]">
              Se generará un nuevo intento de desembolso para la cuota{" "}
              <strong>#{cuotaSeleccionada.numeroCuota}</strong> en estado{" "}
              <strong>{etiquetaCodigo(cuotaSeleccionada.estado)}</strong>. El servicio validará
              que la cuota admita reintento.
            </p>
          )}

          {accionModal === "confirmar" && cuotaSeleccionada && (
            <>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="confirmar-otp">
                  Código OTP <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="confirmar-otp"
                  type="text"
                  value={codigoOtpConfirmacion}
                  onChange={(event) => setCodigoOtpConfirmacion(event.target.value)}
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA} htmlFor="confirmar-autorizacion-otp">
                  Autorización OTP <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  id="confirmar-autorizacion-otp"
                  type="text"
                  value={autorizacionOtpConfirmacion}
                  onChange={(event) => setAutorizacionOtpConfirmacion(event.target.value)}
                  placeholder="UUID de autorización OTP"
                  className={`${CLASE_CAMPO_BECA} font-mono`}
                  required
                />
              </div>
              <p className="text-[11px] leading-relaxed text-[#64748B]">
                La confirmación requiere OTP y autorización vigentes. Si la confirmación financiera
                aún no está habilitada, el servicio informará que la operación no está disponible.
              </p>
            </>
          )}
        </form>
      </Modal>
    </>
  );
}
