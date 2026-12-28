"use client";

import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type FormEvent,
  type KeyboardEvent as ReactKeyboardEvent,
} from "react";
import { useSession } from "next-auth/react";
import {
  BellRing,
  CheckCircle2,
  Clock,
  Info,
  Plus,
  RefreshCw,
  RotateCcw,
  Save,
  ShieldAlert,
  X,
} from "lucide-react";
import { AdministracionSubnav } from "@/components/administracion/administracion-subnav";
import { PermissionGate } from "@/components/auth/permission-gate";
import { SelectorPrograma } from "@/components/evaluacion/selector-programa";
import {
  esErrorSegundoFactorRequerido,
  formatearFechaHoraCaracas,
} from "@/components/notificaciones/notificaciones-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  configurarRecordatorios,
  obtenerConfiguracionRecordatorios,
  type TipoPlazoRecordatorioRuta,
} from "@/lib/api/ms-plt/recordatorios.service";
import type { ConfiguracionRecordatorioDto } from "@/lib/api/ms-plt/types";
import { cargarProgramasAuxiliares } from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import type { ProgramaAuxiliarOption } from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";

const PERMISO_RECORDATORIOS = "mensajeria:atender_postulaciones";
const DIA_MINIMO = 1;
const DIA_MAXIMO = 30;

interface MetaTipoPlazo {
  clave: TipoPlazoRecordatorioRuta;
  etiqueta: string;
  titulo: string;
  plazo: string;
  destinatario: string;
  diasPredeterminados: readonly number[];
}

/** Tipos de plazo con recordatorio configurable: comité (RF-31) y postulante y becario (RF-30). */
const TIPO_PLAZO_POR_DEFECTO: MetaTipoPlazo = {
  clave: "evaluacion-comite",
  etiqueta: "Evaluación del comité",
  titulo: "Recordatorios de Evaluación del Comité",
  plazo: "el cierre del plazo de evaluación del comité",
  destinatario: "los miembros del comité evaluador",
  diasPredeterminados: [5, 2],
};

const TIPOS_PLAZO: readonly MetaTipoPlazo[] = [
  TIPO_PLAZO_POR_DEFECTO,
  {
    clave: "subsanacion-documental",
    etiqueta: "Subsanación de documentos",
    titulo: "Recordatorios de Subsanación Documental",
    plazo: "la fecha límite para corregir documentos observados",
    destinatario: "los postulantes con documentos observados",
    diasPredeterminados: [7, 2],
  },
  {
    clave: "aceptacion-oferta",
    etiqueta: "Aceptación de oferta",
    titulo: "Recordatorios de Aceptación de Oferta",
    plazo: "el vencimiento de la oferta de beca",
    destinatario: "los postulantes con una oferta pendiente de respuesta",
    diasPredeterminados: [7, 2],
  },
  {
    clave: "entrega-reporte-academico",
    etiqueta: "Reporte académico",
    titulo: "Recordatorios de Entrega de Reporte Académico",
    plazo: "la fecha límite de entrega del reporte académico del periodo",
    destinatario: "los becarios con reporte académico pendiente",
    diasPredeterminados: [7, 2],
  },
  {
    clave: "solicitud-renovacion",
    etiqueta: "Solicitud de renovación",
    titulo: "Recordatorios de Solicitud de Renovación",
    plazo: "el cierre de la ventana de renovación de la beca",
    destinatario: "los becarios que aún no solicitan su renovación",
    diasPredeterminados: [7, 2],
  },
  {
    clave: "revision-suspension",
    etiqueta: "Revisión de suspensión",
    titulo: "Recordatorios de Revisión de Suspensión",
    plazo: "la fecha de revisión de la suspensión de desembolsos",
    destinatario: "los becarios con una revisión de suspensión programada",
    diasPredeterminados: [7, 2],
  },
];

function resolverTipoPlazo(clave?: string | null): MetaTipoPlazo {
  return TIPOS_PLAZO.find((tipo) => tipo.clave === clave?.trim()) ?? TIPO_PLAZO_POR_DEFECTO;
}

