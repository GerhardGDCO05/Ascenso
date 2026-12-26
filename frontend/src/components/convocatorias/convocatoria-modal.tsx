"use client";

import { useCallback, useEffect, useMemo, useRef, useState, type FormEvent } from "react";
import { Lock, RefreshCw, RotateCcw, SlidersHorizontal, X } from "lucide-react";
import { aSoloFechaCaracas } from "@/components/convocatorias/fechas-caracas";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import {
  crearConvocatoria,
  editarConvocatoria,
  obtenerConvocatoriaPorId,
} from "@/lib/api/ms-prg/convocatorias.service";
import { obtenerProgramaPorId } from "@/lib/api/ms-prg/programas.service";
import type {
  CarreraElegibleDto,
  ConvocatoriaDetalleDto,
  ProgramaBecaDetalleDto,
  ProgramaBecaResumenDto,
  UniversidadResumenDto,
} from "@/lib/api/ms-prg/types";
import { obtenerUniversidadPorId } from "@/lib/api/ms-prg/universidades.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { sanitizarMontoDecimal } from "@/lib/validation/donantes-form";

export interface ConvocatoriaModalProps {
  open: boolean;
  convocatoriaId: string | null;
  soloLectura?: boolean;
  usuarioId?: string;
  codigosExistentes: readonly string[];
  programasDisponibles: readonly ProgramaBecaResumenDto[];
  periodosDisponibles: readonly PeriodoAcademicoDto[];
  universidadesDisponibles: readonly UniversidadResumenDto[];
  cargandoCatalogos?: boolean;
  onReintentarCatalogos?: () => void;
  onClose: () => void;
  onGuardada: (convocatoria: ConvocatoriaDetalleDto, fueCreacion: boolean) => void;
}

interface CarreraConUniversidad {
  id: string;
  nombre: string;
  codigoCarrera: string;
  universidadId: string;
  universidadNombre: string;
  activa: boolean;
}

const STORAGE_KEY_BORRADOR_PREFIJO = "ascenso:borrador:nueva-convocatoria:";

function claveBorradorUsuario(usuarioId?: string): string {
  const sufijo = (usuarioId?.trim() || "anonimo").toLowerCase();
  return `${STORAGE_KEY_BORRADOR_PREFIJO}v1:${sufijo}`;
}

export function limpiarBorradoresConvocatoriaLocal(): void {
  if (typeof window === "undefined") return;
  try {
    const aEliminar: string[] = [];
    for (let i = 0; i < window.localStorage.length; i += 1) {
      const clave = window.localStorage.key(i);
      if (clave && clave.startsWith(STORAGE_KEY_BORRADOR_PREFIJO)) {
        aEliminar.push(clave);
      }
    }
    aEliminar.forEach((clave) => window.localStorage.removeItem(clave));
  } catch {
    // Ignorar errores de almacenamiento restringido
  }
}

interface BorradorConvocatoriaLocal {
  codigo: string;
  programaBecaId: string;
  periodoAcademicoId: string;
  nombre: string;
  cuposAsignados: string;
  requiereRevisionDocumentalPrevia: boolean;
  fechaApertura: string;
  fechaCierre: string;
  fechaLimiteSubsanacion: string;
  fechaInicioEvaluacion: string;
  fechaCierreEvaluacion: string;
  promedioMinimo: string;
  edadMinima: string;
  edadMaxima: string;
  topeIngresoFamiliar: string;
  universidadesIds: string[];
  carrerasIds: string[];
}

function leerBorradorLocal(usuarioId?: string): BorradorConvocatoriaLocal | null {
  if (typeof window === "undefined") return null;
  try {
    const raw = window.localStorage.getItem(claveBorradorUsuario(usuarioId));
    if (!raw) return null;
    const parsed = JSON.parse(raw) as unknown;
    if (!parsed || typeof parsed !== "object" || Array.isArray(parsed)) return null;
    const data = parsed as Record<string, unknown>;
    return {
      codigo: typeof data.codigo === "string" ? data.codigo : "",
      programaBecaId: typeof data.programaBecaId === "string" ? data.programaBecaId : "",
      periodoAcademicoId:
        typeof data.periodoAcademicoId === "string" ? data.periodoAcademicoId : "",
      nombre: typeof data.nombre === "string" ? data.nombre : "",
      cuposAsignados: typeof data.cuposAsignados === "string" ? data.cuposAsignados : "",
      requiereRevisionDocumentalPrevia:
        typeof data.requiereRevisionDocumentalPrevia === "boolean"
          ? data.requiereRevisionDocumentalPrevia
          : true,
      fechaApertura: typeof data.fechaApertura === "string" ? data.fechaApertura : "",
      fechaCierre: typeof data.fechaCierre === "string" ? data.fechaCierre : "",
      fechaLimiteSubsanacion:
        typeof data.fechaLimiteSubsanacion === "string" ? data.fechaLimiteSubsanacion : "",
      fechaInicioEvaluacion:
        typeof data.fechaInicioEvaluacion === "string" ? data.fechaInicioEvaluacion : "",
      fechaCierreEvaluacion:
        typeof data.fechaCierreEvaluacion === "string" ? data.fechaCierreEvaluacion : "",
      promedioMinimo: typeof data.promedioMinimo === "string" ? data.promedioMinimo : "15",
      edadMinima: typeof data.edadMinima === "string" ? data.edadMinima : "16",
      edadMaxima: typeof data.edadMaxima === "string" ? data.edadMaxima : "26",
      topeIngresoFamiliar:
        typeof data.topeIngresoFamiliar === "string" ? data.topeIngresoFamiliar : "1500",
      universidadesIds: Array.isArray(data.universidadesIds)
        ? data.universidadesIds.filter((item): item is string => typeof item === "string")
        : [],
      carrerasIds: Array.isArray(data.carrerasIds)
        ? data.carrerasIds.filter((item): item is string => typeof item === "string")
        : [],
    };
  } catch {
    return null;
  }
}

