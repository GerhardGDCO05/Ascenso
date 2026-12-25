"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import {
  BarChart3,
  BellRing,
  Check,
  CheckCircle2,
  Copy,
  History,
  Plus,
  RefreshCw,
  Search,
  ShieldAlert,
  UserMinus,
  UserPlus,
  Users,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { AgregarMiembroModal } from "@/components/comites/agregar-miembro-modal";
import { AsignarEvaluadoresPanel } from "@/components/comites/asignar-evaluadores-panel";
import { CrearComiteModal } from "@/components/comites/crear-comite-modal";
import { ExcepcionEvaluadorUnicoPanel } from "@/components/comites/excepcion-evaluador-unico-panel";
import {
  etiquetaTipoMiembro,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { EvaluacionSubnav } from "@/components/evaluacion/evaluacion-subnav";
import {
  eliminarComiteDeHistorial,
  guardarComiteEnHistorial,
  leerHistorialComites,
  type EntradaHistorialLocal,
} from "@/components/evaluacion/historial-local";
import { SelectorConvocatoria } from "@/components/evaluacion/selector-convocatoria";
import { SelectorPrograma } from "@/components/evaluacion/selector-programa";
import {
  registrarNombreEnDirectorioMemoria,
  useDirectorioUsuarios,
} from "@/components/evaluacion/use-directorio-usuarios";
import { Badge } from "@/components/ui/badge";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerCargaEvaluadoresComite } from "@/lib/api/ms-pos/asignaciones.service";
import {
  cargarConvocatoriasAuxiliares,
  cargarProgramasAuxiliares,
} from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import {
  desvincularMiembroComite,
  obtenerComiteEvaluadorPorId,
  obtenerComitePorProgramaYConvocatoria,
} from "@/lib/api/ms-pos/comites.service";
import type {
  CargaEvaluadorDto,
  ComiteEvaluadorDto,
  ConvocatoriaAuxiliarOption,
  ExcepcionEvaluadorUnicoDto,
  MiembroComiteDto,
  ProgramaAuxiliarOption,
} from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFecha, truncarGuid } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError } from "@/lib/api/problem-details";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

const PERMISO_GESTIONAR_COMITES = "comites:gestionar";
const PERMISO_AUTORIZAR_EXCEPCION = "asignaciones:autorizar_excepcion";
const PERMISO_CONFIGURAR_RECORDATORIOS = "mensajeria:atender_postulaciones";
const PERMISOS_CONSULTA_EXCEPCION = [
  PERMISO_GESTIONAR_COMITES,
  PERMISO_AUTORIZAR_EXCEPCION,
] as const;
const PERMISOS_ACCESO_RUBRICAS = ["rubricas:gestionar", "evaluaciones:calificar"] as const;

export interface ComitesViewProps {
  initialComiteId?: string;
}