function describirDias(dias: readonly number[]): string {
  const lista = dias.map(String);
  return lista.length > 1 ? `${lista.slice(0, -1).join(", ")} y ${lista.at(-1)}` : lista.join("");
}

export interface RecordatoriosViewProps {
  initialProgramaId?: string;
  initialTipoPlazo?: string;
}

function construirUrlRecordatorios(programaId: string, tipoPlazo: TipoPlazoRecordatorioRuta): string {
  const params = new URLSearchParams();
  const limpio = programaId.trim();
  if (limpio) {
    params.set("programaId", limpio);
  }
  if (tipoPlazo !== TIPO_PLAZO_POR_DEFECTO.clave) {
    params.set("tipoPlazo", tipoPlazo);
  }
  const consulta = params.toString();
  return consulta ? `/administracion/recordatorios?${consulta}` : "/administracion/recordatorios";
}

function ordenarDiasDescendente(dias: readonly number[]): number[] {
  return [...dias].sort((a, b) => b - a);
}

function esErrorPermiso403(error: unknown): boolean {
  return error instanceof ApiProblemError && error.status === 403;
}

function traducirErrorRecordatorios(
  error: unknown,
  mapaNombres: ReadonlyMap<string, string>,
): unknown {
  if (esErrorPermiso403(error)) {
    return new ApiProblemError({
      status: 403,
      title: "Sin permisos para esta acción",
      detail:
        "Tu cuenta no cuenta con autorización para consultar o modificar los recordatorios de plazos de este programa.",
      codigo: "PERMISO_DENEGADO",
    });
  }

  return humanizarErrorServidor(error, mapaNombres);
}

function validarNuevoDiaInput(
  textoCrudo: string,
  diasActuales: readonly number[],
): { ok: true; valor: number } | { ok: false; error: string } {
  const texto = textoCrudo.trim();
  if (!texto || !/^\d+$/.test(texto)) {
    return {
      ok: false,
      error: `Ingresa un número entero entre ${DIA_MINIMO} y ${DIA_MAXIMO}.`,
    };
  }

  const numero = Number.parseInt(texto, 10);
  if (!Number.isInteger(numero) || numero < DIA_MINIMO || numero > DIA_MAXIMO) {
    return {
      ok: false,
      error: `Los días de anticipación deben estar entre ${DIA_MINIMO} y ${DIA_MAXIMO}.`,
    };
  }

  if (diasActuales.includes(numero)) {
    return {
      ok: false,
      error: `Ya agregaste ${numero} ${numero === 1 ? "día" : "días"} de anticipación.`,
    };
  }

  return { ok: true, valor: numero };
}

function validarDiasAnticipacion(dias: readonly number[]): string | null {
  if (dias.length === 0) {
    return "Debes definir al menos un día de anticipación entre 1 y 30.";
  }

  const vistos = new Set<number>();
  for (const dia of dias) {
    if (!Number.isInteger(dia) || dia < DIA_MINIMO || dia > DIA_MAXIMO) {
      return `Cada día de anticipación debe ser un número entero entre ${DIA_MINIMO} y ${DIA_MAXIMO}.`;
    }
    if (vistos.has(dia)) {
      return `El día ${dia} está duplicado. Cada valor debe ser único.`;
    }
    vistos.add(dia);
  }

  return null;
}