function limpiarBorradorLocal(usuarioId?: string): void {
  if (typeof window === "undefined") return;
  try {
    window.localStorage.removeItem(claveBorradorUsuario(usuarioId));
  } catch {
    // Ignorar errores de almacenamiento restringido
  }
}

function tieneContenidoBorrador(b: BorradorConvocatoriaLocal): boolean {
  return Boolean(
    b.nombre.trim() ||
      b.cuposAsignados.trim() ||
      b.fechaApertura ||
      b.fechaCierre ||
      b.fechaLimiteSubsanacion ||
      b.fechaInicioEvaluacion ||
      b.fechaCierreEvaluacion ||
      b.universidadesIds.length > 0 ||
      b.carrerasIds.length > 0 ||
      b.promedioMinimo !== "15" ||
      b.edadMinima !== "16" ||
      b.edadMaxima !== "26" ||
      b.topeIngresoFamiliar !== "1500" ||
      !b.requiereRevisionDocumentalPrevia,
  );
}

function generarCodigoAutomatico(
  periodoCodigo: string | undefined,
  codigosExistentes: readonly string[],
): string {
  const basePeriodo = (periodoCodigo ?? String(new Date().getFullYear()))
    .trim()
    .toUpperCase()
    .replace(/[^A-Z0-9-]+/g, "")
    .slice(0, 20);
  const prefijo = `CONV-${basePeriodo || new Date().getFullYear()}`;
  const existentes = new Set(codigosExistentes.map((c) => c.trim().toUpperCase()));

  for (let i = 1; i <= 999; i += 1) {
    const candidato = `${prefijo}-${String(i).padStart(2, "0")}`.slice(0, 40);
    if (!existentes.has(candidato)) {
      return candidato;
    }
  }

  return `${prefijo}-${Date.now().toString().slice(-4)}`.slice(0, 40);
}

