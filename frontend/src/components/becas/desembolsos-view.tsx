"use client";

import { textoVisible } from "@/lib/presentacion";
import { codigoVisible, referenciaBecaPago } from "@/lib/api/ms-becas/presentacion-beca";
import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ClipboardEvent,
  type FormEvent,
  type KeyboardEvent,
} from "react";
import {
  AlertTriangle,
  CalendarClock,
  CheckCircle2,
  CreditCard,
  Eye,
  Hourglass,
  Landmark,
  Loader2,
  Plus,
  RefreshCw,
  RotateCcw,
  Search,
  ShieldCheck,
  Trash2,
  Wallet,
} from "lucide-react";
import { usePermisosBeca } from "@/components/becas/beca-session";
import { BecasSubnav } from "@/components/becas/becas-subnav";
import {
  AvisoExitoBeca,
  AvisoRolBeca,
  CLASE_AREA_BECA,
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { consultarBecas } from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  actualizarDatosPagoBecario,
  confirmarDesembolso,
  consultarDatosPagoBeca,
  consultarDesembolsos,
  programarCalendarioDesembolso,
  registrarEjecucionDesembolso,
  registrarIncidenciaDesembolso,
  reintentarDesembolso,
  resolverIncidenciaDesembolso,
} from "@/lib/api/ms-becas/desembolsos.service";
import { formatearFecha, formatearMonedaUsd } from "@/lib/api/ms-becas/formatters";
import type {
  BecaResumenDto,
  DatosPagoResumenDto,
  DesembolsoListadoDto,
  DestinatarioPago,
  FrecuenciaDesembolso,
  TipoCuentaBancaria,
} from "@/lib/api/ms-becas/types";
import {
  calcularHuellaConfirmacionDesembolso,
  calcularHuellaDatosPago,
  solicitarAutorizacionOtp,
} from "@/lib/api/ms-plt/otp.service";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  sanitizarCedulaIdentidad,
  sanitizarCodigoBanco,
  sanitizarCodigoOtp,
  sanitizarEnteroPositivo,
  sanitizarMontoDecimal,
  sanitizarNumeroCuentaBancaria,
  validarCedulaPostulante,
  validarCodigoBanco,
  validarCodigoOtp,
  validarJustificacion,
  validarMontoMayorACero,
  validarNombreBanco,
  validarNumeroCuentaBancaria,
  validarReferenciaBancaria,
} from "@/lib/validation/becas-form";

const TAMANO_PAGINA = 10;

type FiltroEstadoPill =
  | ""
  | "PROGRAMADO"
  | "EN_PROCESO"
  | "PAGADO_CONFIRMADO"
  | "FALLIDO"
  | "DEVUELTO";

const PILLS_ESTADO: ReadonlyArray<{ value: FiltroEstadoPill; label: string }> = [
  { value: "", label: "Todas" },
  { value: "PROGRAMADO", label: "Programadas" },
  { value: "EN_PROCESO", label: "En proceso" },
  { value: "PAGADO_CONFIRMADO", label: "Confirmadas" },
  { value: "FALLIDO", label: "Fallidas" },
  { value: "DEVUELTO", label: "Devueltas" },
];

interface CuotaFormulario {
  numeroCuota: string;
  fechaProgramada: string;
  monto: string;
}

function obtenerHoyLocalIso(): string {
  const ahora = new Date();
  return `${ahora.getFullYear()}-${String(ahora.getMonth() + 1).padStart(2, "0")}-${String(
    ahora.getDate(),
  ).padStart(2, "0")}`;
}

function sumarMesesIso(fechaIso: string, meses: number): string {
  const [anio, mes, dia] = fechaIso.split("-").map(Number);
  if (!anio || !mes || !dia) return fechaIso;
  const base = new Date(anio, mes - 1 + meses, dia);
  return `${base.getFullYear()}-${String(base.getMonth() + 1).padStart(2, "0")}-${String(
    base.getDate(),
  ).padStart(2, "0")}`;
}

function generarCuotasAutomaticas(
  cantidad: number,
  montoTotal: number,
  fechaInicio: string,
  frecuencia: FrecuenciaDesembolso,
): CuotaFormulario[] {
  const n = Math.max(1, Math.min(24, cantidad));
  const centavosTotales = Math.round(montoTotal * 100);
  const cuotaBase = Math.floor(centavosTotales / n);
  const resto = centavosTotales - cuotaBase * n;
  const pasoMeses = frecuencia === "SEMESTRAL" ? 6 : 1;

  return Array.from({ length: n }, (_, index) => {
    const centavos = index === n - 1 ? cuotaBase + resto : cuotaBase;
    return {
      numeroCuota: String(index + 1),
      fechaProgramada: fechaInicio ? sumarMesesIso(fechaInicio, index * pasoMeses) : "",
      monto: montoTotal > 0 ? (centavos / 100).toFixed(2) : "",
    };
  });
}

function OtpSeisDigitos({
  value,
  onChange,
  disabled,
}: {
  value: string;
  onChange: (next: string) => void;
  disabled?: boolean;
}) {
  const refs = useRef<Array<HTMLInputElement | null>>([]);
  const digitos = Array.from({ length: 6 }, (_, i) => value[i] ?? "");

  function actualizarDigito(indice: number, raw: string) {
    const limpio = raw.replace(/\D/g, "");
    if (!limpio) {
      const copia = [...digitos];
      copia[indice] = "";
      onChange(copia.join(""));
      return;
    }

    const copia = [...digitos];
    for (let k = 0; k < limpio.length && indice + k < 6; k += 1) {
      copia[indice + k] = limpio[k] ?? "";
    }
    onChange(copia.join(""));
    const siguiente = Math.min(5, indice + limpio.length);
    refs.current[siguiente]?.focus();
  }

  function manejarTecla(indice: number, event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === "Backspace" && !digitos[indice] && indice > 0) {
      refs.current[indice - 1]?.focus();
    } else if (event.key === "ArrowLeft" && indice > 0) {
      refs.current[indice - 1]?.focus();
    } else if (event.key === "ArrowRight" && indice < 5) {
      refs.current[indice + 1]?.focus();
    }
  }

  function manejarPegado(event: ClipboardEvent<HTMLInputElement>) {
    event.preventDefault();
    const pegado = sanitizarCodigoOtp(event.clipboardData.getData("text"));
    if (pegado) {
      onChange(pegado);
      refs.current[Math.min(5, pegado.length - 1)]?.focus();
    }
  }

  return (
    <div className="flex items-center justify-between gap-2">
      {digitos.map((digito, indice) => (
        <input
          key={indice}
          ref={(el) => {
            refs.current[indice] = el;
          }}
          type="text"
          inputMode="numeric"
          maxLength={6}
          disabled={disabled}
          value={digito}
          onChange={(event) => actualizarDigito(indice, event.target.value)}
          onKeyDown={(event) => manejarTecla(indice, event)}
          onPaste={manejarPegado}
          aria-label={`Dígito ${indice + 1} del código de verificación`}
          className="h-12 w-full rounded-lg border border-[#CBD5E1] bg-white text-center font-display text-lg font-bold text-[#0F172A] tabular-nums transition-colors focus:border-[#F97316] focus:outline-none disabled:bg-[#F1F5F9]"
        />
      ))}
    </div>
  );
}