function AvisoAccesoRestringido() {
  return (
    <div
      role="alert"
      className="rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-6 text-[#92400E] shadow-xs"
    >
      <div className="flex items-start gap-3.5">
        <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-white text-[#D97706] shadow-2xs">
          <ShieldAlert className="h-5 w-5" />
        </span>
        <div className="space-y-1.5">
          <h2 className="font-display text-base font-semibold text-[#78350F]">
            Acceso restringido
          </h2>
          <p className="text-sm leading-relaxed text-[#92400E]">
            Tu cuenta no tiene habilitada la administración de recordatorios de plazos. Si
            necesitas acceso, solicita la actualización de tus funciones al responsable de
            plataforma.
          </p>
        </div>
      </div>
    </div>
  );
}

interface FormularioRecordatoriosProgramaProps {
  programaBecaId: string;
  programaEtiqueta: string | null;
  tipo: MetaTipoPlazo;
}

function FormularioRecordatoriosPrograma({
  programaBecaId,
  programaEtiqueta,
  tipo,
}: FormularioRecordatoriosProgramaProps) {
  const diasPredeterminados = tipo.diasPredeterminados;
  const textoDiasPredeterminados = `${describirDias(diasPredeterminados)} días`;
  const [configuracion, setConfiguracion] = useState<ConfiguracionRecordatorioDto | null>(null);
  const [diasEditados, setDiasEditados] = useState<number[]>([]);
  const [activoEditado, setActivoEditado] = useState(true);
  const [nuevoDiaInput, setNuevoDiaInput] = useState("");
  const [errorCampoDia, setErrorCampoDia] = useState<string | null>(null);
  const [cargando, setCargando] = useState(true);
  const [guardando, setGuardando] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [errorGuardar, setErrorGuardar] = useState<unknown>(null);
  const [requiereSegundoFactor, setRequiereSegundoFactor] = useState(false);
  const [sinPermiso403, setSinPermiso403] = useState(false);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const secuenciaCargaRef = useRef(0);

  const mapaNombres = useMemo(() => {
    const mapa = new Map<string, string>();
    if (programaEtiqueta) {
      mapa.set(programaBecaId, programaEtiqueta);
    }
    return mapa;
  }, [programaBecaId, programaEtiqueta]);

  const mapaNombresRef = useRef<ReadonlyMap<string, string>>(mapaNombres);
  useEffect(() => {
    mapaNombresRef.current = mapaNombres;
  }, [mapaNombres]);

  const cargarConfiguracion = useCallback(
    async (signal?: AbortSignal) => {
      const secuencia = ++secuenciaCargaRef.current;
      setCargando(true);
      setErrorCarga(null);
      setErrorGuardar(null);
      setSinPermiso403(false);

      try {
        const resultado = await obtenerConfiguracionRecordatorios(
          programaBecaId,
          tipo.clave,
          signal,
        );
        if (secuencia !== secuenciaCargaRef.current || signal?.aborted) {
          return;
        }

        setRequiereSegundoFactor(false);
        setSinPermiso403(false);
        setConfiguracion(resultado);
        setDiasEditados(ordenarDiasDescendente(resultado.diasAnticipacion));
        setActivoEditado(resultado.activo);
        setNuevoDiaInput("");
        setErrorCampoDia(null);
      } catch (error) {
        if (secuencia !== secuenciaCargaRef.current || signal?.aborted) {
          return;
        }

        if (esErrorSegundoFactorRequerido(error)) {
          setRequiereSegundoFactor(true);
          setConfiguracion(null);
          setErrorCarga(null);
          return;
        }

        if (esErrorPermiso403(error)) {
          setSinPermiso403(true);
          setConfiguracion(null);
          setErrorCarga(traducirErrorRecordatorios(error, mapaNombresRef.current));
          return;
        }

        setRequiereSegundoFactor(false);
        setErrorCarga(traducirErrorRecordatorios(error, mapaNombresRef.current));
      } finally {
        if (secuencia === secuenciaCargaRef.current && !signal?.aborted) {
          setCargando(false);
        }
      }
    },
    [programaBecaId, tipo.clave],
  );

  useEffect(() => {
    const controller = new AbortController();
    void cargarConfiguracion(controller.signal);
    return () => {
      controller.abort();
    };
  }, [cargarConfiguracion]);

  function manejarAgregarDia() {
    setErrorCampoDia(null);
    setErrorGuardar(null);
    setMensajeExito(null);

    const resultado = validarNuevoDiaInput(nuevoDiaInput, diasEditados);
    if (!resultado.ok) {
      setErrorCampoDia(resultado.error);
      return;
    }

    setDiasEditados((prev) => ordenarDiasDescendente([...prev, resultado.valor]));
    setNuevoDiaInput("");
  }

  function manejarTeclaInputDia(event: ReactKeyboardEvent<HTMLInputElement>) {
    if (event.key === "Enter") {
      event.preventDefault();
      manejarAgregarDia();
    }
  }

  function manejarQuitarDia(dia: number) {
    setErrorCampoDia(null);
    setErrorGuardar(null);
    setMensajeExito(null);
    setDiasEditados((prev) => prev.filter((item) => item !== dia));
  }

  function manejarRestablecerPredeterminados() {
    setErrorCampoDia(null);
    setErrorGuardar(null);
    setMensajeExito(null);
    setDiasEditados([...diasPredeterminados]);
    setNuevoDiaInput("");
  }

  function manejarDescartar() {
    if (!configuracion) {
      return;
    }
    setDiasEditados(ordenarDiasDescendente(configuracion.diasAnticipacion));
    setActivoEditado(configuracion.activo);
    setNuevoDiaInput("");
    setErrorCampoDia(null);
    setErrorGuardar(null);
    setMensajeExito(null);
  }

  async function manejarGuardar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorCampoDia(null);
    setErrorGuardar(null);
    setMensajeExito(null);

    let diasBase = diasEditados;
    if (nuevoDiaInput.trim().length > 0) {
      const resultadoNuevoDia = validarNuevoDiaInput(nuevoDiaInput, diasEditados);
      if (!resultadoNuevoDia.ok) {
        setErrorCampoDia(resultadoNuevoDia.error);
        return;
      }
      diasBase = ordenarDiasDescendente([...diasEditados, resultadoNuevoDia.valor]);
      setDiasEditados(diasBase);
      setNuevoDiaInput("");
    }

    const diasOrdenados = ordenarDiasDescendente(diasBase);
    const errorValidacion = validarDiasAnticipacion(diasOrdenados);
    if (errorValidacion) {
      setErrorCampoDia(errorValidacion);
      return;
    }

    setGuardando(true);
    try {
      const actualizado = await configurarRecordatorios(programaBecaId, tipo.clave, {
        diasAnticipacion: diasOrdenados,
        activo: activoEditado,
      });

      setConfiguracion(actualizado);
      setDiasEditados(ordenarDiasDescendente(actualizado.diasAnticipacion));
      setActivoEditado(actualizado.activo);
      setNuevoDiaInput("");
      setMensajeExito(
        actualizado.activo
          ? `Configuración de ${tipo.titulo.toLowerCase()} guardada correctamente.`
          : "Configuración guardada con envío de recordatorios en pausa para este programa.",
      );
    } catch (error) {
      setErrorGuardar(traducirErrorRecordatorios(error, mapaNombres));
    } finally {
      setGuardando(false);
    }
  }

  const tieneInputPendiente = nuevoDiaInput.trim().length > 0;

  const hayCambiosSinGuardar = useMemo(() => {
    if (!configuracion) {
      return false;
    }
    const base = ordenarDiasDescendente(configuracion.diasAnticipacion);
    const actuales = ordenarDiasDescendente(diasEditados);
    const mismosDias =
      base.length === actuales.length && base.every((valor, idx) => valor === actuales[idx]);
    return !mismosDias || configuracion.activo !== activoEditado || tieneInputPendiente;
  }, [configuracion, diasEditados, activoEditado, tieneInputPendiente]);

  const diasSonPredeterminados = useMemo(() => {
    const actuales = ordenarDiasDescendente(diasEditados);
    return (
      actuales.length === diasPredeterminados.length &&
      diasPredeterminados.every((valor, idx) => actuales[idx] === valor)
    );
  }, [diasEditados, diasPredeterminados]);

  if (cargando && configuracion === null) {
    return (
      <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
        <Skeleton className="h-6 w-72" />
        <Skeleton className="h-14 w-full rounded-lg" />
        <Skeleton className="h-24 w-full rounded-lg" />
        <Skeleton className="h-10 w-44 rounded-lg" />
      </div>
    );
  }

  if (requiereSegundoFactor) {
    return (
      <div
        role="alert"
        className="rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-6 text-[#92400E] shadow-xs"
      >
        <div className="flex items-start gap-3.5">
          <span className="flex h-10 w-10 shrink-0 items-center justify-center rounded-full bg-white text-[#D97706] shadow-2xs">
            <ShieldAlert className="h-5 w-5" />
          </span>
          <div className="space-y-1.5">
            <h2 className="font-display text-base font-semibold text-[#78350F]">
              Verificación en dos pasos requerida
            </h2>
            <p className="text-sm leading-relaxed text-[#92400E]">
              Tu sesión actual no tiene verificación en dos pasos activa. Inicia sesión nuevamente
              completando la verificación en dos pasos para consultar o modificar estos
              recordatorios.
            </p>
          </div>
        </div>
      </div>
    );
  }

  if ((errorCarga !== null || sinPermiso403) && configuracion === null) {
    return (
      <div className="space-y-3">
        <ProblemAlert error={errorCarga} ocultarMetadatosTecnicos />
        <div>
          <button
            type="button"
            onClick={() => void cargarConfiguracion()}
            className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C]"
          >
            <RefreshCw className="h-4 w-4" />
            Reintentar
          </button>
        </div>
      </div>
    );
  }

  if (!configuracion) {
    return null;
  }

  const errorValidacionActual = tieneInputPendiente ? null : validarDiasAnticipacion(diasEditados);
  const guardarDeshabilitado =
    guardando ||
    errorValidacionActual !== null ||
    (!configuracion.esPorDefecto && !hayCambiosSinGuardar);

  return (
    <form
      noValidate
      onSubmit={(event) => void manejarGuardar(event)}
      className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs"
    >
      <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-6 py-5 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <div className="flex flex-wrap items-center gap-2">
            <h2 className="font-display text-lg font-semibold text-[#0F172A]">{tipo.titulo}</h2>
            {configuracion.esPorDefecto ? (
              <Badge variant="info">Predeterminada del sistema</Badge>
            ) : (
              <Badge variant="primary">Personalizada</Badge>
            )}
            <Badge variant={configuracion.activo ? "success" : "neutral"} dot>
              {configuracion.activo ? "Envío activo" : "Envío pausado"}
            </Badge>
            {hayCambiosSinGuardar && (
              <Badge variant="warning" dot>
                Borrador sin guardar
              </Badge>
            )}
          </div>
          <p className="mt-1 text-sm text-[#475569]">
            {programaEtiqueta
              ? `Programa seleccionado: ${programaEtiqueta}. `
              : ""}
            Define con cuántos días de anticipación se enviarán recordatorios preventivos a{" "}
            {tipo.destinatario} antes de {tipo.plazo}.
          </p>
        </div>

        <button
          type="button"
          onClick={() => void cargarConfiguracion()}
          disabled={cargando || guardando}
          className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
        >
          <RefreshCw className={`h-3.5 w-3.5 text-[#475569] ${cargando ? "animate-spin" : ""}`} />
          Recargar
        </button>
      </div>

      <div className="space-y-6 p-6">
        {configuracion.esPorDefecto && (
          <div className="flex items-start gap-3 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3.5 text-sm text-[#1E40AF]">
            <Info className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
            <p className="leading-relaxed">
              <strong>Configuración predeterminada del sistema:</strong> {textoDiasPredeterminados}{" "}
              antes del
              vencimiento; aún no personalizada para este programa. Al guardar cambios se registrará
              una configuración propia para este Programa de Beca.
            </p>
          </div>
        )}

        {mensajeExito && (
          <div
            role="status"
            className="flex items-start justify-between gap-3 rounded-xl border border-[#A7F3D0] bg-[#ECFDF5] px-4 py-3 text-sm text-[#065F46]"
          >
            <div className="flex items-start gap-2.5">
              <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#10B981]" />
              <span>{mensajeExito}</span>
            </div>
            <button
              type="button"
              onClick={() => setMensajeExito(null)}
              aria-label="Cerrar mensaje de confirmación"
              className="rounded p-0.5 text-[#047857] hover:bg-[#D1FAE5]"
            >
              <X className="h-4 w-4" />
            </button>
          </div>
        )}

        {errorCarga !== null && (
          <ProblemAlert
            error={errorCarga}
            onDismiss={() => setErrorCarga(null)}
            ocultarMetadatosTecnicos
          />
        )}

        {errorGuardar !== null && (
          <ProblemAlert
            error={errorGuardar}
            onDismiss={() => setErrorGuardar(null)}
            ocultarMetadatosTecnicos
          />
        )}

        <div className="space-y-3">
          <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
            <div>
              <label
                htmlFor="input-nuevo-dia-anticipacion"
                className="block text-sm font-semibold text-[#0F172A]"
              >
                Días de anticipación antes del vencimiento
              </label>
              <p className="mt-0.5 text-xs text-[#64748B]">
                Agrega uno o más valores enteros entre 1 y 30 días, sin duplicados. Se ordenan de
                mayor a menor automáticamente.
              </p>
            </div>

            <button
              type="button"
              onClick={manejarRestablecerPredeterminados}
              disabled={guardando || diasSonPredeterminados}
              title={
                diasSonPredeterminados
                  ? `Los días de anticipación ya corresponden a los valores predeterminados (${textoDiasPredeterminados}).`
                  : `Restablece únicamente los días de anticipación a ${textoDiasPredeterminados} sin modificar el estado de envío.`
              }
              className="inline-flex w-fit items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F1F5F9] hover:text-[#0F172A] disabled:cursor-not-allowed disabled:opacity-60"
            >
              <RotateCcw className="h-3.5 w-3.5" />
              Restablecer días predeterminados ({textoDiasPredeterminados})
            </button>
          </div>

          <div className="flex flex-wrap items-center gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-3.5">
            {diasEditados.length === 0 ? (
              <span className="text-xs text-[#B91C1C]">
                No hay días seleccionados. Agrega al menos un valor entre 1 y 30 días para guardar.
              </span>
            ) : (
              diasEditados.map((dia) => (
                <span
                  key={dia}
                  className="inline-flex items-center gap-1.5 rounded-full border border-[#FED7AA] bg-[#FFF7ED] py-1 pr-2 pl-3 text-xs font-semibold text-[#EA580C]"
                >
                  <span className="tabular-nums">
                    {dia === 1 ? "1 día antes" : `${dia} días antes`}
                  </span>
                  <button
                    type="button"
                    disabled={guardando}
                    onClick={() => manejarQuitarDia(dia)}
                    aria-label={`Quitar ${dia} ${dia === 1 ? "día" : "días"} de anticipación`}
                    className="rounded-full p-0.5 text-[#EA580C] transition-colors hover:bg-[#FED7AA]/60 disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <X className="h-3.5 w-3.5" />
                  </button>
                </span>
              ))
            )}
          </div>

          <div className="flex flex-col gap-2 sm:flex-row sm:items-center">
            <input
              id="input-nuevo-dia-anticipacion"
              type="number"
              inputMode="numeric"
              min={DIA_MINIMO}
              max={DIA_MAXIMO}
              step={1}
              value={nuevoDiaInput}
              disabled={guardando}
              onChange={(event) => {
                setNuevoDiaInput(event.target.value);
                if (errorCampoDia) {
                  setErrorCampoDia(null);
                }
              }}
              onKeyDown={manejarTeclaInputDia}
              placeholder="Ej. 7"
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60 sm:w-44"
            />
            <button
              type="button"
              onClick={manejarAgregarDia}
              disabled={guardando}
              className="inline-flex items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
            >
              <Plus className="h-4 w-4 text-[#F97316]" />
              Agregar día
            </button>
          </div>

          {errorCampoDia && (
            <p role="alert" className="text-xs font-medium text-[#DC2626]">
              {errorCampoDia}
            </p>
          )}
        </div>

        <div className="flex flex-col gap-4 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:flex-row sm:items-center sm:justify-between">
          <div>
            <div className="flex flex-wrap items-center gap-2">
              <p
                id="etiqueta-activo-recordatorios"
                className="text-sm font-semibold text-[#0F172A]"
              >
                Envío de recordatorios activo
              </p>
              {activoEditado !== configuracion.activo && (
                <Badge variant="warning">
                  Borrador: {activoEditado ? "activar envío" : "pausar envío"}
                </Badge>
              )}
            </div>
            <p className="mt-0.5 text-xs text-[#64748B]">
              Cuando está desactivado, se conserva la programación de días pero se pausa el envío
              automático de recordatorios preventivos para este programa.
            </p>
          </div>

          <button
            type="button"
            role="switch"
            aria-checked={activoEditado}
            aria-labelledby="etiqueta-activo-recordatorios"
            disabled={guardando}
            onClick={() => {
              setActivoEditado((prev) => !prev);
              setErrorGuardar(null);
              setMensajeExito(null);
            }}
            className={`relative inline-flex h-6 w-11 shrink-0 cursor-pointer items-center rounded-full transition-colors focus:outline-none focus-visible:ring-2 focus-visible:ring-[#F97316] focus-visible:ring-offset-2 disabled:cursor-not-allowed disabled:opacity-60 ${
              activoEditado ? "bg-[#F97316]" : "bg-[#CBD5E1]"
            }`}
          >
            <span
              aria-hidden="true"
              className={`inline-block h-5 w-5 transform rounded-full bg-white shadow-xs transition-transform ${
                activoEditado ? "translate-x-5" : "translate-x-0.5"
              }`}
            />
          </button>
        </div>

        <div className="flex flex-col gap-4 border-t border-[#E2E8F0] pt-5 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-2 text-xs text-[#64748B]">
            <Clock className="h-3.5 w-3.5 shrink-0 text-[#94A3B8]" />
            <span>
              Última modificación:{" "}
              <strong className="font-semibold text-[#0F172A]">
                {configuracion.fechaUltimaModificacion
                  ? formatearFechaHoraCaracas(configuracion.fechaUltimaModificacion)
                  : "Aún sin personalización guardada"}
              </strong>
            </span>
          </div>

          <div className="flex flex-wrap items-center gap-2.5">
            {hayCambiosSinGuardar && (
              <>
                <span className="text-xs font-medium text-[#EA580C]">Cambios sin guardar</span>
                <button
                  type="button"
                  onClick={manejarDescartar}
                  disabled={guardando}
                  className="inline-flex items-center justify-center rounded-lg border border-[#E2E8F0] bg-white px-4 py-2.5 text-sm font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
                >
                  Descartar
                </button>
              </>
            )}
            <button
              type="submit"
              disabled={guardarDeshabilitado}
              className="inline-flex items-center justify-center gap-2 rounded-lg bg-[#F97316] px-5 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-55"
            >
              <Save className="h-4 w-4" />
              {guardando ? "Guardando..." : "Guardar configuración"}
            </button>
          </div>
        </div>
      </div>
    </form>
  );
}