export function ConvocatoriaModal({
  open,
  convocatoriaId,
  soloLectura = false,
  usuarioId,
  codigosExistentes,
  programasDisponibles,
  periodosDisponibles,
  universidadesDisponibles,
  cargandoCatalogos = false,
  onReintentarCatalogos,
  onClose,
  onGuardada,
}: ConvocatoriaModalProps) {
  const esEdicion = convocatoriaId !== null;

  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [estadoConvocatoria, setEstadoConvocatoria] = useState<string>("BORRADOR");
  const [versionConvocatoria, setVersionConvocatoria] = useState<number | null>(null);
  const [programaDetalle, setProgramaDetalle] = useState<ProgramaBecaDetalleDto | null>(null);
  const [codigoEditadoManualmente, setCodigoEditadoManualmente] = useState(false);

  const [programaBecaId, setProgramaBecaId] = useState("");
  const [periodoAcademicoId, setPeriodoAcademicoId] = useState("");
  const [codigo, setCodigo] = useState("");
  const [nombre, setNombre] = useState("");
  const [cuposAsignados, setCuposAsignados] = useState("");
  const [requiereRevisionDocumentalPrevia, setRequiereRevisionDocumentalPrevia] = useState(true);

  const [fechaApertura, setFechaApertura] = useState("");
  const [fechaCierre, setFechaCierre] = useState("");
  const [fechaLimiteSubsanacion, setFechaLimiteSubsanacion] = useState("");
  const [fechaInicioEvaluacion, setFechaInicioEvaluacion] = useState("");
  const [fechaCierreEvaluacion, setFechaCierreEvaluacion] = useState("");

  const [promedioMinimo, setPromedioMinimo] = useState("15");
  const [edadMinima, setEdadMinima] = useState("16");
  const [edadMaxima, setEdadMaxima] = useState("26");
  const [topeIngresoFamiliar, setTopeIngresoFamiliar] = useState("1500");

  const [universidadesIds, setUniversidadesIds] = useState<string[]>([]);
  const [universidadSelector, setUniversidadSelector] = useState("");
  const [carrerasIds, setCarrerasIds] = useState<string[]>([]);
  const [carreraSelector, setCarreraSelector] = useState("");

  const [carrerasPorUniversidad, setCarrerasPorUniversidad] = useState<
    Record<string, CarreraElegibleDto[]>
  >({});
  const [cargandoCarreras, setCargandoCarreras] = useState(false);

  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);
  const [borradorRestaurado, setBorradorRestaurado] = useState(false);
  const habilitarPersistenciaBorradorRef = useRef(false);

  const bloqueado = soloLectura || (esEdicion && estadoConvocatoria !== "BORRADOR");

  const programasSeleccionables = useMemo(() => {
    const habilitados = programasDisponibles.filter(
      (p) => p.estado === "CONFIGURADO" || p.estado === "ACTIVO",
    );
    if (
      esEdicion &&
      programaBecaId &&
      !habilitados.some((p) => p.id === programaBecaId)
    ) {
      const actual = programasDisponibles.find((p) => p.id === programaBecaId);
      if (actual) return [actual, ...habilitados];
    }
    return habilitados;
  }, [programasDisponibles, programaBecaId, esEdicion]);

  const periodosSeleccionables = useMemo(() => {
    const vigentes = periodosDisponibles.filter((p) => p.estado === "VIGENTE");
    if (
      esEdicion &&
      periodoAcademicoId &&
      !vigentes.some((p) => p.id === periodoAcademicoId)
    ) {
      const actual = periodosDisponibles.find((p) => p.id === periodoAcademicoId);
      if (actual) return [actual, ...vigentes];
    }
    return vigentes;
  }, [periodosDisponibles, periodoAcademicoId, esEdicion]);

  const mapaUniversidades = useMemo(() => {
    const mapa = new Map<string, UniversidadResumenDto>();
    for (const u of universidadesDisponibles) {
      mapa.set(u.id, u);
    }
    return mapa;
  }, [universidadesDisponibles]);

  const cargarCarrerasDeUniversidades = useCallback(
    async (ids: readonly string[]) => {
      const faltantes = ids.filter((id) => !(id in carrerasPorUniversidad));
      if (faltantes.length === 0) return;

      setCargandoCarreras(true);
      try {
        const resultados = await Promise.allSettled(
          faltantes.map((id) => obtenerUniversidadPorId(id)),
        );
        const nuevas: Record<string, CarreraElegibleDto[]> = {};
        resultados.forEach((res, idx) => {
          const id = faltantes[idx];
          if (id && res.status === "fulfilled") {
            nuevas[id] = res.value.carreras ?? [];
          }
        });
        if (Object.keys(nuevas).length > 0) {
          setCarrerasPorUniversidad((prev) => ({ ...prev, ...nuevas }));
        }
      } finally {
        setCargandoCarreras(false);
      }
    },
    [carrerasPorUniversidad],
  );

  useEffect(() => {
    if (!open) {
      habilitarPersistenciaBorradorRef.current = false;
      return;
    }

    setErrorValidacion(null);
    setErrorServidor(null);
    setErrorCarga(null);
    setUniversidadSelector("");
    setCarreraSelector("");

    if (!convocatoriaId) {
      setEstadoConvocatoria("BORRADOR");
      setVersionConvocatoria(null);
      const borrador = leerBorradorLocal(usuarioId);
      if (borrador && tieneContenidoBorrador(borrador)) {
        setCodigo(borrador.codigo);
        setCodigoEditadoManualmente(Boolean(borrador.codigo.trim()));
        setProgramaBecaId(borrador.programaBecaId);
        setPeriodoAcademicoId(borrador.periodoAcademicoId);
        setNombre(borrador.nombre);
        setCuposAsignados(borrador.cuposAsignados);
        setRequiereRevisionDocumentalPrevia(borrador.requiereRevisionDocumentalPrevia);
        setFechaApertura(borrador.fechaApertura);
        setFechaCierre(borrador.fechaCierre);
        setFechaLimiteSubsanacion(borrador.fechaLimiteSubsanacion);
        setFechaInicioEvaluacion(borrador.fechaInicioEvaluacion);
        setFechaCierreEvaluacion(borrador.fechaCierreEvaluacion);
        setPromedioMinimo(borrador.promedioMinimo);
        setEdadMinima(borrador.edadMinima);
        setEdadMaxima(borrador.edadMaxima);
        setTopeIngresoFamiliar(borrador.topeIngresoFamiliar);
        setUniversidadesIds(borrador.universidadesIds);
        setCarrerasIds(borrador.carrerasIds);
        setBorradorRestaurado(true);
      } else {
        setCodigo("");
        setCodigoEditadoManualmente(false);
        setProgramaBecaId("");
        setPeriodoAcademicoId("");
        setNombre("");
        setCuposAsignados("");
        setRequiereRevisionDocumentalPrevia(true);
        setFechaApertura("");
        setFechaCierre("");
        setFechaLimiteSubsanacion("");
        setFechaInicioEvaluacion("");
        setFechaCierreEvaluacion("");
        setPromedioMinimo("15");
        setEdadMinima("16");
        setEdadMaxima("26");
        setTopeIngresoFamiliar("1500");
        setUniversidadesIds([]);
        setCarrerasIds([]);
        setBorradorRestaurado(false);
      }
      habilitarPersistenciaBorradorRef.current = true;
      return;
    }

    habilitarPersistenciaBorradorRef.current = false;
    setBorradorRestaurado(false);
    setCodigoEditadoManualmente(false);
    let activo = true;
    setCargandoDetalle(true);

    void (async () => {
      try {
        const dto = await obtenerConvocatoriaPorId(convocatoriaId);
        if (!activo) return;
        setEstadoConvocatoria(dto.estado);
        setVersionConvocatoria(dto.version ?? null);
        setProgramaBecaId(dto.programaBecaId);
        setPeriodoAcademicoId(dto.periodoAcademicoId);
        setCodigo(dto.codigo);
        setNombre(dto.nombre);
        setCuposAsignados(String(dto.cuposAsignados));
        setRequiereRevisionDocumentalPrevia(dto.requiereRevisionDocumentalPrevia);
        setFechaApertura(aSoloFechaCaracas(dto.fechaApertura));
        setFechaCierre(aSoloFechaCaracas(dto.fechaCierre));
        setFechaLimiteSubsanacion(aSoloFechaCaracas(dto.fechaLimiteSubsanacionDocumentos));
        setFechaInicioEvaluacion(aSoloFechaCaracas(dto.fechaInicioEvaluacion));
        setFechaCierreEvaluacion(aSoloFechaCaracas(dto.fechaCierreEvaluacion));
        setPromedioMinimo(String(dto.criteriosElegibilidad.promedioMinimo));
        setEdadMinima(String(dto.criteriosElegibilidad.edadMinima));
        setEdadMaxima(String(dto.criteriosElegibilidad.edadMaxima));
        setTopeIngresoFamiliar(String(dto.criteriosElegibilidad.topeIngresoFamiliar));
        setUniversidadesIds([...dto.criteriosElegibilidad.universidadesPermitidasIds]);
        setCarrerasIds([...dto.criteriosElegibilidad.carrerasPermitidasIds]);
      } catch (error) {
        if (activo) setErrorCarga(error);
      } finally {
        if (activo) setCargandoDetalle(false);
      }
    })();

    return () => {
      activo = false;
    };
  }, [open, convocatoriaId, usuarioId]);

  useEffect(() => {
    if (!open || !programaBecaId) {
      setProgramaDetalle(null);
      return;
    }
    let activo = true;
    void (async () => {
      try {
        const det = await obtenerProgramaPorId(programaBecaId);
        if (activo) setProgramaDetalle(det);
      } catch {
        if (activo) setProgramaDetalle(null);
      }
    })();
    return () => {
      activo = false;
    };
  }, [open, programaBecaId]);

  useEffect(() => {
    if (!open || esEdicion) return;
    if (!programaBecaId && programasSeleccionables.length > 0) {
      setProgramaBecaId(programasSeleccionables[0]?.id ?? "");
    }
    if (!periodoAcademicoId && periodosSeleccionables.length > 0) {
      setPeriodoAcademicoId(periodosSeleccionables[0]?.id ?? "");
    }
    if (!codigoEditadoManualmente && periodoAcademicoId) {
      const p = periodosDisponibles.find((item) => item.id === periodoAcademicoId);
      setCodigo(generarCodigoAutomatico(p?.codigo, codigosExistentes));
    }
  }, [
    open,
    esEdicion,
    programaBecaId,
    periodoAcademicoId,
    programasSeleccionables,
    periodosSeleccionables,
    periodosDisponibles,
    codigosExistentes,
    codigoEditadoManualmente,
  ]);

  useEffect(() => {
    if (!open || esEdicion || !habilitarPersistenciaBorradorRef.current) return;
    const actual: BorradorConvocatoriaLocal = {
      codigo,
      programaBecaId,
      periodoAcademicoId,
      nombre,
      cuposAsignados,
      requiereRevisionDocumentalPrevia,
      fechaApertura,
      fechaCierre,
      fechaLimiteSubsanacion,
      fechaInicioEvaluacion,
      fechaCierreEvaluacion,
      promedioMinimo,
      edadMinima,
      edadMaxima,
      topeIngresoFamiliar,
      universidadesIds,
      carrerasIds,
    };

    if (!tieneContenidoBorrador(actual)) {
      limpiarBorradorLocal(usuarioId);
      return;
    }

    try {
      window.localStorage.setItem(claveBorradorUsuario(usuarioId), JSON.stringify(actual));
    } catch {
      // Ignorar errores de cuota o almacenamiento restringido
    }
  }, [
    open,
    esEdicion,
    usuarioId,
    codigo,
    programaBecaId,
    periodoAcademicoId,
    nombre,
    cuposAsignados,
    requiereRevisionDocumentalPrevia,
    fechaApertura,
    fechaCierre,
    fechaLimiteSubsanacion,
    fechaInicioEvaluacion,
    fechaCierreEvaluacion,
    promedioMinimo,
    edadMinima,
    edadMaxima,
    topeIngresoFamiliar,
    universidadesIds,
    carrerasIds,
  ]);

  function descartarBorrador() {
    limpiarBorradorLocal(usuarioId);
    setProgramaBecaId(programasSeleccionables[0]?.id ?? "");
    const pInicial = periodosSeleccionables[0];
    setPeriodoAcademicoId(pInicial?.id ?? "");
    setCodigoEditadoManualmente(false);
    setCodigo(pInicial ? generarCodigoAutomatico(pInicial.codigo, codigosExistentes) : "");
    setNombre("");
    setCuposAsignados("");
    setRequiereRevisionDocumentalPrevia(true);
    setFechaApertura("");
    setFechaCierre("");
    setFechaLimiteSubsanacion("");
    setFechaInicioEvaluacion("");
    setFechaCierreEvaluacion("");
    setPromedioMinimo("15");
    setEdadMinima("16");
    setEdadMaxima("26");
    setTopeIngresoFamiliar("1500");
    setUniversidadesIds([]);
    setCarrerasIds([]);
    setUniversidadSelector("");
    setCarreraSelector("");
    setErrorValidacion(null);
    setErrorServidor(null);
    setBorradorRestaurado(false);
  }

  useEffect(() => {
    if (!open || universidadesIds.length === 0) return;
    void cargarCarrerasDeUniversidades(universidadesIds);
  }, [open, universidadesIds, cargarCarrerasDeUniversidades]);

  const carrerasDisponibles = useMemo<CarreraConUniversidad[]>(() => {
    const filtroElegibles = programaDetalle?.criteriosElegibilidad?.carrerasElegiblesIds;
    const setElegibles =
      filtroElegibles && filtroElegibles.length > 0 ? new Set(filtroElegibles) : null;
    const lista: CarreraConUniversidad[] = [];
    for (const uId of universidadesIds) {
      const uniNombre = mapaUniversidades.get(uId)?.nombre ?? "Universidad aliada";
      const carreras = carrerasPorUniversidad[uId] ?? [];
      for (const c of carreras) {
        if (!c.activa) continue;
        if (setElegibles && !setElegibles.has(c.id)) continue;
        lista.push({
          id: c.id,
          nombre: c.nombre,
          codigoCarrera: c.codigoCarrera,
          universidadId: uId,
          universidadNombre: uniNombre,
          activa: c.activa,
        });
      }
    }
    return lista;
  }, [universidadesIds, carrerasPorUniversidad, mapaUniversidades, programaDetalle]);

  const mapaCarreras = useMemo(() => {
    const mapa = new Map<string, CarreraConUniversidad>();
    for (const c of carrerasDisponibles) {
      mapa.set(c.id, c);
    }
    return mapa;
  }, [carrerasDisponibles]);

  const programaSeleccionado = useMemo(
    () => programasDisponibles.find((p) => p.id === programaBecaId) ?? null,
    [programasDisponibles, programaBecaId],
  );

  const cuposDisponiblesPrograma = useMemo(
    () =>
      programaSeleccionado
        ? Math.max(0, programaSeleccionado.cupoTotal - programaSeleccionado.cuposOcupados)
        : null,
    [programaSeleccionado],
  );

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const p of programasDisponibles) {
      mapa.set(p.id, p.nombre);
    }
    for (const p of periodosDisponibles) {
      mapa.set(p.id, `${p.codigo} · ${p.nombre}`);
    }
    for (const u of universidadesDisponibles) {
      mapa.set(u.id, u.nombre);
    }
    for (const c of carrerasDisponibles) {
      mapa.set(c.id, c.nombre);
    }
    return mapa;
  }, [programasDisponibles, periodosDisponibles, universidadesDisponibles, carrerasDisponibles]);

  const universidadesNoAgregadas = useMemo(() => {
    const filtroElegibles = programaDetalle?.criteriosElegibilidad?.universidadesElegiblesIds;
    const setElegibles =
      filtroElegibles && filtroElegibles.length > 0 ? new Set(filtroElegibles) : null;
    return universidadesDisponibles.filter(
      (u) =>
        !universidadesIds.includes(u.id) &&
        u.estado === "ACTIVA" &&
        u.tieneConvenioVigente &&
        (!setElegibles || setElegibles.has(u.id)),
    );
  }, [universidadesDisponibles, universidadesIds, programaDetalle]);

  const carrerasNoAgregadas = useMemo(
    () => carrerasDisponibles.filter((c) => !carrerasIds.includes(c.id)),
    [carrerasDisponibles, carrerasIds],
  );

  function agregarUniversidad(id: string) {
    if (!id || universidadesIds.includes(id)) return;
    setUniversidadesIds((prev) => [...prev, id]);
    setUniversidadSelector("");
  }

  function quitarUniversidad(id: string) {
    const carrerasDeEsaUni = new Set((carrerasPorUniversidad[id] ?? []).map((c) => c.id));
    setUniversidadesIds((prev) => prev.filter((item) => item !== id));
    if (carrerasDeEsaUni.size > 0) {
      setCarrerasIds((prev) => prev.filter((cId) => !carrerasDeEsaUni.has(cId)));
    }
  }

  function agregarCarrera(id: string) {
    if (!id || carrerasIds.includes(id)) return;
    setCarrerasIds((prev) => [...prev, id]);
    setCarreraSelector("");
  }

  function quitarCarrera(id: string) {
    setCarrerasIds((prev) => prev.filter((item) => item !== id));
  }

  async function manejarSubmit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (bloqueado) return;

    setErrorValidacion(null);
    setErrorServidor(null);

    if (!programaBecaId) {
      setErrorValidacion("Debes seleccionar un Programa de Beca.");
      return;
    }
    if (!periodoAcademicoId) {
      setErrorValidacion("Debes seleccionar un Periodo Académico vigente o programado.");
      return;
    }
    if (!nombre.trim()) {
      setErrorValidacion("El nombre de la convocatoria es obligatorio.");
      return;
    }
    if (
      !fechaApertura ||
      !fechaCierre ||
      !fechaLimiteSubsanacion ||
      !fechaInicioEvaluacion ||
      !fechaCierreEvaluacion
    ) {
      setErrorValidacion("Debes completar todas las fechas del cronograma.");
      return;
    }

    if (cuposAsignados.trim() === "") {
      setErrorValidacion("Debes indicar la cantidad de cupos asignados.");
      return;
    }

    const cuposNum = Number.parseInt(cuposAsignados, 10);
    const promedioNum = Number.parseFloat(promedioMinimo);
    const edadMinNum = Number.parseInt(edadMinima, 10);
    const edadMaxNum = Number.parseInt(edadMaxima, 10);
    const topeIngresoNum = Number.parseFloat(topeIngresoFamiliar);

    if (!Number.isFinite(cuposNum) || cuposNum < 1) {
      setErrorValidacion("Los cupos asignados deben ser al menos 1.");
      return;
    }
    if (
      programaSeleccionado &&
      cuposDisponiblesPrograma !== null &&
      cuposNum > cuposDisponiblesPrograma
    ) {
      setErrorValidacion(
        `El programa "${programaSeleccionado.nombre}" solo tiene ${cuposDisponiblesPrograma} cupos disponibles y estás solicitando ${cuposNum}.`,
      );
      return;
    }
    if (fechaCierre <= fechaApertura) {
      setErrorValidacion(
        "La fecha de cierre de postulación debe ser posterior a la fecha de apertura.",
      );
      return;
    }
    if (fechaLimiteSubsanacion < fechaCierre) {
      setErrorValidacion(
        "La fecha límite de subsanación no puede ser anterior al cierre de postulación.",
      );
      return;
    }
    if (requiereRevisionDocumentalPrevia && fechaInicioEvaluacion < fechaCierre) {
      setErrorValidacion(
        "Con revisión documental previa, el inicio de evaluación no puede ser anterior al cierre de postulación.",
      );
      return;
    }
    if (!requiereRevisionDocumentalPrevia && fechaInicioEvaluacion < fechaApertura) {
      setErrorValidacion(
        "Sin revisión documental previa, el inicio de evaluación no puede ser anterior a la apertura.",
      );
      return;
    }
    if (fechaCierreEvaluacion <= fechaInicioEvaluacion) {
      setErrorValidacion(
        "El cierre de evaluación debe ser posterior al inicio de evaluación.",
      );
      return;
    }
    if (fechaCierreEvaluacion <= fechaLimiteSubsanacion) {
      setErrorValidacion(
        "El cierre de evaluación debe ser posterior al límite de subsanación documental.",
      );
      return;
    }
    if (!Number.isFinite(promedioNum) || promedioNum < 0 || promedioNum > 20) {
      setErrorValidacion("El promedio mínimo debe estar entre 0 y 20.");
      return;
    }
    if (
      !Number.isFinite(edadMinNum) ||
      !Number.isFinite(edadMaxNum) ||
      edadMinNum < 0 ||
      edadMaxNum > 120 ||
      edadMaxNum < edadMinNum
    ) {
      setErrorValidacion("Verifica el rango de edades permitidas.");
      return;
    }
    if (!Number.isFinite(topeIngresoNum) || topeIngresoNum < 0) {
      setErrorValidacion("El tope de ingreso familiar debe ser un monto válido.");
      return;
    }
    if (universidadesIds.length === 0) {
      setErrorValidacion("Debes seleccionar al menos una universidad aliada permitida.");
      return;
    }
    if (carrerasIds.length === 0) {
      setErrorValidacion("Debes seleccionar al menos una carrera permitida.");
      return;
    }

    const criteriosElegibilidad = {
      promedioMinimo: promedioNum,
      edadMinima: edadMinNum,
      edadMaxima: edadMaxNum,
      topeIngresoFamiliar: topeIngresoNum,
      universidadesPermitidasIds: universidadesIds,
      carrerasPermitidasIds: carrerasIds,
    };

    setGuardando(true);
    try {
      if (esEdicion && convocatoriaId) {
        const actualizada = await editarConvocatoria(convocatoriaId, {
          periodoAcademicoId,
          nombre: nombre.trim(),
          fechaApertura,
          fechaCierre,
          fechaLimiteSubsanacionDocumentos: fechaLimiteSubsanacion,
          fechaInicioEvaluacion,
          fechaCierreEvaluacion,
          requiereRevisionDocumentalPrevia,
          cuposAsignados: cuposNum,
          criteriosElegibilidad,
          versionEsperada: versionConvocatoria,
        });
        onGuardada(actualizada, false);
      } else {
        const periodoElegido = periodosDisponibles.find((p) => p.id === periodoAcademicoId);
        const codigoFinal =
          codigo.trim().toUpperCase() ||
          generarCodigoAutomatico(periodoElegido?.codigo, codigosExistentes);
        if (!codigoFinal) {
          setErrorValidacion("El código de la convocatoria es obligatorio.");
          return;
        }
        const creada = await crearConvocatoria({
          programaBecaId,
          periodoAcademicoId,
          codigo: codigoFinal,
          nombre: nombre.trim(),
          fechaApertura,
          fechaCierre,
          fechaLimiteSubsanacionDocumentos: fechaLimiteSubsanacion,
          fechaInicioEvaluacion,
          fechaCierreEvaluacion,
          requiereRevisionDocumentalPrevia,
          cuposAsignados: cuposNum,
          criteriosElegibilidad,
        });
        limpiarBorradorLocal(usuarioId);
        setBorradorRestaurado(false);
        onGuardada(creada, true);
      }
    } catch (error) {
      setErrorServidor(error);
    } finally {
      setGuardando(false);
    }
  }

  const tituloModal = !esEdicion
    ? "Nueva Convocatoria"
    : bloqueado
      ? `Detalle de Convocatoria${codigo ? ` · ${codigo}` : ""}`
      : `Editar Convocatoria${codigo ? ` · ${codigo}` : ""}`;

  const subtituloModal = !esEdicion
    ? "Define los datos del ciclo, cronograma, cupos y criterios de elegibilidad."
    : bloqueado
      ? "Vista de solo lectura de la configuración oficial del ciclo."
      : "Puedes ajustar todos los parámetros mientras la convocatoria permanezca en Borrador.";

  return (
    <Modal
      open={open}
      onClose={guardando ? () => undefined : onClose}
      title={tituloModal}
      subtitle={subtituloModal}
      eyebrow="Admisión · Convocatorias"
      maxWidthClass="max-w-3xl"
      footer={
        bloqueado ? (
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
          >
            Cerrar
          </button>
        ) : (
          <>
            <button
              type="button"
              onClick={onClose}
              disabled={guardando}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="convocatoria-form"
              disabled={guardando || cargandoDetalle}
              className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
            >
              {guardando
                ? "Guardando..."
                : esEdicion
                  ? "Guardar cambios"
                  : "Guardar borrador"}
            </button>
          </>
        )
      }
    >
      {cargandoDetalle ? (
        <div className="space-y-3">
          <Skeleton className="h-12 w-full" />
          <Skeleton className="h-24 w-full" />
          <Skeleton className="h-32 w-full" />
        </div>
      ) : errorCarga !== null ? (
        <ProblemAlert
          error={humanizarErrorServidor(errorCarga, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorCarga(null)}
        />
      ) : (
        <form id="convocatoria-form" noValidate onSubmit={manejarSubmit} className="space-y-5">
          {!esEdicion && borradorRestaurado && (
            <div
              role="status"
              className="flex flex-col gap-2 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-2.5 text-xs text-[#1E40AF] sm:flex-row sm:items-center sm:justify-between"
            >
              <div className="flex items-center gap-2">
                <RotateCcw className="h-3.5 w-3.5 shrink-0" />
                <span>Se restauró tu borrador guardado automáticamente.</span>
              </div>
              <button
                type="button"
                onClick={descartarBorrador}
                className="shrink-0 font-semibold text-[#1D4ED8] underline-offset-2 hover:underline"
              >
                Descartar borrador
              </button>
            </div>
          )}

          {bloqueado && (
            <div className="flex items-center justify-between gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#475569]">
              <div className="flex items-center gap-2">
                <Lock className="h-4 w-4 shrink-0 text-[#64748B]" />
                <span>
                  Configuración congelada. Solo las convocatorias en estado Borrador pueden
                  editarse.
                </span>
              </div>
              <Badge variant={estadoConvocatoria === "PUBLICADA" ? "success" : "neutral"}>
                {estadoConvocatoria.charAt(0) + estadoConvocatoria.slice(1).toLowerCase()}
              </Badge>
            </div>
          )}

          {errorValidacion && (
            <div
              role="alert"
              className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs font-medium text-[#991B1B]"
            >
              {errorValidacion}
            </div>
          )}

          <ProblemAlert
            error={humanizarErrorServidor(errorServidor, mapaNombresErrores)}
            ocultarMetadatosTecnicos
            onDismiss={() => setErrorServidor(null)}
          />

          {/* Datos generales */}
          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div className={esEdicion ? "sm:col-span-3" : "sm:col-span-2"}>
              <label
                htmlFor="conv-nombre"
                className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
              >
                Nombre de la convocatoria *
              </label>
              <input
                id="conv-nombre"
                type="text"
                value={nombre}
                onChange={(e) => setNombre(e.target.value)}
                disabled={bloqueado || guardando}
                maxLength={200}
                placeholder="Ej. Beca Excelencia STEM — Cohorte 2027-I"
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-65"
              />
            </div>

            {!esEdicion && (
              <div>
                <label
                  htmlFor="conv-codigo"
                  className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
                >
                  Código *
                </label>
                <input
                  id="conv-codigo"
                  type="text"
                  value={codigo}
                  onChange={(e) => {
                    setCodigoEditadoManualmente(true);
                    setCodigo(e.target.value.toUpperCase().replace(/[^A-Z0-9-]/g, "").slice(0, 40));
                  }}
                  disabled={bloqueado || guardando}
                  maxLength={40}
                  placeholder="Ej. CONV-2026-I-01"
                  className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] tabular-nums focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-65"
                />
                <p className="mt-1 text-[11px] text-[#64748B]">
                  Sugerido automáticamente; editable si ya existe.
                </p>
              </div>
            )}
          </div>

          <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
            <div>
              <label
                htmlFor="conv-programa"
                className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
              >
                Programa de Beca *
              </label>
              <select
                id="conv-programa"
                value={programaBecaId}
                onChange={(e) => setProgramaBecaId(e.target.value)}
                disabled={bloqueado || esEdicion || guardando}
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-65"
              >
                <option value="">Seleccionar programa...</option>
                {programasSeleccionables.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.nombre}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label
                htmlFor="conv-periodo"
                className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
              >
                Periodo Académico *
              </label>
              <select
                id="conv-periodo"
                value={periodoAcademicoId}
                onChange={(e) => setPeriodoAcademicoId(e.target.value)}
                disabled={bloqueado || guardando}
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-65"
              >
                <option value="">Seleccionar periodo...</option>
                {periodosSeleccionables.map((p) => (
                  <option key={p.id} value={p.id}>
                    {p.codigo} · {p.nombre}
                  </option>
                ))}
              </select>
            </div>

            <div>
              <label
                htmlFor="conv-cupos"
                className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
              >
                Cupos asignados *
              </label>
              <input
                id="conv-cupos"
                type="text"
                inputMode="numeric"
                maxLength={6}
                placeholder={
                  cuposDisponiblesPrograma !== null && cuposDisponiblesPrograma > 0
                    ? `Hasta ${cuposDisponiblesPrograma}`
                    : "Ej. 20"
                }
                value={cuposAsignados}
                onChange={(e) => setCuposAsignados(e.target.value.replace(/\D/g, "").slice(0, 6))}
                disabled={bloqueado || guardando}
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] tabular-nums focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-65"
              />
              {!bloqueado && programaSeleccionado && cuposDisponiblesPrograma !== null && (
                <p
                  className={`mt-1 text-[11px] font-medium tabular-nums ${
                    cuposDisponiblesPrograma === 0 ? "text-[#B91C1C]" : "text-[#64748B]"
                  }`}
                >
                  {cuposDisponiblesPrograma === 0
                    ? `El programa "${programaSeleccionado.nombre}" no tiene cupos disponibles en este momento.`
                    : `Máximo ${cuposDisponiblesPrograma} ${
                        cuposDisponiblesPrograma === 1 ? "cupo" : "cupos"
                      } según la disponibilidad de este programa.`}
                </p>
              )}
            </div>
          </div>

          {periodosSeleccionables.length === 0 && !bloqueado && (
            <div className="flex flex-col gap-2 rounded-lg border border-[#FDBA74] bg-[#FFF7ED] px-3.5 py-2.5 text-xs text-[#9A3412] sm:flex-row sm:items-center sm:justify-between">
              <p>
                No se encontraron periodos académicos vigentes o programados. Verifica el Calendario
                Académico e intenta nuevamente.
              </p>
              {onReintentarCatalogos && (
                <button
                  type="button"
                  onClick={onReintentarCatalogos}
                  disabled={cargandoCatalogos}
                  className="inline-flex shrink-0 items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-white px-2.5 py-1.5 font-semibold text-[#C2410C] hover:bg-[#FFEDD5]"
                >
                  <RefreshCw className={`h-3 w-3 ${cargandoCatalogos ? "animate-spin" : ""}`} />
                  Reintentar
                </button>
              )}
            </div>
          )}

          {/* Cronograma de 5 fechas */}
          <div className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
            <span className="block text-xs font-semibold uppercase tracking-wider text-[#475569]">
              Cronograma del ciclo
            </span>
            <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
              <div>
                <label
                  htmlFor="conv-apertura"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Apertura *
                </label>
                <input
                  id="conv-apertura"
                  type="date"
                  value={fechaApertura}
                  onChange={(e) => setFechaApertura(e.target.value)}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-cierre"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Cierre de postulación *
                </label>
                <input
                  id="conv-cierre"
                  type="date"
                  min={fechaApertura || undefined}
                  value={fechaCierre}
                  onChange={(e) => setFechaCierre(e.target.value)}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-subsanacion"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Límite de subsanación *
                </label>
                <input
                  id="conv-subsanacion"
                  type="date"
                  min={fechaCierre || fechaApertura || undefined}
                  value={fechaLimiteSubsanacion}
                  onChange={(e) => setFechaLimiteSubsanacion(e.target.value)}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-inicio-eval"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Inicio de evaluación *
                </label>
                <input
                  id="conv-inicio-eval"
                  type="date"
                  min={
                    (requiereRevisionDocumentalPrevia ? fechaCierre : fechaApertura) ||
                    undefined
                  }
                  value={fechaInicioEvaluacion}
                  onChange={(e) => setFechaInicioEvaluacion(e.target.value)}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-cierre-eval"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Cierre de evaluación *
                </label>
                <input
                  id="conv-cierre-eval"
                  type="date"
                  min={
                    (fechaInicioEvaluacion && fechaLimiteSubsanacion
                      ? fechaInicioEvaluacion > fechaLimiteSubsanacion
                        ? fechaInicioEvaluacion
                        : fechaLimiteSubsanacion
                      : fechaInicioEvaluacion || fechaLimiteSubsanacion || fechaCierre) ||
                    undefined
                  }
                  value={fechaCierreEvaluacion}
                  onChange={(e) => setFechaCierreEvaluacion(e.target.value)}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <label className="flex cursor-pointer items-center gap-2.5 self-end rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs text-[#0F172A]">
                <input
                  type="checkbox"
                  checked={requiereRevisionDocumentalPrevia}
                  onChange={(e) => setRequiereRevisionDocumentalPrevia(e.target.checked)}
                  disabled={bloqueado || guardando}
                  className="h-4 w-4 shrink-0 rounded border-[#CBD5E1] accent-[#F97316]"
                />
                <span className="font-medium">Requiere revisión documental previa</span>
              </label>
            </div>
          </div>

          {/* Criterios de elegibilidad */}
          <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
            <div className="flex items-center gap-2 text-xs font-semibold uppercase tracking-wider text-[#475569]">
              <SlidersHorizontal className="h-3.5 w-3.5 text-[#EA580C]" />
              <span>Criterios de elegibilidad</span>
            </div>

            <div className="grid grid-cols-2 gap-3 sm:grid-cols-4">
              <div>
                <label
                  htmlFor="conv-promedio"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Promedio mín. (0–20) *
                </label>
                <input
                  id="conv-promedio"
                  type="text"
                  inputMode="decimal"
                  value={promedioMinimo}
                  onChange={(e) => setPromedioMinimo(sanitizarMontoDecimal(e.target.value))}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-edad-min"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Edad mínima *
                </label>
                <input
                  id="conv-edad-min"
                  type="text"
                  inputMode="numeric"
                  maxLength={3}
                  value={edadMinima}
                  onChange={(e) => setEdadMinima(e.target.value.replace(/\D/g, "").slice(0, 3))}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-edad-max"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Edad máxima *
                </label>
                <input
                  id="conv-edad-max"
                  type="text"
                  inputMode="numeric"
                  maxLength={3}
                  value={edadMaxima}
                  onChange={(e) => setEdadMaxima(e.target.value.replace(/\D/g, "").slice(0, 3))}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>

              <div>
                <label
                  htmlFor="conv-tope-ingreso"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Tope ingreso familiar *
                </label>
                <input
                  id="conv-tope-ingreso"
                  type="text"
                  inputMode="decimal"
                  value={topeIngresoFamiliar}
                  onChange={(e) => setTopeIngresoFamiliar(sanitizarMontoDecimal(e.target.value))}
                  disabled={bloqueado || guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-65"
                />
              </div>
            </div>

            {/* Universidades permitidas */}
            <div className="space-y-2">
              <span className="block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                Universidades aliadas permitidas *
              </span>
              <div className="flex flex-wrap items-center gap-2">
                {universidadesIds.map((id, idx) => {
                  const uni = mapaUniversidades.get(id);
                  const etiqueta = uni
                    ? uni.nombre
                    : universidadesIds.length > 1
                      ? `Universidad aliada ${idx + 1}`
                      : "Universidad aliada";
                  return (
                    <span
                      key={id}
                      className="inline-flex items-center gap-1.5 rounded-full border border-[#FED7AA] bg-white px-2.5 py-1 text-xs font-medium text-[#0F172A]"
                    >
                      <span>{etiqueta}</span>
                      {!bloqueado && (
                        <button
                          type="button"
                          onClick={() => quitarUniversidad(id)}
                          aria-label={`Quitar ${etiqueta}`}
                          className="rounded-full text-[#64748B] hover:text-[#0F172A]"
                        >
                          <X className="h-3 w-3" />
                        </button>
                      )}
                    </span>
                  );
                })}

                {!bloqueado && universidadesNoAgregadas.length > 0 && (
                  <select
                    value={universidadSelector}
                    onChange={(e) => agregarUniversidad(e.target.value)}
                    disabled={guardando}
                    aria-label="Agregar universidad aliada"
                    className="rounded-full border border-[#FED7AA] bg-white px-3 py-1 text-xs font-medium text-[#C2410C] focus:border-[#F97316] focus:outline-none"
                  >
                    <option value="">+ Agregar universidad</option>
                    {universidadesNoAgregadas.map((u) => (
                      <option key={u.id} value={u.id}>
                        {u.nombre}
                      </option>
                    ))}
                  </select>
                )}
              </div>

              {universidadesDisponibles.length === 0 && !bloqueado && (
                <p className="text-xs text-[#9A3412]">
                  No se pudo cargar el catálogo de universidades aliadas. Verifica el servicio de
                  programas y pulsa Reintentar.
                </p>
              )}
            </div>

            {/* Carreras permitidas */}
            <div className="space-y-2">
              <span className="block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                Carreras elegibles permitidas *
              </span>
              <div className="flex flex-wrap items-center gap-2">
                {carrerasIds.map((id, idx) => {
                  const carrera = mapaCarreras.get(id);
                  const etiqueta = carrera
                    ? `${carrera.nombre} (${carrera.universidadNombre})`
                    : carrerasIds.length > 1
                      ? `Carrera elegible ${idx + 1}`
                      : "Carrera elegible";
                  return (
                    <span
                      key={id}
                      className="inline-flex items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-white px-2.5 py-1 text-xs font-medium text-[#0F172A]"
                    >
                      <span>{etiqueta}</span>
                      {!bloqueado && (
                        <button
                          type="button"
                          onClick={() => quitarCarrera(id)}
                          aria-label={`Quitar ${etiqueta}`}
                          className="rounded-full text-[#64748B] hover:text-[#0F172A]"
                        >
                          <X className="h-3 w-3" />
                        </button>
                      )}
                    </span>
                  );
                })}

                {!bloqueado && carrerasNoAgregadas.length > 0 && (
                  <select
                    value={carreraSelector}
                    onChange={(e) => agregarCarrera(e.target.value)}
                    disabled={guardando || cargandoCarreras}
                    aria-label="Agregar carrera elegible"
                    className="rounded-full border border-[#CBD5E1] bg-white px-3 py-1 text-xs font-medium text-[#334155] focus:border-[#F97316] focus:outline-none"
                  >
                    <option value="">
                      {cargandoCarreras ? "Cargando carreras..." : "+ Agregar carrera"}
                    </option>
                    {carrerasNoAgregadas.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.nombre} — {c.universidadNombre}
                      </option>
                    ))}
                  </select>
                )}
              </div>

              {universidadesIds.length === 0 && !bloqueado && (
                <p className="text-xs text-[#64748B]">
                  Selecciona primero una o más universidades aliadas para listar sus carreras.
                </p>
              )}
              {universidadesIds.length > 0 &&
                !cargandoCarreras &&
                carrerasDisponibles.length === 0 &&
                !bloqueado && (
                  <p className="text-xs text-[#9A3412]">
                    Las universidades seleccionadas no tienen carreras elegibles registradas.
                  </p>
                )}
            </div>
          </div>
        </form>
      )}
    </Modal>
  );
}