export function ComitesView({ initialComiteId }: ComitesViewProps) {
  const { data: session } = useSession();
  const permissions = session?.user?.permissions ?? [];
  const usuarioActualId = session?.user?.id;
  const usuarioActualNombre = session?.user?.name;
  const puedeGestionarComites = tienePermiso(permissions, PERMISO_GESTIONAR_COMITES);
  const puedeAutorizarExcepcion = tienePermiso(permissions, PERMISO_AUTORIZAR_EXCEPCION);
  const puedeConsultarExcepcion = tieneAlgunPermiso(permissions, PERMISOS_CONSULTA_EXCEPCION);
  const puedeAccederRubricas = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_RUBRICAS);

  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const [programas, setProgramas] = useState<ProgramaAuxiliarOption[]>([]);
  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAuxiliarOption[]>([]);

  const [modoConsulta, setModoConsulta] = useState<"programaConvocatoria" | "referencia">(
    initialComiteId ? "referencia" : "programaConvocatoria",
  );
  const [programaConsultaId, setProgramaConsultaId] = useState("");
  const [convocatoriaConsultaId, setConvocatoriaConsultaId] = useState("");
  const [comiteIdInput, setComiteIdInput] = useState(initialComiteId ?? "");

  const [comite, setComite] = useState<ComiteEvaluadorDto | null>(null);
  const [carga, setCarga] = useState<CargaEvaluadorDto[]>([]);
  const [historialLocal, setHistorialLocal] = useState<EntradaHistorialLocal[]>([]);
  const [cargandoComite, setCargandoComite] = useState(false);
  const [cargandoCarga, setCargandoCarga] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [errorBusqueda, setErrorBusqueda] = useState<string | null>(null);
  const [avisoHistorial, setAvisoHistorial] = useState<string | null>(null);
  const [errorApi, setErrorApi] = useState<unknown>(null);
  const [comiteNoEncontradoEnContexto, setComiteNoEncontradoEnContexto] = useState(false);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [copiadoKey, setCopiadoKey] = useState<string | null>(null);

  const [modalCrearAbierto, setModalCrearAbierto] = useState(false);
  const [modalAgregarMiembroAbierto, setModalAgregarMiembroAbierto] = useState(false);
  const [miembroDesvincular, setMiembroDesvincular] = useState<MiembroComiteDto | null>(null);
  const [desvinculando, setDesvinculando] = useState(false);
  const [errorDesvincular, setErrorDesvincular] = useState<unknown>(null);

  const [postulacionCompartida, setPostulacionCompartida] = useState<{
    id: string;
    codigo?: string;
  } | null>(null);
  const [excepcionRecienAutorizada, setExcepcionRecienAutorizada] =
    useState<ExcepcionEvaluadorUnicoDto | null>(null);

  useEffect(() => {
    registrarNombreEnDirectorioMemoria(usuarioActualId, usuarioActualNombre);
  }, [usuarioActualId, usuarioActualNombre]);

  useEffect(() => {
    setHistorialLocal(leerHistorialComites());
  }, []);

  const programasPorId = useMemo(
    () => new Map(programas.map((p) => [p.id, p])),
    [programas],
  );
  const convocatoriasPorId = useMemo(
    () => new Map(convocatorias.map((c) => [c.id, c])),
    [convocatorias],
  );
  const historialPorId = useMemo(
    () => new Map(historialLocal.map((item) => [item.id.toLowerCase(), item])),
    [historialLocal],
  );

  const resolverEtiquetaPersona = useCallback(
    (subjectId: string): { texto: string; esNombre: boolean } => {
      const nombre = obtenerNombrePorSubjectId(subjectId);
      if (nombre) {
        return { texto: nombre, esNombre: true };
      }
      return { texto: `Referencia ${truncarGuid(subjectId)}`, esNombre: false };
    },
    [obtenerNombrePorSubjectId],
  );

  const registrarComiteEnHistorial = useCallback(
    (item: ComiteEvaluadorDto) => {
      const prog = programasPorId.get(item.programaBecaId);
      const conv = convocatoriasPorId.get(item.convocatoriaId);
      const actualizado = guardarComiteEnHistorial({
        id: item.id,
        nombre: item.nombre,
        programaNombre: prog ? `${prog.codigo} — ${prog.nombre}` : "",
        convocatoriaNombre: conv ? `${conv.codigo} — ${conv.nombre}` : "",
      });
      setHistorialLocal(actualizado);
    },
    [programasPorId, convocatoriasPorId],
  );

  useEffect(() => {
    if (!comite) return;
    const prog = programasPorId.get(comite.programaBecaId);
    const conv = convocatoriasPorId.get(comite.convocatoriaId);
    if (!prog && !conv) return;

    const actualizado = guardarComiteEnHistorial({
      id: comite.id,
      nombre: comite.nombre,
      programaNombre: prog ? `${prog.codigo} — ${prog.nombre}` : "",
      convocatoriaNombre: conv ? `${conv.codigo} — ${conv.nombre}` : "",
    });
    setHistorialLocal(actualizado);
  }, [comite, programasPorId, convocatoriasPorId]);

  const cargarCargaComite = useCallback(async (comiteId: string) => {
    setCargandoCarga(true);
    setErrorCarga(null);
    try {
      const datosCarga = await obtenerCargaEvaluadoresComite(comiteId);
      setCarga(datosCarga);
    } catch (err) {
      setCarga([]);
      setErrorCarga(err);
    } finally {
      setCargandoCarga(false);
    }
  }, []);

  const aplicarComiteCargado = useCallback(
    async (data: ComiteEvaluadorDto) => {
      setComite(data);
      setComiteIdInput(data.id);
      setProgramaConsultaId(data.programaBecaId);
      setConvocatoriaConsultaId(data.convocatoriaId);
      setComiteNoEncontradoEnContexto(false);
      setAvisoHistorial(null);
      registrarComiteEnHistorial(data);
      await cargarCargaComite(data.id);
    },
    [cargarCargaComite, registrarComiteEnHistorial],
  );

  const buscarComitePorId = useCallback(
    async (id: string, desdeHistorial = false) => {
      const limpio = id.trim();
      if (!esGuidValido(limpio)) {
        setErrorBusqueda("Ingresa una referencia válida de Comité Evaluador.");
        return;
      }

      setCargandoComite(true);
      setErrorBusqueda(null);
      setAvisoHistorial(null);
      setErrorApi(null);
      setComiteNoEncontradoEnContexto(false);
      setMensajeExito(null);

      try {
        const data = await obtenerComiteEvaluadorPorId(limpio);
        await aplicarComiteCargado(data);
      } catch (err) {
        if (err instanceof ApiProblemError && err.status === 404) {
          const estabaEnHistorial =
            desdeHistorial || historialPorId.has(limpio.toLowerCase());
          if (estabaEnHistorial) {
            setHistorialLocal(eliminarComiteDeHistorial(limpio));
            setAvisoHistorial(
              "El comité seleccionado ya no está disponible y fue retirado de tu historial local.",
            );
          }
        }
        setErrorApi(err);
      } finally {
        setCargandoComite(false);
      }
    },
    [aplicarComiteCargado, historialPorId],
  );

  const buscarComitePorProgramaYConvocatoria = useCallback(
    async (progId: string, convId: string) => {
      const progTrim = progId.trim();
      const convTrim = convId.trim();

      if (!esGuidValido(progTrim)) {
        setErrorBusqueda(
          programas.length > 0
            ? "Selecciona un Programa de Beca de la lista."
            : "Ingresa una referencia válida para el Programa de Beca.",
        );
        return;
      }
      if (!esGuidValido(convTrim)) {
        setErrorBusqueda(
          convocatorias.length > 0
            ? "Selecciona una Convocatoria de la lista."
            : "Ingresa una referencia válida para la Convocatoria.",
        );
        return;
      }

      setCargandoComite(true);
      setErrorBusqueda(null);
      setAvisoHistorial(null);
      setErrorApi(null);
      setComiteNoEncontradoEnContexto(false);
      setMensajeExito(null);

      try {
        const data = await obtenerComitePorProgramaYConvocatoria(progTrim, convTrim);
        await aplicarComiteCargado(data);
      } catch (err) {
        if (err instanceof ApiProblemError && err.status === 404) {
          setComite(null);
          setCarga([]);
          setErrorCarga(null);
          setComiteNoEncontradoEnContexto(true);
        } else {
          setErrorApi(err);
        }
      } finally {
        setCargandoComite(false);
      }
    },
    [aplicarComiteCargado, programas.length, convocatorias.length],
  );

  useEffect(() => {
    if (!puedeGestionarComites) return;
    let cancelado = false;
    Promise.all([cargarProgramasAuxiliares(), cargarConvocatoriasAuxiliares()]).then(
      ([progs, convs]) => {
        if (cancelado) return;
        setProgramas(progs);
        setConvocatorias(convs);
      },
    );
    return () => {
      cancelado = true;
    };
  }, [puedeGestionarComites]);

  useEffect(() => {
    if (initialComiteId && esGuidValido(initialComiteId) && puedeGestionarComites) {
      void buscarComitePorId(initialComiteId);
    }
  }, [initialComiteId, puedeGestionarComites, buscarComitePorId]);

  function manejarSubmitConsulta(event: FormEvent) {
    event.preventDefault();
    if (modoConsulta === "referencia") {
      void buscarComitePorId(comiteIdInput);
    } else {
      void buscarComitePorProgramaYConvocatoria(programaConsultaId, convocatoriaConsultaId);
    }
  }

  async function confirmarDesvincularMiembro() {
    if (!comite || !miembroDesvincular) return;
    setDesvinculando(true);
    setErrorDesvincular(null);
    try {
      const actualizado = await desvincularMiembroComite(comite.id, miembroDesvincular.id);
      const etiquetaPersona = resolverEtiquetaPersona(miembroDesvincular.usuarioEvaluadorId).texto;
      await aplicarComiteCargado(actualizado);
      setMensajeExito(`Miembro ${etiquetaPersona} desvinculado del comité.`);
      setMiembroDesvincular(null);
    } catch (err) {
      setErrorDesvincular(err);
    } finally {
      setDesvinculando(false);
    }
  }

  function copiar(clave: string, valor: string) {
    if (typeof navigator !== "undefined" && navigator.clipboard) {
      void navigator.clipboard.writeText(valor);
      setCopiadoKey(clave);
      setTimeout(() => setCopiadoKey((actual) => (actual === clave ? null : actual)), 1600);
    }
  }

  const opcionesHistorialComites = useMemo<OpcionCombobox<EntradaHistorialLocal>[]>(
    () =>
      historialLocal.map((item) => {
        const contexto = [item.programaNombre, item.convocatoriaNombre].filter(Boolean).join(" · ");
        return {
          valor: item.id,
          etiqueta: item.nombre,
          detalle: contexto || `Referencia ${truncarGuid(item.id)}`,
          textoBusqueda: `${item.nombre} ${item.programaNombre} ${item.convocatoriaNombre} ${item.id}`,
          meta: item,
        };
      }),
    [historialLocal],
  );

  const miembrosActivos = useMemo(
    () => (comite ? comite.miembros.filter((m) => m.activo) : []),
    [comite],
  );
  const internosActivos = useMemo(
    () => miembrosActivos.filter((m) => m.tipo === "INTERNO").length,
    [miembrosActivos],
  );
  const externosActivos = useMemo(
    () => miembrosActivos.filter((m) => m.tipo === "EXTERNO").length,
    [miembrosActivos],
  );
  const cargaOrdenada = useMemo(
    () => [...carga].sort((a, b) => a.asignacionesAbiertas - b.asignacionesAbiertas),
    [carga],
  );
  const cargaTotalAbierta = useMemo(
    () => carga.reduce((acum, item) => acum + item.asignacionesAbiertas, 0),
    [carga],
  );
  const cargaMaxima = useMemo(
    () => Math.max(1, ...carga.map((item) => item.asignacionesAbiertas)),
    [carga],
  );

  const programaActual = comite ? programasPorId.get(comite.programaBecaId) : undefined;
  const convocatoriaActual = comite ? convocatoriasPorId.get(comite.convocatoriaId) : undefined;
  const historialActual = comite ? historialPorId.get(comite.id.toLowerCase()) : undefined;
  const jefaturaResuelta = comite ? resolverEtiquetaPersona(comite.jefaturaUsuarioId) : null;

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-4 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <h1 className="mt-1 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Comités Evaluadores y Asignaciones
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Conforma comités evaluadores con su Jefatura, gestiona miembros internos y externos,
            supervisa la carga abierta y asigna postulaciones en evaluación.
          </p>
        </div>

        {puedeConsultarExcepcion && (
          <div className="flex flex-wrap items-center gap-2.5">
            <PermissionGate permission={PERMISO_CONFIGURAR_RECORDATORIOS}>
              <Link
                href={
                  esGuidValido(programaConsultaId.trim())
                    ? `/administracion/recordatorios?programaId=${encodeURIComponent(programaConsultaId.trim())}`
                    : comite?.programaBecaId
                      ? `/administracion/recordatorios?programaId=${encodeURIComponent(comite.programaBecaId)}`
                      : "/administracion/recordatorios"
                }
                className="inline-flex items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 py-2.5 text-sm font-semibold text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC]"
              >
                <BellRing className="h-4 w-4 text-[#475569]" />
                Configurar recordatorios
              </Link>
            </PermissionGate>

            <PermissionGate permission={PERMISO_GESTIONAR_COMITES}>
              <button
                type="button"
                onClick={() => setModalCrearAbierto(true)}
                className="inline-flex items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 py-2.5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
              >
                <Plus className="h-4 w-4" />
                Conformar Comité
              </button>
            </PermissionGate>
          </div>
        )}
      </div>

      <EvaluacionSubnav />

      {!puedeConsultarExcepcion && (
        <div
          role="alert"
          className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-sm text-[#92400E]"
        >
          <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
          <div className="space-y-2">
            <p className="font-semibold">Acceso restringido</p>
            <p className="text-xs leading-relaxed">
              Tu cuenta no dispone de los permisos habilitados para gestionar Comités Evaluadores,
              asignar evaluadores ni consultar o autorizar Excepciones de Evaluador Único.
              {puedeAccederRubricas &&
                " Si cuentas con acceso a Rúbricas de Evaluación, continúa desde esa pestaña."}
            </p>
            {puedeAccederRubricas && (
              <Link
                href="/rubricas"
                className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
              >
                Ir a Rúbricas de Evaluación
              </Link>
            )}
          </div>
        </div>
      )}

      {puedeAutorizarExcepcion && !puedeGestionarComites && (
        <div className="flex items-center gap-2.5 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] px-4 py-3 text-xs text-[#9A3412]">
          <ShieldAlert className="h-4 w-4 shrink-0 text-[#EA580C]" />
          <span>
            El panel de <strong>Excepción de Evaluador Único</strong> está habilitado de forma
            independiente para consultar y autorizar excepciones por código de postulación.
          </span>
        </div>
      )}

      {mensajeExito && (
        <div className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <span className="flex items-center gap-2 font-medium">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
            {mensajeExito}
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold text-[#166534] hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      {/* Bloque de gestión de comités y asignaciones */}
      <PermissionGate permission={PERMISO_GESTIONAR_COMITES}>
        <div className="space-y-6">
          {/* Consulta de Comité Evaluador */}
          <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            <div className="flex flex-wrap items-center justify-between gap-3 border-b border-[#F1F5F9] pb-3">
              <h2 className="font-display text-sm font-bold text-[#0F172A]">
                Consultar Comité Evaluador
              </h2>
              <div className="inline-flex rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-0.5 text-xs">
                <button
                  type="button"
                  onClick={() => {
                    setModoConsulta("programaConvocatoria");
                    setErrorBusqueda(null);
                  }}
                  className={`rounded-md px-3 py-1 font-semibold transition-colors ${
                    modoConsulta === "programaConvocatoria"
                      ? "bg-white text-[#EA580C] shadow-2xs"
                      : "text-[#475569] hover:text-[#0F172A]"
                  }`}
                >
                  Por Programa y Convocatoria
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setModoConsulta("referencia");
                    setErrorBusqueda(null);
                  }}
                  className={`rounded-md px-3 py-1 font-semibold transition-colors ${
                    modoConsulta === "referencia"
                      ? "bg-white text-[#EA580C] shadow-2xs"
                      : "text-[#475569] hover:text-[#0F172A]"
                  }`}
                >
                  Por referencia de comité
                </button>
              </div>
            </div>

            <form onSubmit={manejarSubmitConsulta} className="mt-4 space-y-3">
              {modoConsulta === "programaConvocatoria" ? (
                <div className="grid grid-cols-1 items-end gap-3 md:grid-cols-2">
                  <SelectorPrograma
                    id="comite-consulta-programa"
                    programas={programas}
                    valorId={programaConsultaId}
                    deshabilitado={cargandoComite}
                    onCambiar={(nuevoId) => {
                      setProgramaConsultaId(nuevoId);
                      setErrorBusqueda(null);
                      if (nuevoId !== programaConsultaId) {
                        setConvocatoriaConsultaId("");
                      }
                    }}
                  />

                  <SelectorConvocatoria
                    id="comite-consulta-convocatoria"
                    convocatorias={convocatorias}
                    programaBecaId={programaConsultaId}
                    valorId={convocatoriaConsultaId}
                    deshabilitado={cargandoComite}
                    onCambiar={(nuevoId, conv) => {
                      setConvocatoriaConsultaId(nuevoId);
                      setErrorBusqueda(null);
                      if (conv && !programaConsultaId) {
                        setProgramaConsultaId(conv.programaBecaId);
                      }
                    }}
                  />
                </div>
              ) : (
                <div>
                  <label
                    htmlFor="comite-consulta-referencia"
                    className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
                  >
                    Referencia del Comité Evaluador
                  </label>
                  <input
                    id="comite-consulta-referencia"
                    type="text"
                    disabled={cargandoComite}
                    value={comiteIdInput}
                    onChange={(e) => {
                      setComiteIdInput(e.target.value);
                      setErrorBusqueda(null);
                    }}
                    placeholder="Ingresa la referencia del Comité Evaluador"
                    className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 font-mono text-xs text-[#0F172A] placeholder:font-sans placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
                  />
                </div>
              )}

              <div className="flex flex-wrap items-center gap-2.5">
                <button
                  type="submit"
                  disabled={cargandoComite}
                  className="inline-flex items-center gap-2 rounded-lg bg-[#0F172A] px-4 py-2 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B] disabled:opacity-60"
                >
                  <Search className="h-3.5 w-3.5" />
                  {cargandoComite ? "Consultando..." : "Buscar Comité"}
                </button>

                {comite && (
                  <button
                    type="button"
                    onClick={() => void buscarComitePorId(comite.id)}
                    disabled={cargandoComite}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC]"
                  >
                    <RefreshCw className={`h-3.5 w-3.5 ${cargandoComite ? "animate-spin" : ""}`} />
                    Refrescar
                  </button>
                )}
              </div>

              {errorBusqueda && (
                <p className="text-xs font-medium text-[#D97706]">{errorBusqueda}</p>
              )}

              {avisoHistorial && (
                <p className="text-xs font-medium text-[#1E40AF]">{avisoHistorial}</p>
              )}
            </form>

            {historialLocal.length > 0 && (
              <div className="mt-4 space-y-3 border-t border-[#F1F5F9] pt-4">
                <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
                  <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#475569]">
                    <History className="h-3.5 w-3.5 text-[#F97316]" />
                    Comités recientes en este navegador ({historialLocal.length})
                  </span>

                  <ComboboxBuscable
                    opciones={opcionesHistorialComites}
                    valor={comite?.id ?? ""}
                    onSeleccionar={(nuevoId) => {
                      if (nuevoId) {
                        void buscarComitePorId(nuevoId, true);
                      }
                    }}
                    placeholder="Buscar comité reciente por nombre, programa o convocatoria..."
                    ariaLabel="Buscar comité reciente por nombre, programa o convocatoria"
                    textoSinResultados="Sin comités coincidentes en el historial local"
                    tamano="sm"
                    className="w-full sm:w-96"
                  />
                </div>

                <div className="flex flex-wrap gap-2">
                  {historialLocal.map((item) => {
                    const contexto = [item.programaNombre, item.convocatoriaNombre]
                      .filter(Boolean)
                      .join(" · ");
                    return (
                      <button
                        key={item.id}
                        type="button"
                        onClick={() => void buscarComitePorId(item.id, true)}
                        className={`inline-flex items-center gap-2 rounded-lg border px-3 py-1.5 text-left text-xs transition-colors ${
                          comite?.id === item.id
                            ? "border-[#FED7AA] bg-[#FFF7ED] text-[#9A3412]"
                            : "border-[#E2E8F0] bg-[#F8FAFC] text-[#334155] hover:bg-white"
                        }`}
                      >
                        <span className="max-w-[180px] truncate font-semibold">{item.nombre}</span>
                        <span className="max-w-[220px] truncate text-[11px] text-[#64748B]">
                          {contexto || `Referencia ${truncarGuid(item.id)}`}
                        </span>
                      </button>
                    );
                  })}
                </div>
              </div>
            )}
          </section>

          <ProblemAlert error={errorApi} onDismiss={() => setErrorApi(null)} />

          {cargandoComite && (
            <div className="space-y-4">
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
                <Skeleton className="h-28 w-full rounded-xl" />
                <Skeleton className="h-28 w-full rounded-xl" />
                <Skeleton className="h-28 w-full rounded-xl" />
                <Skeleton className="h-28 w-full rounded-xl" />
              </div>
              <Skeleton className="h-60 w-full rounded-xl" />
            </div>
          )}

          {!cargandoComite && !comite && comiteNoEncontradoEnContexto && (
            <EmptyState
              icon={<Users className="h-6 w-6 text-[#F97316]" />}
              title="Aún no existe un Comité Evaluador para esta convocatoria"
              description="No se encontró un comité conformado para la combinación de Programa de Beca y Convocatoria consultada. Puedes conformarlo ahora mismo."
              action={
                <button
                  type="button"
                  onClick={() => setModalCrearAbierto(true)}
                  className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                >
                  <Plus className="h-4 w-4" />
                  Conformar Comité para esta Convocatoria
                </button>
              }
            />
          )}

          {!cargandoComite && !comite && !comiteNoEncontradoEnContexto && (
            <EmptyState
              icon={<Users className="h-6 w-6 text-[#F97316]" />}
              title="Ningún Comité Evaluador cargado"
              description="Consulta un comité existente por Programa de Beca y Convocatoria (o por su referencia) o conforma un nuevo Comité Evaluador."
              action={
                <button
                  type="button"
                  onClick={() => setModalCrearAbierto(true)}
                  className="inline-flex items-center gap-2 rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                >
                  <Plus className="h-4 w-4" />
                  Conformar Comité Evaluador
                </button>
              }
            />
          )}

          {!cargandoComite && comite && (
            <div className="space-y-6">
              {/* Encabezado ficha comité */}
              <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
                <div className="flex flex-col gap-4 lg:flex-row lg:items-start lg:justify-between">
                  <div className="space-y-2">
                    <div className="flex flex-wrap items-center gap-2.5">
                      <h2 className="font-display text-xl font-bold text-[#0F172A]">
                        {comite.nombre}
                      </h2>
                      <Badge variant={comite.activo ? "success" : "neutral"} dot>
                        {comite.activo ? "Activo" : "Inactivo"}
                      </Badge>
                      <Badge variant="neutral">v{comite.version}</Badge>
                    </div>
                    <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs text-[#475569]">
                      <span className="inline-flex items-center gap-1.5">
                        <strong className="text-[#0F172A]">Referencia:</strong>
                        <code className="rounded bg-[#F1F5F9] px-1.5 py-0.5 font-mono text-[11px]">
                          {truncarGuid(comite.id)}
                        </code>
                        <button
                          type="button"
                          onClick={() => copiar("comite", comite.id)}
                          className="text-[#64748B] hover:text-[#EA580C]"
                          title="Copiar referencia completa del comité"
                          aria-label="Copiar referencia completa del comité"
                        >
                          {copiadoKey === "comite" ? (
                            <Check className="h-3.5 w-3.5 text-[#10B981]" />
                          ) : (
                            <Copy className="h-3.5 w-3.5" />
                          )}
                        </button>
                      </span>
                      <span>
                        <strong className="text-[#0F172A]">Programa de Beca:</strong>{" "}
                        {programaActual
                          ? `${programaActual.codigo} — ${programaActual.nombre}`
                          : historialActual?.programaNombre ||
                            `Referencia ${truncarGuid(comite.programaBecaId)}`}
                      </span>
                      <span>
                        <strong className="text-[#0F172A]">Convocatoria:</strong>{" "}
                        {convocatoriaActual
                          ? `${convocatoriaActual.codigo} — ${convocatoriaActual.nombre}`
                          : historialActual?.convocatoriaNombre ||
                            `Referencia ${truncarGuid(comite.convocatoriaId)}`}
                      </span>
                    </div>
                  </div>

                  <button
                    type="button"
                    onClick={() => setModalAgregarMiembroAbierto(true)}
                    disabled={!comite.activo}
                    className="inline-flex shrink-0 items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
                  >
                    <UserPlus className="h-3.5 w-3.5" />
                    Agregar Miembro
                  </button>
                </div>
              </section>

              {/* KPIs del comité */}
              <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
                <KpiCard
                  label="Estado del Comité"
                  value={comite.activo ? "Activo" : "Inactivo"}
                  accentColor={comite.activo ? "emerald" : "slate"}
                  footer={
                    <span className="text-[#64748B]">
                      Versión de conformación: <strong>v{comite.version}</strong>
                    </span>
                  }
                />

                <KpiCard
                  label="Miembros Activos"
                  value={String(miembrosActivos.length)}
                  unit={`/ ${comite.miembros.length} total`}
                  accentColor="orange"
                  footer={
                    <span className="text-[#475569]">
                      {internosActivos} Internos · {externosActivos} Externos
                    </span>
                  }
                />

                <KpiCard
                  label="Carga Total Abierta"
                  value={String(cargaTotalAbierta)}
                  unit="asignaciones"
                  accentColor="blue"
                  footer={
                    <span className="text-[#64748B]">
                      Evaluaciones pendientes o en progreso
                    </span>
                  }
                />

                <KpiCard
                  label="Fecha de Conformación"
                  value={formatearFecha(comite.fechaConformacion)}
                  accentColor="slate"
                  footer={
                    <span className="text-[#64748B]">
                      Jefatura:{" "}
                      <span
                        className={
                          jefaturaResuelta?.esNombre
                            ? "font-semibold text-[#0F172A]"
                            : "font-mono"
                        }
                      >
                        {jefaturaResuelta?.texto}
                      </span>
                    </span>
                  }
                />
              </div>

              {/* Miembros + Carga en cuadrícula */}
              <div className="grid grid-cols-1 gap-6 xl:grid-cols-12">
                {/* Tabla de Miembros */}
                <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs xl:col-span-7">
                  <div className="flex items-center justify-between border-b border-[#E2E8F0] px-5 py-4">
                    <div>
                      <h3 className="font-display text-base font-bold text-[#0F172A]">
                        Miembros del Comité ({comite.miembros.length})
                      </h3>
                      <p className="text-xs text-[#64748B]">
                        Jefatura y evaluadores internos y externos vinculados a esta convocatoria.
                      </p>
                    </div>
                  </div>

                  <div className="overflow-x-auto">
                    <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-xs">
                      <thead className="bg-[#F8FAFC] text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                        <tr>
                          <th className="px-4 py-3">Miembro</th>
                          <th className="px-4 py-3">Rol / Tipo</th>
                          <th className="px-4 py-3">Estado</th>
                          <th className="px-4 py-3">Vigencia</th>
                          <th className="px-4 py-3 text-right">Acción</th>
                        </tr>
                      </thead>
                      <tbody className="divide-y divide-[#F1F5F9]">
                        {comite.miembros.map((miembro) => {
                          const esJefatura = miembro.rol === "JEFATURA";
                          const persona = resolverEtiquetaPersona(miembro.usuarioEvaluadorId);
                          return (
                            <tr key={miembro.id} className="hover:bg-[#F8FAFC]/70">
                              <td className="px-4 py-3 text-[#0F172A]">
                                <span className="inline-flex items-center gap-1.5">
                                  <span
                                    className={
                                      persona.esNombre ? "font-semibold" : "font-mono text-xs"
                                    }
                                  >
                                    {persona.texto}
                                  </span>
                                  {usuarioActualId === miembro.usuarioEvaluadorId && (
                                    <Badge variant="primary">Tú</Badge>
                                  )}
                                  <button
                                    type="button"
                                    onClick={() => copiar(miembro.id, miembro.usuarioEvaluadorId)}
                                    className="text-[#94A3B8] hover:text-[#EA580C]"
                                    title="Copiar referencia completa"
                                    aria-label="Copiar referencia completa"
                                  >
                                    {copiadoKey === miembro.id ? (
                                      <Check className="h-3.5 w-3.5 text-[#10B981]" />
                                    ) : (
                                      <Copy className="h-3.5 w-3.5" />
                                    )}
                                  </button>
                                </span>
                              </td>
                              <td className="px-4 py-3">
                                <div className="flex flex-wrap items-center gap-1.5">
                                  <Badge variant={esJefatura ? "dark" : "neutral"}>
                                    {esJefatura ? "Jefatura" : "Evaluador"}
                                  </Badge>
                                  <Badge variant={miembro.tipo === "INTERNO" ? "info" : "primary"}>
                                    {etiquetaTipoMiembro(miembro.tipo)}
                                  </Badge>
                                </div>
                              </td>
                              <td className="px-4 py-3">
                                <Badge variant={miembro.activo ? "success" : "neutral"} dot>
                                  {miembro.activo ? "Activo" : "Desvinculado"}
                                </Badge>
                              </td>
                              <td className="px-4 py-3 text-[#475569]">
                                <span className="block">
                                  Alta: {formatearFecha(miembro.fechaAsignacion)}
                                </span>
                                {miembro.fechaDesvinculacion && (
                                  <span className="block text-[11px] text-[#94A3B8]">
                                    Baja: {formatearFecha(miembro.fechaDesvinculacion)}
                                  </span>
                                )}
                              </td>
                              <td className="px-4 py-3 text-right">
                                {miembro.activo && !esJefatura ? (
                                  <button
                                    type="button"
                                    onClick={() => {
                                      setErrorDesvincular(null);
                                      setMiembroDesvincular(miembro);
                                    }}
                                    className="inline-flex items-center gap-1 rounded-md border border-[#FECACA] bg-white px-2.5 py-1 text-[11px] font-semibold text-[#B91C1C] hover:bg-[#FEF2F2]"
                                  >
                                    <UserMinus className="h-3.5 w-3.5" />
                                    Desvincular
                                  </button>
                                ) : (
                                  <span className="text-[11px] text-[#94A3B8]">
                                    {esJefatura ? "Protegida" : "—"}
                                  </span>
                                )}
                              </td>
                            </tr>
                          );
                        })}
                      </tbody>
                    </table>
                  </div>
                </section>

                {/* Tabla de Carga de Evaluadores */}
                <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs xl:col-span-5">
                  <div className="flex items-center justify-between border-b border-[#E2E8F0] px-5 py-4">
                    <div>
                      <h3 className="flex items-center gap-1.5 font-display text-base font-bold text-[#0F172A]">
                        <BarChart3 className="h-4 w-4 text-[#F97316]" />
                        Carga Actual de Evaluadores
                      </h3>
                      <p className="text-xs text-[#64748B]">
                        Ordenada de menor a mayor carga abierta.
                      </p>
                    </div>

                    <button
                      type="button"
                      onClick={() => void cargarCargaComite(comite.id)}
                      disabled={cargandoCarga}
                      className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC]"
                    >
                      <RefreshCw className={`h-3.5 w-3.5 ${cargandoCarga ? "animate-spin" : ""}`} />
                      Actualizar
                    </button>
                  </div>

                  {cargandoCarga ? (
                    <div className="space-y-2.5 p-5">
                      <Skeleton className="h-10 w-full rounded-lg" />
                      <Skeleton className="h-10 w-full rounded-lg" />
                      <Skeleton className="h-10 w-full rounded-lg" />
                    </div>
                  ) : errorCarga ? (
                    <div className="p-5">
                      <ProblemAlert error={errorCarga} onDismiss={() => setErrorCarga(null)} />
                    </div>
                  ) : cargaOrdenada.length === 0 ? (
                    <div className="p-5">
                      <EmptyState
                        title="Sin datos de carga disponibles"
                        description="Los miembros activos del comité aparecerán aquí con sus asignaciones abiertas."
                      />
                    </div>
                  ) : (
                    <div className="divide-y divide-[#F1F5F9]">
                      {cargaOrdenada.map((item) => {
                        const ancho = Math.min(
                          100,
                          Math.round((item.asignacionesAbiertas / cargaMaxima) * 100),
                        );
                        const persona = resolverEtiquetaPersona(item.usuarioEvaluadorId);
                        return (
                          <div key={item.miembroComiteId} className="px-5 py-3">
                            <div className="flex items-center justify-between gap-2 text-xs">
                              <div className="min-w-0">
                                <p
                                  className={`truncate font-semibold text-[#0F172A] ${
                                    persona.esNombre ? "" : "font-mono"
                                  }`}
                                >
                                  {persona.texto}
                                  {usuarioActualId === item.usuarioEvaluadorId && " (Tú)"}
                                </p>
                                <p className="text-[11px] text-[#64748B]">
                                  {item.rol === "JEFATURA" ? "Jefatura" : "Evaluador"} ·{" "}
                                  {etiquetaTipoMiembro(item.tipo)}
                                </p>
                              </div>
                              <Badge variant={item.asignacionesAbiertas > 5 ? "warning" : "info"}>
                                {item.asignacionesAbiertas} abiertas
                              </Badge>
                            </div>
                            <div className="mt-2 h-1.5 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
                              <div
                                className="h-full rounded-full bg-[#F97316] transition-all"
                                style={{
                                  width: `${item.asignacionesAbiertas === 0 ? 4 : ancho}%`,
                                }}
                              />
                            </div>
                          </div>
                        );
                      })}
                    </div>
                  )}
                </section>
              </div>

              {/* Panel de Asignación de Evaluadores */}
              <AsignarEvaluadoresPanel
                comite={comite}
                carga={carga}
                usuarioActualId={usuarioActualId}
                excepcionRecienAutorizada={excepcionRecienAutorizada}
                onPostulacionSeleccionada={(id, codigo) =>
                  setPostulacionCompartida({ id, codigo })
                }
                onAsignacionExitosa={() => void cargarCargaComite(comite.id)}
              />
            </div>
          )}
        </div>
      </PermissionGate>

      {/* Panel independiente de consulta y autorización de Excepción de Evaluador Único */}
      <PermissionGate anyOf={PERMISOS_CONSULTA_EXCEPCION}>
        <ExcepcionEvaluadorUnicoPanel
          postulacionIdSugerida={postulacionCompartida?.id}
          codigoPostulacionSugerido={postulacionCompartida?.codigo}
          convocatoriaId={comite?.convocatoriaId}
          onAuthorized={(exc) => setExcepcionRecienAutorizada(exc)}
        />
      </PermissionGate>

      {/* Modales de Comité Evaluador */}
      <CrearComiteModal
        open={modalCrearAbierto}
        onClose={() => setModalCrearAbierto(false)}
        programas={programas}
        convocatorias={convocatorias}
        usuarioActualId={usuarioActualId}
        usuarioActualNombre={usuarioActualNombre}
        initialProgramaBecaId={programaConsultaId}
        initialConvocatoriaId={convocatoriaConsultaId}
        onCreated={(creado) => {
          void aplicarComiteCargado(creado);
          setMensajeExito(`Comité Evaluador "${creado.nombre}" conformado correctamente.`);
        }}
      />

      {comite && (
        <AgregarMiembroModal
          open={modalAgregarMiembroAbierto}
          onClose={() => setModalAgregarMiembroAbierto(false)}
          comiteId={comite.id}
          nombreComite={comite.nombre}
          usuarioActualId={usuarioActualId}
          usuarioActualNombre={usuarioActualNombre}
          onAdded={(actualizado) => {
            void aplicarComiteCargado(actualizado);
            setMensajeExito("Nuevo miembro incorporado al Comité Evaluador.");
          }}
        />
      )}

      {/* Modal de confirmación de desvinculación */}
      <Modal
        open={miembroDesvincular !== null}
        onClose={() => setMiembroDesvincular(null)}
        eyebrow={EYEBROW_EVALUACION_COMITE}
        title="Desvincular Miembro del Comité"
        subtitle="El miembro pasará a estado inactivo y conservará su fecha de desvinculación para auditoría."
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              onClick={() => setMiembroDesvincular(null)}
              disabled={desvinculando}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#475569] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={confirmarDesvincularMiembro}
              disabled={desvinculando}
              className="inline-flex items-center gap-1.5 rounded-lg bg-[#EF4444] px-4 py-2 text-sm font-semibold text-white hover:bg-[#DC2626] disabled:opacity-60"
            >
              <UserMinus className="h-4 w-4" />
              {desvinculando ? "Desvinculando..." : "Confirmar Desvinculación"}
            </button>
          </>
        }
      >
        <div className="space-y-3">
          <ProblemAlert error={errorDesvincular} onDismiss={() => setErrorDesvincular(null)} />
          {miembroDesvincular && (
            <p className="text-sm text-[#334155]">
              ¿Deseas desvincular a{" "}
              <strong className="text-[#0F172A]">
                {resolverEtiquetaPersona(miembroDesvincular.usuarioEvaluadorId).texto}
              </strong>{" "}
              ({etiquetaTipoMiembro(miembroDesvincular.tipo)}) del comité?
            </p>
          )}
        </div>
      </Modal>
    </div>
  );
}