function SelectorTipoPlazo({
  valor,
  onCambiar,
}: {
  valor: TipoPlazoRecordatorioRuta;
  onCambiar: (tipo: TipoPlazoRecordatorioRuta) => void;
}) {
  return (
    <div className="mt-5 space-y-2">
      <p id="tipo-plazo-etiqueta" className="text-sm font-semibold text-[#0F172A]">
        Tipo de plazo
      </p>
      <div role="radiogroup" aria-labelledby="tipo-plazo-etiqueta" className="flex flex-wrap gap-2">
        {TIPOS_PLAZO.map((tipo) => {
          const seleccionado = tipo.clave === valor;
          return (
            <button
              key={tipo.clave}
              type="button"
              role="radio"
              aria-checked={seleccionado}
              onClick={() => onCambiar(tipo.clave)}
              className={
                seleccionado
                  ? "inline-flex items-center gap-1.5 rounded-full border border-[#F97316] bg-[#FFF7ED] px-3.5 py-1.5 text-xs font-semibold text-[#C2410C] shadow-2xs"
                  : "inline-flex items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-white px-3.5 py-1.5 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC]"
              }
            >
              {seleccionado && <CheckCircle2 className="h-3.5 w-3.5" />}
              {tipo.etiqueta}
            </button>
          );
        })}
      </div>
    </div>
  );
}