export function DesembolsosView() {
  const { puedeGestionarDesembolsos, esDireccion, esAuditor, cargandoSesion } =
    usePermisosBeca();

  const hoyIso = useMemo(() => obtenerHoyLocalIso(), []);

  // Catálogos auxiliares (por nombre, cero UUIDs visibles)
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [becasActivas, setBecasActivas] = useState<BecaResumenDto[]>([]);

  // Listado y filtros
  const [pagina, setPagina] = useState(1);
  const [busqueda, setBusqueda] = useState("");
  const [programaFiltro, setProgramaFiltro] = useState("");
  const [periodoFiltro, setPeriodoFiltro] = useState("");
  const [estadoFiltro, setEstadoFiltro] = useState<FiltroEstadoPill>("");
  const [items, setItems] = useState<DesembolsoListadoDto[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [cargando, setCargando] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Drawer de confirmación OTP / detalle / incidencia
  const [cuotaDrawer, setCuotaDrawer] = useState<DesembolsoListadoDto | null>(null);
  const [modoDrawer, setModoDrawer] = useState<"confirmar" | "detalle" | "incidencia">("detalle");
  const [autorizacionOtpConfirm, setAutorizacionOtpConfirm] = useState<string | null>(null);
  const [codigoOtpConfirm, setCodigoOtpConfirm] = useState("");
  const [solicitandoOtpConfirm, setSolicitandoOtpConfirm] = useState(false);
  const [confirmandoPago, setConfirmandoPago] = useState(false);
  const [errorDrawer, setErrorDrawer] = useState<unknown>(null);
  const [estadoIncidenciaForm, setEstadoIncidenciaForm] = useState<"FALLIDO" | "DEVUELTO">("FALLIDO");
  const [motivoIncidencia, setMotivoIncidencia] = useState("");
  const [observacionBanco, setObservacionBanco] = useState("");
  const [tocadosIncidencia, setTocadosIncidencia] = useState<Record<string, boolean>>({});
  const [registrandoIncidencia, setRegistrandoIncidencia] = useState(false);

  // Modal de ejecución de cuota
  const [cuotaEjecucion, setCuotaEjecucion] = useState<DesembolsoListadoDto | null>(null);
  const [cuentasBecaEjecucion, setCuentasBecaEjecucion] = useState<DatosPagoResumenDto[]>([]);
  const [cargandoCuentasEjecucion, setCargandoCuentasEjecucion] = useState(false);
  const [datosPagoIdSeleccionado, setDatosPagoIdSeleccionado] = useState("");
  const [montoEjecucion, setMontoEjecucion] = useState("");
  const [fechaEjecucion, setFechaEjecucion] = useState(hoyIso);
  const [referenciaEjecucion, setReferenciaEjecucion] = useState("");
  const [tocadosEjecucion, setTocadosEjecucion] = useState<Record<string, boolean>>({});
  const [ejecutando, setEjecutando] = useState(false);
  const [errorEjecucion, setErrorEjecucion] = useState<unknown>(null);

  // Confirmación de resolver incidencia / reintentar
  const [accionConfirmarSimple, setAccionConfirmarSimple] = useState<{
    tipo: "resolver" | "reintentar";
    cuota: DesembolsoListadoDto;
  } | null>(null);
  const [procesandoSimple, setProcesandoSimple] = useState(false);
  const [errorSimple, setErrorSimple] = useState<unknown>(null);

  // Modal Programar calendario
  const [modalCalendarioAbierto, setModalCalendarioAbierto] = useState(false);
  const [becaCalendarioId, setBecaCalendarioId] = useState("");
  const [periodoCalendarioId, setPeriodoCalendarioId] = useState("");
  const [frecuenciaCalendario, setFrecuenciaCalendario] =
    useState<FrecuenciaDesembolso>("MENSUAL");
  const [destinatarioCalendario, setDestinatarioCalendario] =
    useState<DestinatarioPago>("BECARIO");
  const [montoMaxCalendario, setMontoMaxCalendario] = useState("");
  const [fechaInicioCalendario, setFechaInicioCalendario] = useState(hoyIso);
  const [fechaFinCalendario, setFechaFinCalendario] = useState(sumarMesesIso(hoyIso, 3));
  const [cantidadCuotasGen, setCantidadCuotasGen] = useState("3");
  const [cuotasCalendario, setCuotasCalendario] = useState<CuotaFormulario[]>(() =>
    generarCuotasAutomaticas(3, 0, hoyIso, "MENSUAL"),
  );
  const [programando, setProgramando] = useState(false);
  const [errorCalendario, setErrorCalendario] = useState<unknown>(null);

  // Modal Datos de pago (con OTP)
  const [modalDatosPagoAbierto, setModalDatosPagoAbierto] = useState(false);
  const [becaDatosPagoId, setBecaDatosPagoId] = useState("");
  const [cuentasActualesBeca, setCuentasActualesBeca] = useState<DatosPagoResumenDto[]>([]);
  const [cargandoCuentasModal, setCargandoCuentasModal] = useState(false);
  const [nombreBanco, setNombreBanco] = useState("");
  const [codigoBanco, setCodigoBanco] = useState("");
  const [tipoCuenta, setTipoCuenta] = useState<TipoCuentaBancaria>("CORRIENTE");
  const [numeroCuenta, setNumeroCuenta] = useState("");
  const [documentoTitular, setDocumentoTitular] = useState("");
  const [autorizacionOtpPago, setAutorizacionOtpPago] = useState<string | null>(null);
  const [codigoOtpPago, setCodigoOtpPago] = useState("");
  const [tocadosPago, setTocadosPago] = useState<Record<string, boolean>>({});
  const [solicitandoOtpPago, setSolicitandoOtpPago] = useState(false);
  const [guardandoPago, setGuardandoPago] = useState(false);
  const [errorDatosPago, setErrorDatosPago] = useState<unknown>(null);

  const cargarCatalogos = useCallback(async () => {
    const [progRes, perRes, becasRes] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
      consultarBecas({ estado: "ACTIVA", pagina: 1, tamanoPagina: 50 }),
    ]);

    if (progRes.status === "fulfilled") {
      setProgramas(progRes.value.items ?? []);
    }
    if (perRes.status === "fulfilled") {
      setPeriodos(perRes.value ?? []);
    }
    if (becasRes.status === "fulfilled") {
      setBecasActivas(becasRes.value.items ?? []);
    }
  }, []);

  useEffect(() => {
    void cargarCatalogos();
  }, [cargarCatalogos]);

  const cargarDesembolsos = useCallback(async () => {
    setCargando(true);
    setErrorLista(null);
    try {
      const res = await consultarDesembolsos({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busqueda.trim() || undefined,
        programaBecaId: programaFiltro || undefined,
        periodoAcademicoId: periodoFiltro || undefined,
        estado: estadoFiltro || undefined,
      });
      setItems(res.items ?? []);
      setTotalRegistros(res.totalRegistros ?? 0);
    } catch (err) {
      setItems([]);
      setTotalRegistros(0);
      setErrorLista(err);
    } finally {
      setCargando(false);
    }
  }, [pagina, busqueda, programaFiltro, periodoFiltro, estadoFiltro]);

  useEffect(() => {
    void cargarDesembolsos();
  }, [cargarDesembolsos]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [programas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [periodos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    items.forEach((i) => {
      mapa.set(i.becaId, referenciaBecaPago(i));
      mapa.set(i.id, `cuota ${i.numeroCuota}`);
    });
    becasActivas.forEach((b) => mapa.set(b.becaId, referenciaBecaPago(b)));
    return mapa;
  }, [programas, periodos, items, becasActivas]);

  const kpis = useMemo(() => {
    const pendientes = items.filter((i) => i.estado === "EN_PROCESO").length;
    const incidencias = items.filter(
      (i) => i.estado === "FALLIDO" || i.estado === "DEVUELTO",
    ).length;
    const confirmadoUsd = items
      .filter((i) => i.estado === "PAGADO_CONFIRMADO")
      .reduce((acc, i) => acc + (i.montoEjecutado ?? i.montoProgramado), 0);
    return { pendientes, incidencias, confirmadoUsd };
  }, [items]);

  // Validaciones en vivo: Ejecución
  const errorMontoEjecucion = validarMontoMayorACero(montoEjecucion, "El monto ejecutado");
  const errorReferenciaEjecucion = validarReferenciaBancaria(referenciaEjecucion);

  // Validaciones en vivo: Incidencia
  const errorMotivoIncidencia = validarJustificacion(motivoIncidencia, 10, "El motivo", 300);
  const errorObservacionBanco = validarJustificacion(
    observacionBanco,
    5,
    "La observación bancaria",
    500,
  );

  // Validaciones en vivo: Datos de pago
  const errorNombreBanco = validarNombreBanco(nombreBanco);
  const errorCodigoBanco = validarCodigoBanco(codigoBanco);
  const errorNumeroCuenta = validarNumeroCuentaBancaria(numeroCuenta);
  const errorDocumentoTitular = validarCedulaPostulante(documentoTitular);
  const errorOtpPago = validarCodigoOtp(codigoOtpPago);
  const errorOtpConfirm = validarCodigoOtp(codigoOtpConfirm);

  // ---------------------- Handlers de Drawer ----------------------
  function abrirDrawer(cuota: DesembolsoListadoDto, modo: "confirmar" | "detalle" | "incidencia") {
    setCuotaDrawer(cuota);
    setModoDrawer(modo);
    setErrorDrawer(null);
    setAutorizacionOtpConfirm(null);
    setCodigoOtpConfirm("");
    setEstadoIncidenciaForm("FALLIDO");
    setMotivoIncidencia("");
    setObservacionBanco("");
    setTocadosIncidencia({});
  }

  async function manejarSolicitarOtpConfirmacion() {
    if (!cuotaDrawer) return;
    setErrorDrawer(null);
    setSolicitandoOtpConfirm(true);
    try {
      const montoBase = cuotaDrawer.montoEjecutado ?? cuotaDrawer.montoProgramado;
      const referencia = cuotaDrawer.referenciaBancaria ?? "";
      if (!referencia) {
        throw new Error(
          "Esta cuota aún no tiene una referencia bancaria registrada. Registra la ejecución antes de confirmar.",
        );
      }
      const huellaPayload = await calcularHuellaConfirmacionDesembolso(
        cuotaDrawer.id,
        montoBase,
        referencia,
      );
      const respuesta = await solicitarAutorizacionOtp({
        operacion: "CONFIRMAR_DESEMBOLSO",
        recursoTipo: "DESEMBOLSO",
        recursoId: cuotaDrawer.id,
        huellaPayload,
      });
      setAutorizacionOtpConfirm(respuesta.autorizacionOtpId);
      setMensajeExito(
        "Enviamos un código de verificación de 6 dígitos a tu correo registrado para confirmar el desembolso.",
      );
    } catch (err) {
      setErrorDrawer(err);
    } finally {
      setSolicitandoOtpConfirm(false);
    }
  }

  async function manejarConfirmarDesembolso(event: FormEvent) {
    event.preventDefault();
    if (!cuotaDrawer) return;
    if (!autorizacionOtpConfirm) {
      setErrorDrawer(new Error("Primero solicita el código de verificación en dos pasos."));
      return;
    }
    if (errorOtpConfirm) {
      setErrorDrawer(new Error(errorOtpConfirm));
      return;
    }

    setConfirmandoPago(true);
    setErrorDrawer(null);
    try {
      await confirmarDesembolso(
        cuotaDrawer.calendarioId,
        cuotaDrawer.numeroCuota,
        { codigoOtp: codigoOtpConfirm.trim() },
        { autorizacionOtpId: autorizacionOtpConfirm },
      );
      setMensajeExito(
        `Desembolso confirmado correctamente (${referenciaBecaPago(cuotaDrawer)} · Cuota ${cuotaDrawer.numeroCuota}).`,
      );
      setCuotaDrawer(null);
      await cargarDesembolsos();
    } catch (err) {
      setErrorDrawer(err);
    } finally {
      setConfirmandoPago(false);
    }
  }

  async function manejarRegistrarIncidencia(event: FormEvent) {
    event.preventDefault();
    if (!cuotaDrawer) return;
    setTocadosIncidencia({ motivo: true, observacion: true });
    if (errorMotivoIncidencia || errorObservacionBanco) return;

    setRegistrandoIncidencia(true);
    setErrorDrawer(null);
    try {
      await registrarIncidenciaDesembolso(cuotaDrawer.calendarioId, cuotaDrawer.numeroCuota, {
        estado: estadoIncidenciaForm,
        motivo: motivoIncidencia.trim(),
        observacionBanco: observacionBanco.trim(),
      });
      setMensajeExito(
        `Incidencia bancaria registrada en ${referenciaBecaPago(cuotaDrawer)} · Cuota ${cuotaDrawer.numeroCuota}.`,
      );
      setCuotaDrawer(null);
      await cargarDesembolsos();
    } catch (err) {
      setErrorDrawer(err);
    } finally {
      setRegistrandoIncidencia(false);
    }
  }

  // ---------------------- Handlers de Ejecución ----------------------
  async function abrirModalEjecucion(cuota: DesembolsoListadoDto) {
    setCuotaEjecucion(cuota);
    setMontoEjecucion(cuota.montoProgramado.toFixed(2));
    setFechaEjecucion(hoyIso);
    setReferenciaEjecucion("");
    setTocadosEjecucion({});
    setErrorEjecucion(null);
    setDatosPagoIdSeleccionado("");
    setCuentasBecaEjecucion([]);

    if (cuota.destinatario === "BECARIO") {
      setCargandoCuentasEjecucion(true);
      try {
        const cuentas = await consultarDatosPagoBeca(cuota.becaId);
        const activas = cuentas.filter((c) => c.estado === "ACTIVO");
        setCuentasBecaEjecucion(activas);
        if (activas[0]) {
          setDatosPagoIdSeleccionado(activas[0].datosPagoBecarioId);
        }
      } catch (err) {
        setErrorEjecucion(err);
      } finally {
        setCargandoCuentasEjecucion(false);
      }
    }
  }

  async function manejarRegistrarEjecucion(event: FormEvent) {
    event.preventDefault();
    if (!cuotaEjecucion) return;
    setTocadosEjecucion({ monto: true, referencia: true, cuenta: true });
    if (errorMontoEjecucion || errorReferenciaEjecucion) return;
    if (cuotaEjecucion.destinatario === "BECARIO" && !datosPagoIdSeleccionado) {
      setErrorEjecucion(
        new Error("Selecciona una cuenta bancaria activa del becario o regístrala primero."),
      );
      return;
    }

    setEjecutando(true);
    setErrorEjecucion(null);
    try {
      await registrarEjecucionDesembolso(
        cuotaEjecucion.calendarioId,
        cuotaEjecucion.numeroCuota,
        {
          monto: Number(montoEjecucion),
          fechaEjecucion,
          destinatario:
            cuotaEjecucion.destinatario === "INSTITUCION" ? "INSTITUCION" : "BECARIO",
          datosPagoBecarioId:
            cuotaEjecucion.destinatario === "BECARIO" ? datosPagoIdSeleccionado : null,
          cuentaDestinoCifrada: "",
          metodoPago: "TRANSFERENCIA_BANCARIA",
          referenciaBancaria: referenciaEjecucion.trim(),
        },
      );
      setMensajeExito(
        `Ejecución registrada para ${referenciaBecaPago(cuotaEjecucion)} · Cuota ${cuotaEjecucion.numeroCuota}. Ahora puedes confirmar el pago.`,
      );
      setCuotaEjecucion(null);
      await cargarDesembolsos();
    } catch (err) {
      setErrorEjecucion(err);
    } finally {
      setEjecutando(false);
    }
  }

  // ---------------------- Handlers Resolver / Reintentar ----------------------
  async function ejecutarAccionSimple() {
    if (!accionConfirmarSimple) return;
    const { tipo, cuota } = accionConfirmarSimple;
    setProcesandoSimple(true);
    setErrorSimple(null);
    try {
      if (tipo === "resolver") {
        if (!cuota.incidenciaAbiertaId) {
          throw new Error("No se encontró una incidencia abierta para esta cuota.");
        }
        await resolverIncidenciaDesembolso(
          cuota.calendarioId,
          cuota.numeroCuota,
          cuota.incidenciaAbiertaId,
        );
        setMensajeExito(
          `Incidencia resuelta en ${referenciaBecaPago(cuota)} · Cuota ${cuota.numeroCuota}. Ya puedes reintentar el pago.`,
        );
      } else {
        await reintentarDesembolso(cuota.calendarioId, cuota.numeroCuota);
        setMensajeExito(
          `Reintento creado para ${referenciaBecaPago(cuota)} · Cuota ${cuota.numeroCuota}.`,
        );
      }
      setAccionConfirmarSimple(null);
      await cargarDesembolsos();
    } catch (err) {
      setErrorSimple(err);
    } finally {
      setProcesandoSimple(false);
    }
  }

  // ---------------------- Handlers Programar Calendario ----------------------
  function abrirModalCalendario() {
    setErrorCalendario(null);
    const primeraHabilitada = becasActivas.find((b) => b.habilitadaParaDesembolso);
    setBecaCalendarioId(primeraHabilitada?.becaId ?? "");
    const periodoDefecto =
      primeraHabilitada?.periodoVigenteActualId ??
      periodos.find((p) => p.esActual)?.id ??
      periodos[0]?.id ??
      "";
    setPeriodoCalendarioId(periodoDefecto);
    const montoInicial = primeraHabilitada?.montoComprometidoPeriodoActual ?? 0;
    setMontoMaxCalendario(montoInicial > 0 ? montoInicial.toFixed(2) : "");
    setFrecuenciaCalendario("MENSUAL");
    setDestinatarioCalendario("BECARIO");
    setFechaInicioCalendario(hoyIso);
    setFechaFinCalendario(sumarMesesIso(hoyIso, 3));
    setCantidadCuotasGen("3");
    setCuotasCalendario(generarCuotasAutomaticas(3, montoInicial, hoyIso, "MENSUAL"));
    setModalCalendarioAbierto(true);
  }

  function aplicarGeneradorCuotas() {
    const cantidad = Number.parseInt(cantidadCuotasGen, 10) || 1;
    const monto = Number.parseFloat(montoMaxCalendario) || 0;
    const nuevas = generarCuotasAutomaticas(
      cantidad,
      monto,
      fechaInicioCalendario,
      frecuenciaCalendario,
    );
    setCuotasCalendario(nuevas);
    const ultimaFecha = nuevas[nuevas.length - 1]?.fechaProgramada;
    if (ultimaFecha && ultimaFecha > fechaFinCalendario) {
      setFechaFinCalendario(ultimaFecha);
    }
  }

  async function manejarProgramarCalendario(event: FormEvent) {
    event.preventDefault();
    setErrorCalendario(null);
    try {
      if (!becaCalendarioId) {
        throw new Error("Selecciona una beca activa habilitada para desembolso.");
      }
      if (!periodoCalendarioId) {
        throw new Error("Selecciona el periodo académico del calendario.");
      }
      const montoMax = Number.parseFloat(montoMaxCalendario);
      if (!Number.isFinite(montoMax) || montoMax <= 0) {
        throw new Error("Ingresa un monto máximo aprobado mayor a 0.00 USD.");
      }
      if (!fechaInicioCalendario || !fechaFinCalendario) {
        throw new Error("Indica las fechas de inicio y fin del calendario.");
      }
      if (fechaFinCalendario < fechaInicioCalendario) {
        throw new Error("La fecha de fin no puede ser anterior a la fecha de inicio.");
      }
      if (cuotasCalendario.length === 0) {
        throw new Error("Agrega al menos una cuota al calendario.");
      }

      const cuotasParsed = cuotasCalendario.map((c, idx) => {
        const monto = Number.parseFloat(c.monto);
        if (!Number.isFinite(monto) || monto <= 0) {
          throw new Error(`El monto de la cuota #${idx + 1} debe ser mayor a 0.00 USD.`);
        }
        if (!c.fechaProgramada) {
          throw new Error(`Selecciona la fecha programada de la cuota #${idx + 1}.`);
        }
        if (
          c.fechaProgramada < fechaInicioCalendario ||
          c.fechaProgramada > fechaFinCalendario
        ) {
          throw new Error(
            `La fecha de la cuota #${idx + 1} debe estar entre ${formatearFecha(
              fechaInicioCalendario,
            )} y ${formatearFecha(fechaFinCalendario)}.`,
          );
        }
        return {
          numeroCuota: idx + 1,
          fechaProgramada: c.fechaProgramada,
          monto,
        };
      });

      const sumaCuotas = cuotasParsed.reduce((acc, c) => acc + c.monto, 0);
      if (sumaCuotas > montoMax + 0.001) {
        throw new Error(
          `La suma de cuotas (${formatearMonedaUsd(sumaCuotas)}) supera el monto máximo aprobado (${formatearMonedaUsd(
            montoMax,
          )}).`,
        );
      }

      setProgramando(true);
      await programarCalendarioDesembolso(becaCalendarioId, {
        periodoAcademicoId: periodoCalendarioId,
        frecuencia: frecuenciaCalendario,
        destinatario: destinatarioCalendario,
        montoMaximoAprobadoPeriodo: montoMax,
        fechaInicio: fechaInicioCalendario,
        fechaFin: fechaFinCalendario,
        cuotas: cuotasParsed,
      });

      setMensajeExito("Calendario de desembolso programado correctamente.");
      setModalCalendarioAbierto(false);
      await cargarDesembolsos();
    } catch (err) {
      setErrorCalendario(err);
    } finally {
      setProgramando(false);
    }
  }

  // ---------------------- Handlers Datos de pago (OTP) ----------------------
  const cargarCuentasParaModal = useCallback(async (becaId: string) => {
    if (!becaId) {
      setCuentasActualesBeca([]);
      return;
    }
    setCargandoCuentasModal(true);
    try {
      const cuentas = await consultarDatosPagoBeca(becaId);
      setCuentasActualesBeca(cuentas);
    } catch {
      setCuentasActualesBeca([]);
    } finally {
      setCargandoCuentasModal(false);
    }
  }, []);

  function abrirModalDatosPago(becaIdInicial?: string) {
    const idInicial = becaIdInicial || becasActivas[0]?.becaId || "";
    setBecaDatosPagoId(idInicial);
    setNombreBanco("");
    setCodigoBanco("");
    setTipoCuenta("CORRIENTE");
    setNumeroCuenta("");
    setDocumentoTitular("");
    setAutorizacionOtpPago(null);
    setCodigoOtpPago("");
    setTocadosPago({});
    setErrorDatosPago(null);
    setModalDatosPagoAbierto(true);
    if (idInicial) {
      void cargarCuentasParaModal(idInicial);
    }
  }

  async function manejarSolicitarOtpDatosPago() {
    setTocadosPago({
      nombreBanco: true,
      codigoBanco: true,
      numeroCuenta: true,
      documentoTitular: true,
    });
    setErrorDatosPago(null);

    if (!becaDatosPagoId) {
      setErrorDatosPago(new Error("Selecciona la beca del estudiante."));
      return;
    }
    if (errorNombreBanco || errorCodigoBanco || errorNumeroCuenta || errorDocumentoTitular) {
      return;
    }

    setSolicitandoOtpPago(true);
    try {
      const huellaPayload = await calcularHuellaDatosPago(
        nombreBanco.trim(),
        codigoBanco.trim(),
        tipoCuenta,
        numeroCuenta.trim(),
        documentoTitular.trim().toUpperCase(),
      );
      const respuesta = await solicitarAutorizacionOtp({
        operacion: "MODIFICAR_DATOS_PAGO",
        recursoTipo: "BECA",
        recursoId: becaDatosPagoId,
        huellaPayload,
      });
      setAutorizacionOtpPago(respuesta.autorizacionOtpId);
      setMensajeExito(
        "Enviamos un código de verificación de 6 dígitos a tu correo para autorizar el cambio de cuenta bancaria.",
      );
    } catch (err) {
      setErrorDatosPago(err);
    } finally {
      setSolicitandoOtpPago(false);
    }
  }

  async function manejarGuardarDatosPago(event: FormEvent) {
    event.preventDefault();
    setTocadosPago({
      nombreBanco: true,
      codigoBanco: true,
      numeroCuenta: true,
      documentoTitular: true,
      otp: true,
    });
    setErrorDatosPago(null);

    if (!autorizacionOtpPago) {
      setErrorDatosPago(
        new Error("Primero solicita el código de verificación en dos pasos."),
      );
      return;
    }
    if (
      errorNombreBanco ||
      errorCodigoBanco ||
      errorNumeroCuenta ||
      errorDocumentoTitular ||
      errorOtpPago
    ) {
      return;
    }

    setGuardandoPago(true);
    try {
      await actualizarDatosPagoBecario(
        becaDatosPagoId,
        {
          nombreBanco: nombreBanco.trim(),
          codigoBanco: codigoBanco.trim(),
          tipoCuenta,
          numeroCuenta: numeroCuenta.trim(),
          documentoTitular: documentoTitular.trim().toUpperCase(),
          codigoOtp: codigoOtpPago.trim(),
        },
        { autorizacionOtpId: autorizacionOtpPago },
      );
      setMensajeExito("Datos de pago del becario actualizados correctamente.");
      setModalDatosPagoAbierto(false);
      if (cuotaEjecucion && cuotaEjecucion.becaId === becaDatosPagoId) {
        const cuentas = await consultarDatosPagoBeca(becaDatosPagoId);
        const activas = cuentas.filter((c) => c.estado === "ACTIVO");
        setCuentasBecaEjecucion(activas);
        if (activas[0]) setDatosPagoIdSeleccionado(activas[0].datosPagoBecarioId);
      }
      await cargarDesembolsos();
    } catch (err) {
      setErrorDatosPago(err);
    } finally {
      setGuardandoPago(false);
    }
  }

  const errorListaHumanizado = useMemo(
    () => (errorLista ? humanizarErrorServidor(errorLista, mapaNombresErrores) : null),
    [errorLista, mapaNombresErrores],
  );
  const errorDrawerHumanizado = useMemo(
    () => (errorDrawer ? humanizarErrorServidor(errorDrawer, mapaNombresErrores) : null),
    [errorDrawer, mapaNombresErrores],
  );
  const errorEjecucionHumanizado = useMemo(
    () => (errorEjecucion ? humanizarErrorServidor(errorEjecucion, mapaNombresErrores) : null),
    [errorEjecucion, mapaNombresErrores],
  );
  const errorCalendarioHumanizado = useMemo(
    () => (errorCalendario ? humanizarErrorServidor(errorCalendario, mapaNombresErrores) : null),
    [errorCalendario, mapaNombresErrores],
  );
  const errorDatosPagoHumanizado = useMemo(
    () => (errorDatosPago ? humanizarErrorServidor(errorDatosPago, mapaNombresErrores) : null),
    [errorDatosPago, mapaNombresErrores],
  );
  const errorSimpleHumanizado = useMemo(
    () => (errorSimple ? humanizarErrorServidor(errorSimple, mapaNombresErrores) : null),
    [errorSimple, mapaNombresErrores],
  );

  const becaCalendarioSeleccionada = useMemo(
    () => becasActivas.find((b) => b.becaId === becaCalendarioId) ?? null,
    [becasActivas, becaCalendarioId],
  );

  const sumaCuotasCalendario = useMemo(
    () =>
      cuotasCalendario.reduce((acc, c) => {
        const val = Number.parseFloat(c.monto);
        return acc + (Number.isFinite(val) ? val : 0);
      }, 0),
    [cuotasCalendario],
  );

  return (
    <div className="space-y-6">
      <BecasSubnav />

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Desembolsos de Becas
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Supervisa calendarios programados, registra ejecuciones de pago y atiende incidencias
            bancarias.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => void cargarDesembolsos()}
            disabled={cargando}
            className={CLASE_BOTON_SECUNDARIO}
          >
            <RefreshCw className={`h-3.5 w-3.5 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>

          {puedeGestionarDesembolsos && !cargandoSesion && (
            <>
              <button
                type="button"
                onClick={() => abrirModalDatosPago()}
                className={CLASE_BOTON_SECUNDARIO}
              >
                <CreditCard className="h-3.5 w-3.5" />
                Datos de pago
              </button>
              <button
                type="button"
                onClick={abrirModalCalendario}
                className={CLASE_BOTON_PRIMARIO}
              >
                <Plus className="h-4 w-4" />
                Programar calendario
              </button>
            </>
          )}
        </div>
      </section>

      {!cargandoSesion && !puedeGestionarDesembolsos && (
        <AvisoRolBeca
          mensaje={
            esDireccion || esAuditor
              ? "Estás viendo los desembolsos en modo de solo lectura. La programación, ejecución y confirmación de pagos corresponde a Administración Financiera y Coordinación."
              : "Tu cuenta no tiene permisos para ejecutar operaciones financieras sobre desembolsos."
          }
        />
      )}

      {mensajeExito && (
        <AvisoExitoBeca mensaje={mensajeExito} onCerrar={() => setMensajeExito(null)} />
      )}

      {/* KPIs */}
      <section className="grid grid-cols-1 gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <KpiCard
          label="Cuotas encontradas"
          value={String(totalRegistros)}
          accentColor="blue"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#EFF6FF] text-[#2563EB]">
              <CalendarClock className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Según los filtros actuales</span>}
        />
        <KpiCard
          label="Pendientes de confirmación"
          value={String(kpis.pendientes)}
          accentColor="amber"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FEF3C7] text-[#D97706]">
              <Hourglass className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">En proceso en esta página</span>}
        />
        <KpiCard
          label="Con incidencia bancaria"
          value={String(kpis.incidencias)}
          accentColor="orange"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#FEE2E2] text-[#DC2626]">
              <AlertTriangle className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Fallidas o devueltas en esta página</span>}
        />
        <KpiCard
          label="Confirmado en página"
          value={formatearMonedaUsd(kpis.confirmadoUsd)}
          accentColor="emerald"
          icon={
            <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-[#DCFCE7] text-[#15803D]">
              <Wallet className="h-4 w-4" />
            </span>
          }
          footer={<span className="text-[#64748B]">Cuotas pagadas confirmadas visibles</span>}
        />
      </section>

      {/* Filtros */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs">
        <div className="flex flex-col gap-3 lg:flex-row lg:items-center">
          <div className="relative flex-1">
            <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
            <input
              type="text"
              value={busqueda}
              onChange={(event) => {
                setBusqueda(event.target.value);
                setPagina(1);
              }}
              placeholder="Buscar por código de beca, cédula o referencia bancaria..."
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <select
            value={periodoFiltro}
            onChange={(event) => {
              setPeriodoFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por periodo académico"
          >
            <option value="">Todos los periodos</option>
            {periodos.map((p) => (
              <option key={p.id} value={p.id}>
                {p.codigo} · {p.nombre}
              </option>
            ))}
          </select>

          <select
            value={programaFiltro}
            onChange={(event) => {
              setProgramaFiltro(event.target.value);
              setPagina(1);
            }}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            aria-label="Filtrar por programa de beca"
          >
            <option value="">Todos los programas</option>
            {programas.map((p) => (
              <option key={p.id} value={p.id}>
                {p.nombre}
              </option>
            ))}
          </select>
        </div>

        <div className="mt-3 flex flex-wrap items-center gap-1.5">
          {PILLS_ESTADO.map((pill) => {
            const activo = estadoFiltro === pill.value;
            return (
              <button
                key={pill.label}
                type="button"
                onClick={() => {
                  setEstadoFiltro(pill.value);
                  setPagina(1);
                }}
                className={`h-8 rounded-full border px-3 text-xs font-semibold transition-colors ${
                  activo
                    ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                    : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                }`}
              >
                {pill.label}
              </button>
            );
          })}
        </div>
      </section>

      {Boolean(errorListaHumanizado) && (
        <ProblemAlert
          error={errorListaHumanizado}
          onDismiss={() => setErrorLista(null)}
          ocultarMetadatosTecnicos
        />
      )}

      {/* Tabla */}
      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        {cargando ? (
          <div className="space-y-3 p-5">
            {Array.from({ length: 5 }).map((_, idx) => (
              <Skeleton key={idx} className="h-14 w-full rounded-lg" />
            ))}
          </div>
        ) : items.length === 0 && !errorLista ? (
          <div className="p-6">
            <EmptyState
              icon={<Wallet className="h-5 w-5" />}
              title="No se encontraron cuotas de desembolso"
              description={
                busqueda || programaFiltro || periodoFiltro || estadoFiltro
                  ? "Ajusta los filtros de búsqueda, periodo, programa o estado para ver otras cuotas."
                  : "Aún no hay calendarios de desembolso programados dentro del alcance de tu cuenta."
              }
            />
          </div>
        ) : items.length > 0 ? (
          <>
            <div className="overflow-x-auto">
              <table className="w-full min-w-[920px] border-collapse text-left">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">Becario / Beca</th>
                    <th className="px-4 py-3">Programa y periodo</th>
                    <th className="px-4 py-3">Cuota y fecha</th>
                    <th className="px-4 py-3">Monto</th>
                    <th className="px-4 py-3">Destino</th>
                    <th className="px-4 py-3">Estado</th>
                    <th className="px-4 py-3 text-right">Acciones</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9] text-sm">
                  {items.map((cuota) => {
                    const montoVisible = cuota.montoEjecutado ?? cuota.montoProgramado;
                    const nombreProg =
                      cuota.nombrePrograma ||
                      mapaProgramas.get(cuota.programaBecaId) ||
                      "Programa de beca";
                    const nombrePeriodo =
                      mapaPeriodos.get(cuota.periodoAcademicoId) || "Periodo registrado";

                    return (
                      <tr
                        key={cuota.id}
                        className="transition-colors hover:bg-[#FFF7ED]/35"
                      >
                        <td className="px-4 py-3.5">
                          <div className="font-semibold text-[#0F172A]">
                            {referenciaBecaPago(cuota)}
                          </div>
                          {codigoVisible(cuota.codigoBeca) && (
                            <div className="text-xs text-[#64748B]">
                              {cuota.numeroDocumentoEstudiante || "Documento registrado"}
                            </div>
                          )}
                        </td>
                        <td className="px-4 py-3.5">
                          <div className="text-xs font-semibold text-[#0F172A]">
                            {nombreProg}
                          </div>
                          <div className="text-xs text-[#64748B]">{nombrePeriodo}</div>
                        </td>
                        <td className="px-4 py-3.5">
                          <div className="text-xs font-semibold text-[#0F172A] tabular-nums">
                            Cuota {cuota.numeroCuota} de {cuota.totalCuotasCalendario}
                          </div>
                          <div className="text-xs text-[#64748B]">
                            {formatearFecha(cuota.fechaProgramada)}
                          </div>
                        </td>
                        <td className="px-4 py-3.5 font-semibold text-[#0F172A] tabular-nums">
                          {formatearMonedaUsd(montoVisible)}
                        </td>
                        <td className="px-4 py-3.5 text-xs text-[#475569]">
                          <div className="font-medium text-[#0F172A]">
                            {etiquetaCodigo(cuota.destinatario)}
                          </div>
                          <div>
                            {cuota.nombreBanco
                              ? cuota.nombreBanco
                              : cuota.destinatario === "INSTITUCION"
                                ? "Cuenta institucional"
                                : "Por asignar"}
                          </div>
                        </td>
                        <td className="px-4 py-3.5">
                          <Badge variant={varianteEstado(cuota.estado)}>
                            {etiquetaCodigo(cuota.estado)}
                          </Badge>
                          {!cuota.esVigente && (
                            <span className="mt-1 block text-[11px] text-[#64748B]">
                              Histórica
                            </span>
                          )}
                        </td>
                        <td className="px-4 py-3.5 text-right">
                          <div className="flex items-center justify-end gap-1.5">
                            {puedeGestionarDesembolsos && cuota.esVigente && cuota.estado === "PROGRAMADO" && (
                              <button
                                type="button"
                                onClick={() => void abrirModalEjecucion(cuota)}
                                className="inline-flex h-8 items-center rounded-lg bg-[#F97316] px-3 text-xs font-semibold text-white hover:bg-[#EA580C]"
                              >
                                Registrar ejecución
                              </button>
                            )}

                            {puedeGestionarDesembolsos && cuota.esVigente && cuota.estado === "EN_PROCESO" && (
                              <button
                                type="button"
                                onClick={() => abrirDrawer(cuota, "confirmar")}
                                className="inline-flex h-8 items-center rounded-lg bg-[#F97316] px-3 text-xs font-semibold text-white hover:bg-[#EA580C]"
                              >
                                Confirmar pago
                              </button>
                            )}

                            {puedeGestionarDesembolsos &&
                              cuota.esVigente &&
                              (cuota.estado === "FALLIDO" || cuota.estado === "DEVUELTO") &&
                              (cuota.incidenciaAbiertaId ? (
                                <button
                                  type="button"
                                  onClick={() => {
                                    setErrorSimple(null);
                                    setAccionConfirmarSimple({ tipo: "resolver", cuota });
                                  }}
                                  className="inline-flex h-8 items-center rounded-lg bg-[#F97316] px-3 text-xs font-semibold text-white hover:bg-[#EA580C]"
                                >
                                  Resolver incidencia
                                </button>
                              ) : (
                                <button
                                  type="button"
                                  onClick={() => {
                                    setErrorSimple(null);
                                    setAccionConfirmarSimple({ tipo: "reintentar", cuota });
                                  }}
                                  className={CLASE_BOTON_SECUNDARIO}
                                >
                                  <RotateCcw className="h-3.5 w-3.5" />
                                  Reintentar pago
                                </button>
                              ))}

                            {(cuota.estado === "PAGADO_CONFIRMADO" ||
                              !puedeGestionarDesembolsos ||
                              !cuota.esVigente) && (
                              <button
                                type="button"
                                onClick={() => abrirDrawer(cuota, "detalle")}
                                className={CLASE_BOTON_SECUNDARIO}
                              >
                                <Eye className="h-3.5 w-3.5" />
                                {cuota.estado === "PAGADO_CONFIRMADO"
                                  ? "Ver comprobante"
                                  : "Ver detalle"}
                              </button>
                            )}
                          </div>
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>

            <Pagination
              pagina={pagina}
              tamanoPagina={TAMANO_PAGINA}
              totalRegistros={totalRegistros}
              onChangePagina={setPagina}
              etiquetaEntidad="cuotas"
            />
          </>
        ) : null}
      </section>

      {/* Drawer lateral: Confirmar desembolso OTP / Reportar incidencia / Detalle */}
      <Drawer
        open={Boolean(cuotaDrawer)}
        onClose={() => setCuotaDrawer(null)}
        eyebrow={
          cuotaDrawer
            ? `${codigoVisible(cuotaDrawer.codigoBeca) ? codigoVisible(cuotaDrawer.codigoBeca) + " · " : ""}Cuota ${cuotaDrawer.numeroCuota} de ${cuotaDrawer.totalCuotasCalendario}`
            : undefined
        }
        title={
          modoDrawer === "confirmar"
            ? "Confirmar desembolso"
            : modoDrawer === "incidencia"
              ? "Reportar incidencia bancaria"
              : "Detalle de desembolso"
        }
        subtitle={
          cuotaDrawer
            ? `${
                cuotaDrawer.nombrePrograma ||
                mapaProgramas.get(cuotaDrawer.programaBecaId) ||
                "Programa de beca"
              } · ${mapaPeriodos.get(cuotaDrawer.periodoAcademicoId) || ""}`
            : undefined
        }
        footer={
          cuotaDrawer && modoDrawer === "confirmar" ? (
            <div className="flex w-full items-center justify-between gap-2">
              <button
                type="button"
                onClick={() => {
                  setErrorDrawer(null);
                  setModoDrawer("incidencia");
                }}
                className={CLASE_BOTON_PELIGRO}
              >
                <AlertTriangle className="h-3.5 w-3.5" />
                Reportar incidencia
              </button>
              <button
                type="submit"
                form="form-confirmar-desembolso"
                disabled={confirmandoPago || !autorizacionOtpConfirm}
                className={CLASE_BOTON_PRIMARIO}
              >
                {confirmandoPago ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <CheckCircle2 className="h-4 w-4" />
                )}
                Confirmar desembolso
              </button>
            </div>
          ) : cuotaDrawer && modoDrawer === "incidencia" ? (
            <div className="flex w-full items-center justify-between gap-2">
              <button
                type="button"
                onClick={() => {
                  setErrorDrawer(null);
                  setModoDrawer("confirmar");
                }}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Volver
              </button>
              <button
                type="submit"
                form="form-incidencia-desembolso"
                disabled={registrandoIncidencia}
                className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-50"
              >
                {registrandoIncidencia ? (
                  <Loader2 className="h-4 w-4 animate-spin" />
                ) : (
                  <AlertTriangle className="h-4 w-4" />
                )}
                Registrar incidencia
              </button>
            </div>
          ) : (
            <button
              type="button"
              onClick={() => setCuotaDrawer(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cerrar
            </button>
          )
        }
      >
        {cuotaDrawer && (
          <div className="space-y-5">
            <div className="flex items-center justify-between gap-2">
              <Badge variant={varianteEstado(cuotaDrawer.estado)}>
                {etiquetaCodigo(cuotaDrawer.estado)}
              </Badge>
              {cuotaDrawer.fechaEjecucionEfectiva && (
                <span className="text-xs text-[#64748B]">
                  Ejecutado el {formatearFecha(cuotaDrawer.fechaEjecucionEfectiva)}
                </span>
              )}
            </div>

            {Boolean(errorDrawerHumanizado) && (
              <ProblemAlert
                error={errorDrawerHumanizado}
                onDismiss={() => setErrorDrawer(null)}
                ocultarMetadatosTecnicos
              />
            )}

            <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 space-y-3">
              <div className="flex items-center gap-3">
                <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-[#FFF7ED] text-[#EA580C]">
                  <Landmark className="h-5 w-5" />
                </span>
                <div>
                  <p className="text-sm font-semibold text-[#0F172A]">
                    {codigoVisible(cuotaDrawer.codigoBeca) || "Becario"}
                  </p>
                  <p className="text-xs text-[#64748B]">
                    Documento {cuotaDrawer.numeroDocumentoEstudiante || "registrado"}
                  </p>
                </div>
              </div>

              <div className="grid grid-cols-2 gap-3 border-t border-[#E2E8F0] pt-3 text-xs">
                <div>
                  <p className="text-[#64748B]">Monto del desembolso</p>
                  <p className="mt-0.5 text-sm font-bold text-[#0F172A] tabular-nums">
                    {formatearMonedaUsd(
                      cuotaDrawer.montoEjecutado ?? cuotaDrawer.montoProgramado,
                    )}
                  </p>
                </div>
                <div>
                  <p className="text-[#64748B]">Fecha programada</p>
                  <p className="mt-0.5 font-semibold text-[#0F172A]">
                    {formatearFecha(cuotaDrawer.fechaProgramada)}
                  </p>
                </div>
                <div>
                  <p className="text-[#64748B]">Destino</p>
                  <p className="mt-0.5 font-semibold text-[#0F172A]">
                    {etiquetaCodigo(cuotaDrawer.destinatario)}
                    {cuotaDrawer.nombreBanco ? ` · ${cuotaDrawer.nombreBanco}` : ""}
                  </p>
                </div>
                <div>
                  <p className="text-[#64748B]">Método</p>
                  <p className="mt-0.5 font-semibold text-[#0F172A]">
                    {cuotaDrawer.metodoPago
                      ? etiquetaCodigo(cuotaDrawer.metodoPago)
                      : "Transferencia bancaria"}
                  </p>
                </div>
              </div>

              {cuotaDrawer.referenciaBancaria && (
                <div className="border-t border-[#E2E8F0] pt-3 text-xs">
                  <p className="text-[#64748B]">Referencia bancaria</p>
                  <p className="mt-1 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 font-mono text-xs font-semibold text-[#0F172A]">
                    {textoVisible(cuotaDrawer.referenciaBancaria, "—")}
                  </p>
                </div>
              )}

              {cuotaDrawer.observacionIncidenciaBancaria && (
                <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] p-3 text-xs text-[#991B1B]">
                  <p className="font-semibold">Última observación bancaria</p>
                  <p className="mt-1">{textoVisible(cuotaDrawer.observacionIncidenciaBancaria, "—")}</p>
                </div>
              )}
            </div>

            {modoDrawer === "confirmar" && (
              <form
                id="form-confirmar-desembolso"
                onSubmit={(event) => void manejarConfirmarDesembolso(event)}
                className="space-y-4 rounded-xl border border-[#E2E8F0] bg-white p-4"
                noValidate
              >
                <div className="flex items-start gap-2.5">
                  <ShieldCheck className="mt-0.5 h-5 w-5 shrink-0 text-[#EA580C]" />
                  <div>
                    <h3 className="text-sm font-semibold text-[#0F172A]">
                      Código de verificación en dos pasos
                    </h3>
                    <p className="mt-0.5 text-xs leading-relaxed text-[#64748B]">
                      Solicita un código de un solo uso para autorizar la confirmación definitiva de
                      esta transferencia.
                    </p>
                  </div>
                </div>

                <button
                  type="button"
                  onClick={() => void manejarSolicitarOtpConfirmacion()}
                  disabled={solicitandoOtpConfirm}
                  className={CLASE_BOTON_SECUNDARIO}
                >
                  {solicitandoOtpConfirm && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                  {autorizacionOtpConfirm ? "Reenviar código" : "Solicitar código"}
                </button>

                <OtpSeisDigitos
                  value={codigoOtpConfirm}
                  onChange={setCodigoOtpConfirm}
                  disabled={!autorizacionOtpConfirm || confirmandoPago}
                />

                {autorizacionOtpConfirm && codigoOtpConfirm.length > 0 && errorOtpConfirm && (
                  <p className="text-xs font-medium text-[#DC2626]">{errorOtpConfirm}</p>
                )}
              </form>
            )}

            {modoDrawer === "incidencia" && (
              <form
                id="form-incidencia-desembolso"
                onSubmit={(event) => void manejarRegistrarIncidencia(event)}
                className="space-y-4"
                noValidate
              >
                <div>
                  <label className={CLASE_ETIQUETA_BECA}>Tipo de incidencia</label>
                  <select
                    value={estadoIncidenciaForm}
                    onChange={(event) =>
                      setEstadoIncidenciaForm(
                        event.target.value === "DEVUELTO" ? "DEVUELTO" : "FALLIDO",
                      )
                    }
                    className={CLASE_CAMPO_BECA}
                  >
                    <option value="FALLIDO">Transferencia fallida</option>
                    <option value="DEVUELTO">Transferencia devuelta</option>
                  </select>
                </div>

                <div>
                  <label className={CLASE_ETIQUETA_BECA}>
                    Motivo <span className="text-[#EF4444]">*</span>
                  </label>
                  <textarea
                    value={motivoIncidencia}
                    onChange={(event) => setMotivoIncidencia(event.target.value)}
                    onBlur={() => setTocadosIncidencia((prev) => ({ ...prev, motivo: true }))}
                    placeholder="Describe el motivo del fallo o devolución..."
                    className={CLASE_AREA_BECA}
                  />
                  {tocadosIncidencia.motivo && errorMotivoIncidencia && (
                    <p className="mt-1 text-xs font-medium text-[#DC2626]">
                      {errorMotivoIncidencia}
                    </p>
                  )}
                </div>

                <div>
                  <label className={CLASE_ETIQUETA_BECA}>
                    Observación bancaria <span className="text-[#EF4444]">*</span>
                  </label>
                  <textarea
                    value={observacionBanco}
                    onChange={(event) => setObservacionBanco(event.target.value)}
                    onBlur={() =>
                      setTocadosIncidencia((prev) => ({ ...prev, observacion: true }))
                    }
                    placeholder="Código o detalle reportado por la entidad bancaria..."
                    className={CLASE_AREA_BECA}
                  />
                  {tocadosIncidencia.observacion && errorObservacionBanco && (
                    <p className="mt-1 text-xs font-medium text-[#DC2626]">
                      {errorObservacionBanco}
                    </p>
                  )}
                </div>
              </form>
            )}
          </div>
        )}
      </Drawer>

      {/* Modal: Registrar ejecución de cuota */}
      <Modal
        open={Boolean(cuotaEjecucion)}
        onClose={() => setCuotaEjecucion(null)}
        title="Registrar ejecución de pago"
        subtitle={
          cuotaEjecucion
            ? `${referenciaBecaPago(cuotaEjecucion)} · Cuota ${cuotaEjecucion.numeroCuota} de ${cuotaEjecucion.totalCuotasCalendario}`
            : undefined
        }
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              onClick={() => setCuotaEjecucion(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-ejecucion-desembolso"
              disabled={ejecutando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {ejecutando && <Loader2 className="h-4 w-4 animate-spin" />}
              Registrar ejecución
            </button>
          </>
        }
      >
        {cuotaEjecucion && (
          <form
            id="form-ejecucion-desembolso"
            onSubmit={(event) => void manejarRegistrarEjecucion(event)}
            className="space-y-4"
            noValidate
          >
            {Boolean(errorEjecucionHumanizado) && (
              <ProblemAlert
                error={errorEjecucionHumanizado}
                onDismiss={() => setErrorEjecucion(null)}
                ocultarMetadatosTecnicos
              />
            )}

            <DatoResumenBeca label="Destino de la transferencia">
              <span className="font-semibold">
                {etiquetaCodigo(cuotaEjecucion.destinatario)}
              </span>
              {" · Monto programado: "}
              <span className="font-semibold tabular-nums">
                {formatearMonedaUsd(cuotaEjecucion.montoProgramado)}
              </span>
            </DatoResumenBeca>

            {cuotaEjecucion.destinatario === "BECARIO" && (
              <div>
                <div className="flex items-center justify-between">
                  <label className={CLASE_ETIQUETA_BECA}>
                    Cuenta bancaria activa del becario <span className="text-[#EF4444]">*</span>
                  </label>
                  <button
                    type="button"
                    onClick={() => abrirModalDatosPago(cuotaEjecucion.becaId)}
                    className="text-xs font-semibold text-[#EA580C] hover:underline"
                  >
                    + Actualizar cuenta
                  </button>
                </div>
                {cargandoCuentasEjecucion ? (
                  <Skeleton className="mt-1 h-10 w-full rounded-lg" />
                ) : cuentasBecaEjecucion.length === 0 ? (
                  <p className="mt-1 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-3 py-2 text-xs text-[#92400E]">
                    Esta beca no tiene datos de pago activos registrados. Usa{" "}
                    <strong>Actualizar cuenta</strong> antes de registrar la ejecución.
                  </p>
                ) : (
                  <select
                    value={datosPagoIdSeleccionado}
                    onChange={(event) => setDatosPagoIdSeleccionado(event.target.value)}
                    className={CLASE_CAMPO_BECA}
                  >
                    {cuentasBecaEjecucion.map((c) => (
                      <option key={c.datosPagoBecarioId} value={c.datosPagoBecarioId}>
                        {c.nombreBanco} ({c.codigoBanco}) · {etiquetaCodigo(c.tipoCuenta)} ·{" "}
                        {c.documentoTitular}
                      </option>
                    ))}
                  </select>
                )}
              </div>
            )}

            <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
              <div>
                <label className={CLASE_ETIQUETA_BECA}>
                  Monto ejecutado (USD) <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  type="text"
                  inputMode="decimal"
                  value={montoEjecucion}
                  onChange={(event) =>
                    setMontoEjecucion(sanitizarMontoDecimal(event.target.value))
                  }
                  onBlur={() => setTocadosEjecucion((prev) => ({ ...prev, monto: true }))}
                  className={CLASE_CAMPO_BECA}
                />
                {tocadosEjecucion.monto && errorMontoEjecucion && (
                  <p className="mt-1 text-xs font-medium text-[#DC2626]">
                    {errorMontoEjecucion}
                  </p>
                )}
              </div>
              <div>
                <label className={CLASE_ETIQUETA_BECA}>
                  Fecha de ejecución <span className="text-[#EF4444]">*</span>
                </label>
                <input
                  type="date"
                  value={fechaEjecucion}
                  onChange={(event) => setFechaEjecucion(event.target.value)}
                  className={CLASE_CAMPO_BECA}
                />
              </div>
            </div>

            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Referencia bancaria <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                value={referenciaEjecucion}
                onChange={(event) =>
                  setReferenciaEjecucion(
                    event.target.value.replace(/[^A-Za-z0-9-]/g, "").slice(0, 40),
                  )
                }
                onBlur={() => setTocadosEjecucion((prev) => ({ ...prev, referencia: true }))}
                placeholder="Ej. TRF-2027-0115-4821"
                className={CLASE_CAMPO_BECA}
              />
              {tocadosEjecucion.referencia && errorReferenciaEjecucion && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorReferenciaEjecucion}
                </p>
              )}
            </div>
          </form>
        )}
      </Modal>

      {/* Modal confirmar resolver incidencia o reintentar */}
      <Modal
        open={Boolean(accionConfirmarSimple)}
        onClose={() => setAccionConfirmarSimple(null)}
        title={
          accionConfirmarSimple?.tipo === "resolver"
            ? "Resolver incidencia bancaria"
            : "Reintentar desembolso"
        }
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setAccionConfirmarSimple(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void ejecutarAccionSimple()}
              disabled={procesandoSimple}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesandoSimple && <Loader2 className="h-4 w-4 animate-spin" />}
              {accionConfirmarSimple?.tipo === "resolver"
                ? "Confirmar resolución"
                : "Confirmar reintento"}
            </button>
          </>
        }
      >
        <div className="space-y-3 text-sm text-[#475569]">
          {Boolean(errorSimpleHumanizado) && (
            <ProblemAlert
              error={errorSimpleHumanizado}
              onDismiss={() => setErrorSimple(null)}
              ocultarMetadatosTecnicos
            />
          )}
          <p>
            {accionConfirmarSimple?.tipo === "resolver"
              ? `Se marcará como resuelta la incidencia abierta de ${referenciaBecaPago(accionConfirmarSimple.cuota)} (Cuota ${accionConfirmarSimple.cuota.numeroCuota}). Luego podrás generar el reintento del pago.`
              : `Se creará un nuevo intento vigente para la cuota ${accionConfirmarSimple?.cuota.numeroCuota} de ${accionConfirmarSimple ? referenciaBecaPago(accionConfirmarSimple.cuota) : "la beca"}.`}
          </p>
        </div>
      </Modal>

      {/* Modal Programar calendario */}
      <Modal
        open={modalCalendarioAbierto}
        onClose={() => setModalCalendarioAbierto(false)}
        title="Programar calendario de desembolso"
        subtitle="Define el cronograma de cuotas para una beca activa habilitada para desembolso."
        maxWidthClass="max-w-2xl"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalCalendarioAbierto(false)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-programar-calendario"
              disabled={programando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {programando && <Loader2 className="h-4 w-4 animate-spin" />}
              Programar calendario
            </button>
          </>
        }
      >
        <form
          id="form-programar-calendario"
          onSubmit={(event) => void manejarProgramarCalendario(event)}
          className="space-y-4"
          noValidate
        >
          {Boolean(errorCalendarioHumanizado) && (
            <ProblemAlert
              error={errorCalendarioHumanizado}
              onDismiss={() => setErrorCalendario(null)}
              ocultarMetadatosTecnicos
            />
          )}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Beca activa <span className="text-[#EF4444]">*</span>
              </label>
              <select
                value={becaCalendarioId}
                onChange={(event) => {
                  const id = event.target.value;
                  setBecaCalendarioId(id);
                  const encontrada = becasActivas.find((b) => b.becaId === id);
                  if (encontrada) {
                    setPeriodoCalendarioId(encontrada.periodoVigenteActualId);
                    if (encontrada.montoComprometidoPeriodoActual > 0) {
                      setMontoMaxCalendario(
                        encontrada.montoComprometidoPeriodoActual.toFixed(2),
                      );
                    }
                  }
                }}
                className={CLASE_CAMPO_BECA}
              >
                <option value="">Selecciona una beca...</option>
                {becasActivas.map((b) => (
                  <option
                    key={b.becaId}
                    value={b.becaId}
                    disabled={!b.habilitadaParaDesembolso}
                  >
                    {referenciaBecaPago(b)} · {b.nombrePrograma || "Programa"}
                    {!b.habilitadaParaDesembolso ? " (compromiso pendiente)" : ""}
                  </option>
                ))}
              </select>
              {becaCalendarioSeleccionada &&
                !becaCalendarioSeleccionada.habilitadaParaDesembolso && (
                  <p className="mt-1 text-xs text-[#B45309]">
                    Esta beca requiere aprobar su compromiso firmado antes de programar pagos.
                  </p>
                )}
            </div>

            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Periodo académico <span className="text-[#EF4444]">*</span>
              </label>
              <select
                value={periodoCalendarioId}
                onChange={(event) => setPeriodoCalendarioId(event.target.value)}
                className={CLASE_CAMPO_BECA}
              >
                <option value="">Selecciona un periodo...</option>
                {periodos.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.codigo} · {p.nombre}
                  </option>
                ))}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Frecuencia</label>
              <select
                value={frecuenciaCalendario}
                onChange={(event) =>
                  setFrecuenciaCalendario(
                    event.target.value === "SEMESTRAL" ? "SEMESTRAL" : "MENSUAL",
                  )
                }
                className={CLASE_CAMPO_BECA}
              >
                <option value="MENSUAL">Mensual</option>
                <option value="SEMESTRAL">Semestral</option>
              </select>
            </div>

            <div>
              <label className={CLASE_ETIQUETA_BECA}>Destinatario</label>
              <select
                value={destinatarioCalendario}
                onChange={(event) =>
                  setDestinatarioCalendario(
                    event.target.value === "INSTITUCION" ? "INSTITUCION" : "BECARIO",
                  )
                }
                className={CLASE_CAMPO_BECA}
              >
                <option value="BECARIO">Becario</option>
                <option value="INSTITUCION">Institución</option>
              </select>
            </div>

            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Monto máximo aprobado (USD) <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                inputMode="decimal"
                value={montoMaxCalendario}
                onChange={(event) =>
                  setMontoMaxCalendario(sanitizarMontoDecimal(event.target.value))
                }
                placeholder="1500.00"
                className={CLASE_CAMPO_BECA}
              />
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Fecha de inicio</label>
              <input
                type="date"
                value={fechaInicioCalendario}
                onChange={(event) => setFechaInicioCalendario(event.target.value)}
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Fecha de fin</label>
              <input
                type="date"
                min={fechaInicioCalendario}
                value={fechaFinCalendario}
                onChange={(event) => setFechaFinCalendario(event.target.value)}
                className={CLASE_CAMPO_BECA}
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Distribución rápida</label>
              <div className="mt-1 flex gap-2">
                <input
                  type="text"
                  inputMode="numeric"
                  value={cantidadCuotasGen}
                  onChange={(event) =>
                    setCantidadCuotasGen(sanitizarEnteroPositivo(event.target.value, 2))
                  }
                  className="h-10 w-16 rounded-lg border border-[#E2E8F0] px-2 text-center text-sm"
                  aria-label="Cantidad de cuotas"
                />
                <button
                  type="button"
                  onClick={aplicarGeneradorCuotas}
                  className="h-10 flex-1 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2 text-xs font-semibold text-[#EA580C] hover:bg-[#FFEDD5]"
                >
                  Generar cuotas
                </button>
              </div>
            </div>
          </div>

          <div className="space-y-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5">
            <div className="flex items-center justify-between">
              <span className="text-xs font-bold uppercase tracking-wider text-[#475569]">
                Cuotas ({cuotasCalendario.length})
              </span>
              <span
                className={`text-xs font-semibold tabular-nums ${
                  Number.parseFloat(montoMaxCalendario || "0") > 0 &&
                  sumaCuotasCalendario > Number.parseFloat(montoMaxCalendario || "0") + 0.001
                    ? "text-[#DC2626]"
                    : "text-[#15803D]"
                }`}
              >
                Suma: {formatearMonedaUsd(sumaCuotasCalendario)}
              </span>
            </div>

            {cuotasCalendario.map((cuota, idx) => (
              <div key={idx} className="flex items-center gap-2">
                <span className="w-16 shrink-0 text-xs font-semibold text-[#475569]">
                  Cuota {idx + 1}
                </span>
                <input
                  type="date"
                  min={fechaInicioCalendario}
                  max={fechaFinCalendario}
                  value={cuota.fechaProgramada}
                  onChange={(event) =>
                    setCuotasCalendario((prev) =>
                      prev.map((item, i) =>
                        i === idx
                          ? { ...item, fechaProgramada: event.target.value }
                          : item,
                      ),
                    )
                  }
                  className="h-9 flex-1 rounded-lg border border-[#E2E8F0] bg-white px-2 text-xs"
                />
                <input
                  type="text"
                  inputMode="decimal"
                  value={cuota.monto}
                  onChange={(event) =>
                    setCuotasCalendario((prev) =>
                      prev.map((item, i) =>
                        i === idx
                          ? { ...item, monto: sanitizarMontoDecimal(event.target.value) }
                          : item,
                      ),
                    )
                  }
                  placeholder="0.00"
                  className="h-9 w-28 rounded-lg border border-[#E2E8F0] bg-white px-2 text-right text-xs tabular-nums"
                />
                <button
                  type="button"
                  disabled={cuotasCalendario.length <= 1}
                  onClick={() =>
                    setCuotasCalendario((prev) => prev.filter((_, i) => i !== idx))
                  }
                  className="rounded-lg p-1.5 text-[#64748B] hover:bg-[#FEE2E2] hover:text-[#DC2626] disabled:opacity-40"
                  aria-label={`Quitar cuota ${idx + 1}`}
                >
                  <Trash2 className="h-4 w-4" />
                </button>
              </div>
            ))}

            <button
              type="button"
              onClick={() =>
                setCuotasCalendario((prev) => [
                  ...prev,
                  {
                    numeroCuota: String(prev.length + 1),
                    fechaProgramada: fechaFinCalendario || fechaInicioCalendario,
                    monto: "",
                  },
                ])
              }
              className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
            >
              <Plus className="h-3.5 w-3.5" />
              Agregar cuota
            </button>
          </div>
        </form>
      </Modal>

      {/* Modal Datos de pago (con OTP) */}
      <Modal
        open={modalDatosPagoAbierto}
        onClose={() => setModalDatosPagoAbierto(false)}
        title="Actualizar datos de pago del becario"
        subtitle="Por seguridad, el número de cuenta completo nunca se muestra después de guardarse."
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              onClick={() => setModalDatosPagoAbierto(false)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-datos-pago"
              disabled={guardandoPago || !autorizacionOtpPago}
              className={CLASE_BOTON_PRIMARIO}
            >
              {guardandoPago && <Loader2 className="h-4 w-4 animate-spin" />}
              Guardar datos de pago
            </button>
          </>
        }
      >
        <form
          id="form-datos-pago"
          onSubmit={(event) => void manejarGuardarDatosPago(event)}
          className="space-y-4"
          noValidate
        >
          {Boolean(errorDatosPagoHumanizado) && (
            <ProblemAlert
              error={errorDatosPagoHumanizado}
              onDismiss={() => setErrorDatosPago(null)}
              ocultarMetadatosTecnicos
            />
          )}

          <div>
            <label className={CLASE_ETIQUETA_BECA}>
              Beca <span className="text-[#EF4444]">*</span>
            </label>
            <select
              value={becaDatosPagoId}
              onChange={(event) => {
                const id = event.target.value;
                setBecaDatosPagoId(id);
                setAutorizacionOtpPago(null);
                void cargarCuentasParaModal(id);
              }}
              className={CLASE_CAMPO_BECA}
            >
              <option value="">Selecciona una beca...</option>
              {becasActivas.map((b) => (
                <option key={b.becaId} value={b.becaId}>
                  {referenciaBecaPago(b)} · {b.nombrePrograma || "Programa"}
                </option>
              ))}
            </select>
          </div>

          {cargandoCuentasModal ? (
            <Skeleton className="h-12 w-full rounded-lg" />
          ) : cuentasActualesBeca.length > 0 ? (
            <div className="space-y-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
              <p className="font-bold uppercase tracking-wider text-[#64748B]">
                Cuentas registradas
              </p>
              {cuentasActualesBeca.map((c) => (
                <div key={c.datosPagoBecarioId} className="flex items-center justify-between gap-2">
                  <span className="text-[#0F172A]">
                    {c.nombreBanco} ({c.codigoBanco}) · {etiquetaCodigo(c.tipoCuenta)} ·{" "}
                    {c.documentoTitular}
                  </span>
                  <Badge variant={varianteEstado(c.estado)}>{etiquetaCodigo(c.estado)}</Badge>
                </div>
              ))}
            </div>
          ) : null}

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div className="sm:col-span-2">
              <label className={CLASE_ETIQUETA_BECA}>
                Banco <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                value={nombreBanco}
                onChange={(event) => {
                  setNombreBanco(event.target.value);
                  setAutorizacionOtpPago(null);
                }}
                onBlur={() => setTocadosPago((prev) => ({ ...prev, nombreBanco: true }))}
                placeholder="Ej. Banco Mercantil"
                className={CLASE_CAMPO_BECA}
              />
              {tocadosPago.nombreBanco && errorNombreBanco && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorNombreBanco}</p>
              )}
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Código <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                inputMode="numeric"
                value={codigoBanco}
                onChange={(event) => {
                  setCodigoBanco(sanitizarCodigoBanco(event.target.value));
                  setAutorizacionOtpPago(null);
                }}
                onBlur={() => setTocadosPago((prev) => ({ ...prev, codigoBanco: true }))}
                placeholder="0105"
                className={CLASE_CAMPO_BECA}
              />
              {tocadosPago.codigoBanco && errorCodigoBanco && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorCodigoBanco}</p>
              )}
            </div>
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA}>Tipo de cuenta</label>
              <select
                value={tipoCuenta}
                onChange={(event) => {
                  setTipoCuenta(event.target.value === "AHORRO" ? "AHORRO" : "CORRIENTE");
                  setAutorizacionOtpPago(null);
                }}
                className={CLASE_CAMPO_BECA}
              >
                <option value="CORRIENTE">Corriente</option>
                <option value="AHORRO">Ahorro</option>
              </select>
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA}>
                Documento del titular <span className="text-[#EF4444]">*</span>
              </label>
              <input
                type="text"
                value={documentoTitular}
                onChange={(event) => {
                  setDocumentoTitular(sanitizarCedulaIdentidad(event.target.value));
                  setAutorizacionOtpPago(null);
                }}
                onBlur={() =>
                  setTocadosPago((prev) => ({ ...prev, documentoTitular: true }))
                }
                placeholder="V-25251772"
                className={CLASE_CAMPO_BECA}
              />
              {tocadosPago.documentoTitular && errorDocumentoTitular && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorDocumentoTitular}
                </p>
              )}
            </div>
          </div>

          <div>
            <label className={CLASE_ETIQUETA_BECA}>
              Número de cuenta <span className="text-[#EF4444]">*</span>
            </label>
            <input
              type="text"
              inputMode="numeric"
              value={numeroCuenta}
              onChange={(event) => {
                setNumeroCuenta(sanitizarNumeroCuentaBancaria(event.target.value));
                setAutorizacionOtpPago(null);
              }}
              onBlur={() => setTocadosPago((prev) => ({ ...prev, numeroCuenta: true }))}
              placeholder="01050000000000004821"
              className={CLASE_CAMPO_BECA}
            />
            {tocadosPago.numeroCuenta && errorNumeroCuenta && (
              <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorNumeroCuenta}</p>
            )}
          </div>

          <div className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
            <div className="flex items-center justify-between gap-2">
              <span className="text-xs font-semibold text-[#0F172A]">
                Verificación en dos pasos
              </span>
              <button
                type="button"
                onClick={() => void manejarSolicitarOtpDatosPago()}
                disabled={solicitandoOtpPago}
                className={CLASE_BOTON_SECUNDARIO}
              >
                {solicitandoOtpPago && <Loader2 className="h-3.5 w-3.5 animate-spin" />}
                {autorizacionOtpPago ? "Reenviar código" : "Solicitar código"}
              </button>
            </div>
            <OtpSeisDigitos
              value={codigoOtpPago}
              onChange={setCodigoOtpPago}
              disabled={!autorizacionOtpPago || guardandoPago}
            />
            {tocadosPago.otp && errorOtpPago && (
              <p className="text-xs font-medium text-[#DC2626]">{errorOtpPago}</p>
            )}
          </div>
        </form>
      </Modal>
    </div>
  );
}