function RecordatoriosContenido({
  initialProgramaId = "",
  initialTipoPlazo,
}: RecordatoriosViewProps) {
  const [programas, setProgramas] = useState<ProgramaAuxiliarOption[]>([]);
  const [cargandoCatalogo, setCargandoCatalogo] = useState(true);
  const [programaId, setProgramaId] = useState(initialProgramaId);
  const [tipoPlazo, setTipoPlazo] = useState<TipoPlazoRecordatorioRuta>(
    () => resolverTipoPlazo(initialTipoPlazo).clave,
  );
  const metaTipoPlazo = resolverTipoPlazo(tipoPlazo);

  useEffect(() => {
    let cancelado = false;

    async function cargarCatalogo() {
      setCargandoCatalogo(true);
      try {
        const lista = await cargarProgramasAuxiliares();
        if (!cancelado) {
          setProgramas(lista);
        }
      } finally {
        if (!cancelado) {
          setCargandoCatalogo(false);
        }
      }
    }

    void cargarCatalogo();
    return () => {
      cancelado = true;
    };
  }, []);

  useEffect(() => {
    if (typeof window === "undefined") {
      return;
    }

    const nuevaUrl = construirUrlRecordatorios(programaId, tipoPlazo);
    if (`${window.location.pathname}${window.location.search}` !== nuevaUrl) {
      window.history.replaceState(null, "", nuevaUrl);
    }
  }, [programaId, tipoPlazo]);

  const programaSeleccionado = useMemo(
    () => programas.find((item) => item.id === programaId.trim()) ?? null,
    [programas, programaId],
  );

  const programaIdLimpio = programaId.trim();
  const programaValido = esGuidValido(programaIdLimpio);
  const programaEtiqueta = programaSeleccionado
    ? `${programaSeleccionado.codigo} — ${programaSeleccionado.nombre}`
    : null;

  return (
    <div className="space-y-6">
      <div className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
        {cargandoCatalogo ? (
          <div className="space-y-2">
            <Skeleton className="h-4 w-40" />
            <Skeleton className="h-10 w-full rounded-lg" />
          </div>
        ) : (
          <SelectorPrograma
            programas={programas}
            valorId={programaId}
            onCambiar={(nuevoId) => setProgramaId(nuevoId)}
            etiqueta="Programa de Beca"
            obligatorio
            placeholder="Selecciona o busca un Programa de Beca por nombre o código..."
          />
        )}

        <SelectorTipoPlazo valor={tipoPlazo} onCambiar={setTipoPlazo} />

        {programaIdLimpio.length > 0 && !programaValido && (
          <p role="alert" className="mt-2 text-xs font-medium text-[#DC2626]">
            La referencia ingresada para el Programa de Beca no tiene un formato válido. Selecciona
            un programa del catálogo o revisa la referencia ingresada.
          </p>
        )}
      </div>

      {programaIdLimpio.length === 0 ? (
        <EmptyState
          icon={<BellRing className="h-5 w-5" />}
          title="Selecciona un Programa de Beca"
          description="Elige un Programa de Beca para consultar o personalizar los días de anticipación y el estado de sus recordatorios de plazos."
        />
      ) : programaValido ? (
        <FormularioRecordatoriosPrograma
          key={`${programaIdLimpio}:${metaTipoPlazo.clave}`}
          programaBecaId={programaIdLimpio}
          programaEtiqueta={programaEtiqueta}
          tipo={metaTipoPlazo}
        />
      ) : null}
    </div>
  );
}

export function RecordatoriosView({
  initialProgramaId = "",
  initialTipoPlazo,
}: RecordatoriosViewProps) {
  const { status } = useSession();

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <AdministracionSubnav />
      </div>

      <div className="flex flex-col gap-4 md:flex-row md:items-center md:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[28px]">
            Recordatorios de Plazos
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Administra por Programa de Beca los días de anticipación y la activación de los
            recordatorios preventivos del comité evaluador, los postulantes y los becarios.
          </p>
        </div>
      </div>

      {status === "loading" ? (
        <div className="space-y-4">
          <Skeleton className="h-24 w-full rounded-xl" />
          <Skeleton className="h-56 w-full rounded-xl" />
        </div>
      ) : (
        <PermissionGate
          permission={PERMISO_RECORDATORIOS}
          fallback={<AvisoAccesoRestringido />}
        >
          <RecordatoriosContenido
            initialProgramaId={initialProgramaId}
            initialTipoPlazo={initialTipoPlazo}
          />
        </PermissionGate>
      )}
    </div>
  );
}
