"use client";

import { enlaceCartaOferta } from "@/lib/api/ms-becas/ofertas.service";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import {
  ArrowRight,
  CalendarClock,
  CheckCircle2,
  ClipboardList,
  ExternalLink,
  FileCheck2,
  FileUp,
  GraduationCap,
  History,
  Loader2,
  PauseCircle,
  Search,
  Upload,
} from "lucide-react";
import { useSession } from "next-auth/react";
import {
  CLASE_AREA_BECA,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
  SelectorPdfBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { cargarCompromiso, obtenerBeca } from "@/lib/api/ms-becas/becas.service";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import { obtenerMiHistorialBecario } from "@/lib/api/ms-becas/historial.service";
import {
  errorVisibleBeca,
  textoVisibleBeca,
  validarPdfBeca,
} from "@/lib/api/ms-becas/http";
import { solicitarPausa } from "@/lib/api/ms-becas/pausas.service";
import { solicitarRenovacion } from "@/lib/api/ms-becas/renovaciones.service";
import { registrarReporteAcademico } from "@/lib/api/ms-becas/reportes-academicos.service";
import type {
  BecaDto,
  EstadoMatricula,
  HechoHistorialAuditoriaDto,
  TipoPausa,
} from "@/lib/api/ms-becas/types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { ApiProblemError } from "@/lib/api/problem-details";
import { tienePermiso } from "@/lib/auth/permissions";
import { esBecarioEnRoles } from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

type ModalBecario =
  | "detalle"
  | "compromiso"
  | "renovacion"
  | "pausa"
  | "reporte-academico"
  | null;

interface TarjetaBecaPropia {
  becaId: string;
  detalle: BecaDto | null;
  respaldoHistorial: HechoHistorialAuditoriaDto | null;
}

const OPCIONES_MATRICULA: Array<{ value: EstadoMatricula; label: string }> = [
  { value: "MATRICULADO", label: "Matriculado" },
  { value: "NO_MATRICULADO", label: "No matriculado" },
  { value: "RETIRADO", label: "Retirado" },
];

function esErrorProhibido(error: unknown): boolean {
  return error instanceof ApiProblemError && error.status === 403;
}

function parseNumero(valor: string, etiqueta: string): number {
  const limpio = valor.trim();
  const numero = Number(limpio);
  if (!limpio || !Number.isFinite(numero)) {
    throw new Error(`${etiqueta} debe ser un número válido.`);
  }
  return numero;
}

function parseEnteroNoNegativo(valor: string, etiqueta: string): number {
  const numero = parseNumero(valor, etiqueta);
  if (!Number.isInteger(numero) || numero < 0) {
    throw new Error(`${etiqueta} debe ser un número entero mayor o igual a cero.`);
  }
  return numero;
}

export function MisBecasView() {
  const { data: session, status: sessionStatus } = useSession();
  const rolesFuncionales = useMemo(
    () => obtenerRolesFuncionales(session?.user?.roles ?? []),
    [session?.user?.roles],
  );
  const permissions = useMemo(
    () => session?.user?.permissions ?? [],
    [session?.user?.permissions],
  );
  const esBecario = useMemo(() => esBecarioEnRoles(rolesFuncionales), [rolesFuncionales]);
  const puedeConsultarMiHistorial =
    esBecario || tienePermiso(permissions, "historial:leer_propio");

  const [cargando, setCargando] = useState(true);
  const [tarjetas, setTarjetas] = useState<TarjetaBecaPropia[]>([]);
  const [hechosHistorial, setHechosHistorial] = useState<HechoHistorialAuditoriaDto[]>([]);
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [errorVista, setErrorVista] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Consulta puntual opcional por identificador
  const [mostrarBuscador, setMostrarBuscador] = useState(false);
  const [becaIdInput, setBecaIdInput] = useState("");
  const [buscandoBeca, setBuscandoBeca] = useState(false);
  const [errorBusqueda, setErrorBusqueda] = useState<string | null>(null);

  // Modales propios del becario
  const [modalActivo, setModalActivo] = useState<ModalBecario>(null);
  const [becaSeleccionada, setBecaSeleccionada] = useState<BecaDto | null>(null);
  const [procesando, setProcesando] = useState(false);
  const [errorModal, setErrorModal] = useState<unknown>(null);

  // Formulario compromiso
  const [archivoCompromiso, setArchivoCompromiso] = useState<File | null>(null);

  // Formulario renovación
  const [periodoRenovacionId, setPeriodoRenovacionId] = useState("");
  const [montoRenovacion, setMontoRenovacion] = useState("");

  // Formulario pausa
  const [tipoPausa, setTipoPausa] = useState<TipoPausa>("PAUSA");
  const [motivoPausa, setMotivoPausa] = useState("");
  const [fechaInicioPausa, setFechaInicioPausa] = useState("");
  const [fechaFinPausa, setFechaFinPausa] = useState("");
  const [duracionPausa, setDuracionPausa] = useState("1");
  const [archivoPausa, setArchivoPausa] = useState<File | null>(null);

  // Formulario reporte académico
  const [periodoReporteId, setPeriodoReporteId] = useState("");
  const [universidadReporteId, setUniversidadReporteId] = useState("");
  const [promedioPeriodo, setPromedioPeriodo] = useState("");
  const [materiasAprobadas, setMateriasAprobadas] = useState("");
  const [materiasReprobadas, setMateriasReprobadas] = useState("");
  const [materiasCursando, setMateriasCursando] = useState("");
  const [creditosAprobados, setCreditosAprobados] = useState("");
  const [estadoMatricula, setEstadoMatricula] = useState<EstadoMatricula>("MATRICULADO");
  const [horasServicio, setHorasServicio] = useState("");
  const [archivoReporte, setArchivoReporte] = useState<File | null>(null);

  const cargarMisBecas = useCallback(async () => {
    if (sessionStatus === "loading") {
      return;
    }

    setCargando(true);
    setErrorVista(null);

    const becaIdParam =
      typeof window !== "undefined"
        ? new URLSearchParams(window.location.search).get("becaId")?.trim() || null
        : null;

    const [programasRes, historialRes] = await Promise.allSettled([
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      puedeConsultarMiHistorial
        ? obtenerMiHistorialBecario({ pagina: 1, tamanoPagina: 100 })
        : Promise.resolve(null),
    ]);

    if (programasRes.status === "fulfilled") {
      setProgramas(programasRes.value.items ?? []);
    }

    const hechosPorBeca = new Map<string, HechoHistorialAuditoriaDto>();
    const idsDescubiertos = new Set<string>();

    if (historialRes.status === "fulfilled" && historialRes.value) {
      const elementos = historialRes.value.elementos ?? [];
      setHechosHistorial(elementos);
      for (const hecho of elementos) {
        if (hecho.becaId) {
          idsDescubiertos.add(hecho.becaId);
          if (!hechosPorBeca.has(hecho.becaId)) {
            hechosPorBeca.set(hecho.becaId, hecho);
          }
        }
      }
    } else if (historialRes.status === "rejected") {
      setHechosHistorial([]);
      // Si ms-aud devuelve 403 (p. ej. postulante sin permiso historial:leer_propio),
      // se degrada limpiamente a estado vacío sin mostrar banner rojo.
      if (!esErrorProhibido(historialRes.reason)) {
        setErrorVista(errorVisibleBeca(historialRes.reason));
      }
    } else {
      setHechosHistorial([]);
    }

    if (becaIdParam && esGuidValido(becaIdParam)) {
      idsDescubiertos.add(becaIdParam);
      setBecaIdInput(becaIdParam);
    }

    const listaIds = Array.from(idsDescubiertos);
    if (listaIds.length === 0) {
      setTarjetas([]);
      setCargando(false);
      return;
    }

    const detallesRes = await Promise.allSettled(listaIds.map((id) => obtenerBeca(id)));
    const nuevasTarjetas: TarjetaBecaPropia[] = [];

    detallesRes.forEach((res, indice) => {
      const id = listaIds[indice];
      if (!id) return;
      const respaldo = hechosPorBeca.get(id) ?? null;

      if (res.status === "fulfilled") {
        nuevasTarjetas.push({
          becaId: id,
          detalle: res.value,
          respaldoHistorial: respaldo,
        });
      } else if (respaldo) {
        nuevasTarjetas.push({
          becaId: id,
          detalle: null,
          respaldoHistorial: respaldo,
        });
      } else if (becaIdParam === id) {
        setErrorVista(errorVisibleBeca(res.reason));
      }
    });

    setTarjetas(nuevasTarjetas);
    setCargando(false);
  }, [sessionStatus, puedeConsultarMiHistorial]);

  useEffect(() => {
    void cargarMisBecas();
  }, [cargarMisBecas]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [programas]);

  async function manejarConsultaPuntual(event: FormEvent) {
    event.preventDefault();
    const limpio = becaIdInput.trim();
    if (!esGuidValido(limpio)) {
      setErrorBusqueda("Ingresa un identificador de beca válido (UUID).");
      return;
    }

    setBuscandoBeca(true);
    setErrorBusqueda(null);
    setErrorVista(null);
    try {
      const data = await obtenerBeca(limpio);
      setTarjetas((prev) => {
        const resto = prev.filter((item) => item.becaId !== data.becaId);
        const previo = prev.find((item) => item.becaId === data.becaId);
        return [
          {
            becaId: data.becaId,
            detalle: data,
            respaldoHistorial: previo?.respaldoHistorial ?? null,
          },
          ...resto,
        ];
      });
      setMensajeExito(`Se cargó el detalle de tu beca ${data.codigoBeca || truncarGuid(data.becaId)}.`);
    } catch (err) {
      setErrorVista(errorVisibleBeca(err));
    } finally {
      setBuscandoBeca(false);
    }
  }

  function abrirModal(tipo: ModalBecario, beca: BecaDto) {
    setBecaSeleccionada(beca);
    setModalActivo(tipo);
    setErrorModal(null);
    setArchivoCompromiso(null);
    setPeriodoRenovacionId(beca.periodoVigenteActualId ?? "");
    setMontoRenovacion(
      beca.montoComprometidoPeriodoActual > 0
        ? String(beca.montoComprometidoPeriodoActual)
        : "",
    );
    setTipoPausa("PAUSA");
    setMotivoPausa("");
    setFechaInicioPausa("");
    setFechaFinPausa("");
    setDuracionPausa("1");
    setArchivoPausa(null);
    setPeriodoReporteId(beca.periodoVigenteActualId ?? "");
    setUniversidadReporteId("");
    setPromedioPeriodo("");
    setMateriasAprobadas("");
    setMateriasReprobadas("");
    setMateriasCursando("");
    setCreditosAprobados("");
    setEstadoMatricula("MATRICULADO");
    setHorasServicio("");
    setArchivoReporte(null);
  }

  async function manejarAccionModal(event: FormEvent) {
    event.preventDefault();
    if (!becaSeleccionada || !modalActivo || modalActivo === "detalle") return;

    setErrorModal(null);
    setProcesando(true);
    try {
      if (modalActivo === "compromiso") {
        if (!archivoCompromiso) {
          throw new Error("Selecciona el compromiso firmado en PDF.");
        }
        const errorPdf = await validarPdfBeca(archivoCompromiso);
        if (errorPdf) {
          throw new Error(errorPdf);
        }
        const res = await cargarCompromiso(becaSeleccionada.becaId, archivoCompromiso);
        setMensajeExito(
          `Compromiso cargado correctamente (intento ${res.numeroIntentoCarga}). Estado: ${etiquetaCodigo(res.estado)}.`,
        );
      } else if (modalActivo === "renovacion") {
        const periodo = periodoRenovacionId.trim();
        const monto = parseNumero(montoRenovacion, "Monto solicitado");
        if (!esGuidValido(periodo)) {
          throw new Error("Ingresa un identificador de período académico válido (UUID).");
        }
        if (monto <= 0) {
          throw new Error("El monto solicitado debe ser mayor a cero.");
        }
        const res = await solicitarRenovacion(becaSeleccionada.becaId, {
          periodoSolicitadoId: periodo,
          montoSolicitado: monto,
        });
        setMensajeExito(
          `Solicitud de renovación registrada (${truncarGuid(res.id)}). Estado: ${etiquetaCodigo(res.estado)}.`,
        );
      } else if (modalActivo === "pausa") {
        const motivo = motivoPausa.trim();
        const periodos = parseEnteroNoNegativo(duracionPausa, "Duración en períodos");
        if (motivo.length < 10) {
          throw new Error("El motivo de la pausa debe tener al menos 10 caracteres.");
        }
        if (!fechaInicioPausa || !fechaFinPausa) {
          throw new Error("Indica las fechas de inicio y fin estimada de la pausa.");
        }
        if (fechaFinPausa < fechaInicioPausa) {
          throw new Error("La fecha de fin estimada no puede ser anterior al inicio.");
        }
        if (periodos <= 0) {
          throw new Error("La duración solicitada debe ser al menos 1 período.");
        }
        if (!archivoPausa) {
          throw new Error("Adjunta el soporte de la solicitud en PDF.");
        }
        const errorPdf = await validarPdfBeca(archivoPausa);
        if (errorPdf) {
          throw new Error(errorPdf);
        }
        const res = await solicitarPausa(becaSeleccionada.becaId, {
          tipoPausa,
          motivo,
          fechaInicio: fechaInicioPausa,
          fechaFinEstimada: fechaFinPausa,
          duracionPeriodosSolicitada: periodos,
          archivo: archivoPausa,
        });
        setMensajeExito(
          `Solicitud de pausa enviada correctamente (${res.numeroSolicitud}).`,
        );
      } else if (modalActivo === "reporte-academico") {
        const periodo = periodoReporteId.trim();
        const universidad = universidadReporteId.trim();
        if (!esGuidValido(periodo)) {
          throw new Error("Ingresa un identificador de período académico válido (UUID).");
        }
        if (!esGuidValido(universidad)) {
          throw new Error("Ingresa un identificador de universidad aliada válido (UUID).");
        }
        const promedio = parseNumero(promedioPeriodo, "Promedio del período");
        if (promedio < 0 || promedio > 20) {
          throw new Error("El promedio del período debe estar entre 0 y 20.");
        }
        const aprobadas = parseEnteroNoNegativo(materiasAprobadas, "Materias aprobadas");
        const reprobadas = parseEnteroNoNegativo(materiasReprobadas, "Materias reprobadas");
        const cursando = parseEnteroNoNegativo(materiasCursando, "Materias en curso");
        const creditos = parseEnteroNoNegativo(creditosAprobados, "Créditos aprobados");
        if (creditos > 0 && aprobadas === 0) {
          throw new Error("No se pueden informar créditos aprobados sin materias aprobadas.");
        }
        if (cursando > 0 && estadoMatricula !== "MATRICULADO") {
          throw new Error("Solo un estudiante matriculado puede tener materias en curso.");
        }
        if (!archivoReporte) {
          throw new Error("Adjunta el comprobante de notas en PDF.");
        }
        const errorPdf = await validarPdfBeca(archivoReporte);
        if (errorPdf) {
          throw new Error(errorPdf);
        }
        const horas = horasServicio.trim()
          ? parseEnteroNoNegativo(horasServicio, "Horas de servicio")
          : null;

        const res = await registrarReporteAcademico(becaSeleccionada.becaId, {
          periodoAcademicoId: periodo,
          universidadAliadaId: universidad,
          promedioPeriodo: promedio,
          materiasAprobadas: aprobadas,
          materiasReprobadas: reprobadas,
          materiasCursando: cursando,
          creditosAprobados: creditos,
          estadoMatricula,
          horasServicioCumplidas: horas,
          archivo: archivoReporte,
        });
        setMensajeExito(
          `Reporte académico registrado correctamente (${truncarGuid(res.id)}).`,
        );
      }

      setModalActivo(null);
      await cargarMisBecas();
    } catch (err) {
      setErrorModal(errorVisibleBeca(err));
    } finally {
      setProcesando(false);
    }
  }

  return (
    <div className="mx-auto max-w-[1140px] space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mis Becas
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            Consulta el estado de tus becas otorgadas, condiciones de cobertura, historial y
            gestiones propias.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => setMostrarBuscador((prev) => !prev)}
            className="inline-flex h-10 shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-sm font-semibold text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC]"
          >
            <Search className="h-4 w-4 text-[#64748B]" />
            <span>Consultar por código</span>
          </button>
          <Link
            href="/mis-ofertas"
            className="inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
          >
            <ClipboardList className="h-4 w-4" />
            <span>Ver mis ofertas</span>
          </Link>
        </div>
      </div>

      {mostrarBuscador && (
        <form
          onSubmit={manejarConsultaPuntual}
          className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-[0_1px_3px_rgba(15,23,42,0.03)]"
        >
          <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
            <div className="flex-1">
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mis-becas-id-input">
                Identificador de tu beca (UUID recibido en tu notificación)
              </label>
              <input
                id="mis-becas-id-input"
                type="text"
                value={becaIdInput}
                onChange={(e) => {
                  setBecaIdInput(e.target.value);
                  setErrorBusqueda(null);
                }}
                placeholder="Ej. 01950000-0000-7000-8000-000000000001"
                className={`${CLASE_CAMPO_BECA} font-mono`}
              />
              {errorBusqueda && (
                <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorBusqueda}</p>
              )}
            </div>
            <button type="submit" disabled={buscandoBeca} className={CLASE_BOTON_PRIMARIO}>
              {buscandoBeca && <Loader2 className="h-4 w-4 animate-spin" />}
              <span>Buscar beca</span>
            </button>
          </div>
        </form>
      )}

      {mensajeExito && (
        <div className="flex items-center justify-between gap-2 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <span className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            <span>{mensajeExito}</span>
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold underline"
          >
            Ocultar
          </button>
        </div>
      )}

      {errorVista ? (
        <ProblemAlert
          error={errorVista}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorVista(null)}
        />
      ) : null}

      {cargando ? (
        <div className="space-y-4">
          <Skeleton className="h-36 rounded-xl" />
          <Skeleton className="h-28 rounded-xl" />
        </div>
      ) : tarjetas.length === 0 ? (
        <EmptyState
          icon={<GraduationCap className="h-5 w-5" />}
          title="Aún no tienes becas otorgadas"
          description="Cuando aceptes una oferta de beca, aquí podrás ver tus condiciones de cobertura, cargar tu compromiso firmado y gestionar tus renovaciones o reportes."
          action={
            <div className="flex flex-wrap items-center justify-center gap-2">
              <Link
                href="/mis-ofertas"
                className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C]"
              >
                <span>Revisar mis ofertas</span>
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
              <Link
                href="/convocatorias-abiertas"
                className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
              >
                <span>Explorar convocatorias</span>
              </Link>
            </div>
          }
        />
      ) : (
        <div className="space-y-8">
          <section className="space-y-3">
            <h2 className="text-base font-bold text-[#0F172A]">
              Becas registradas ({tarjetas.length})
            </h2>

            <div className="space-y-4">
              {tarjetas.map(({ becaId, detalle, respaldoHistorial }) => {
                const programaId = detalle?.programaBecaId ?? respaldoHistorial?.programaBecaId;
                const nombrePrograma =
                  detalle?.nombrePrograma ??
                  (programaId ? mapaProgramas.get(programaId) : undefined) ??
                  "Programa de beca";
                const estadoActual =
                  detalle?.estado ?? respaldoHistorial?.estadoNuevo ?? "OTORGADA";
                const compromiso = detalle?.compromiso ?? null;
                const puedeCargarCompromiso =
                  Boolean(detalle) &&
                  esBecario &&
                  (compromiso === null ||
                    compromiso.estado === "PENDIENTE_CARGA" ||
                    compromiso.estado === "RECHAZADO");

                return (
                  <article
                    key={becaId}
                    className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)] transition-shadow hover:shadow-[0_4px_10px_rgba(15,23,42,0.05)]"
                  >
                    <div className="flex flex-col gap-4 lg:flex-row lg:items-start lg:justify-between">
                      <div className="min-w-0 flex-1 space-y-2">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="rounded bg-[#F1F5F9] px-2 py-0.5 text-[11px] font-semibold tracking-wide text-[#475569]">
                            {detalle?.codigoBeca || `Beca ${truncarGuid(becaId)}`}
                          </span>
                          <Badge variant={varianteEstado(estadoActual)} dot>
                            {etiquetaCodigo(estadoActual)}
                          </Badge>
                          {compromiso && (
                            <Badge variant={varianteEstado(compromiso.estado)}>
                              Compromiso: {etiquetaCodigo(compromiso.estado)}
                            </Badge>
                          )}
                        </div>

                        <h3 className="text-base font-bold text-[#0F172A]">{nombrePrograma}</h3>

                        {detalle ? (
                          <div className="grid gap-2 pt-1 text-xs text-[#475569] sm:grid-cols-2 lg:grid-cols-4">
                            <div>
                              <span className="text-[#64748B]">Avance: </span>
                              <strong className="text-[#0F172A]">
                                {detalle.periodosCursados} de {detalle.duracionTotalPeriodos}{" "}
                                períodos
                              </strong>
                            </div>
                            <div>
                              <span className="text-[#64748B]">Comprometido: </span>
                              <strong className="text-[#0F172A]">
                                {formatearMonedaUsd(detalle.montoComprometidoPeriodoActual)}
                              </strong>
                            </div>
                            <div>
                              <span className="text-[#64748B]">Cobertura: </span>
                              <strong className="text-[#0F172A]">
                                {etiquetaCodigo(detalle.coberturaAplicada.modalidad)} (
                                {detalle.coberturaAplicada.porcentajeCobertura}%)
                              </strong>
                            </div>
                            <div>
                              <span className="text-[#64748B]">Desembolso: </span>
                              <strong className="text-[#0F172A]">
                                {detalle.habilitadaParaDesembolso ? "Habilitado" : "Pendiente"}
                              </strong>
                            </div>
                          </div>
                        ) : (
                          <p className="text-xs text-[#64748B]">
                            Último movimiento registrado el{" "}
                            {formatearFechaHora(respaldoHistorial?.fechaHecho)}. El detalle
                            completo se mostrará cuando el servicio de becas responda.
                          </p>
                        )}
                      </div>

                      {detalle && (
                        <div className="flex shrink-0 flex-wrap items-center gap-2">
                          <button
                            type="button"
                            onClick={() => abrirModal("detalle", detalle)}
                            className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                          >
                            <FileCheck2 className="h-3.5 w-3.5 text-[#64748B]" />
                            <span>Ver detalle</span>
                          </button>

                          {puedeCargarCompromiso && (
                            <button
                              type="button"
                              onClick={() => abrirModal("compromiso", detalle)}
                              className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                            >
                              <Upload className="h-3.5 w-3.5" />
                              <span>Cargar compromiso</span>
                            </button>
                          )}

                          {esBecario && detalle.estado === "ACTIVA" && (
                            <>
                              <button
                                type="button"
                                onClick={() => abrirModal("renovacion", detalle)}
                                className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC]"
                              >
                                <CalendarClock className="h-3.5 w-3.5" />
                                <span>Solicitar renovación</span>
                              </button>
                              <button
                                type="button"
                                onClick={() => abrirModal("pausa", detalle)}
                                className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC]"
                              >
                                <PauseCircle className="h-3.5 w-3.5" />
                                <span>Solicitar pausa</span>
                              </button>
                              <button
                                type="button"
                                onClick={() => abrirModal("reporte-academico", detalle)}
                                className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC]"
                              >
                                <FileUp className="h-3.5 w-3.5" />
                                <span>Reporte académico</span>
                              </button>
                            </>
                          )}
                        </div>
                      )}
                    </div>
                  </article>
                );
              })}
            </div>
          </section>

          {hechosHistorial.length > 0 && (
            <section className="space-y-3">
              <div className="flex items-center gap-2">
                <History className="h-4 w-4 text-[#F97316]" />
                <h2 className="text-base font-bold text-[#0F172A]">
                  Mi historial de becas ({hechosHistorial.length})
                </h2>
              </div>

              <div className="divide-y divide-[#F1F5F9] rounded-xl border border-[#E2E8F0] bg-white shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
                {hechosHistorial.slice(0, 15).map((hecho, indice) => (
                  <div
                    key={`${hecho.entidadReferenciaId}-${hecho.fechaHecho}-${indice}`}
                    className="flex flex-col gap-1 px-5 py-3.5 text-xs sm:flex-row sm:items-center sm:justify-between"
                  >
                    <div className="space-y-0.5">
                      <div className="flex flex-wrap items-center gap-2">
                        <span className="font-semibold text-[#0F172A]">
                          {etiquetaCodigo(hecho.tipoEntidad)}
                        </span>
                        <Badge variant={varianteEstado(hecho.estadoNuevo)}>
                          {etiquetaCodigo(hecho.estadoNuevo)}
                        </Badge>
                        <span className="text-[#64748B]">
                          {mapaProgramas.get(hecho.programaBecaId) ?? "Programa de beca"}
                        </span>
                      </div>
                      {hecho.motivoJustificado && (
                        <p className="text-[#475569]">
                          {textoVisibleBeca(hecho.motivoJustificado)}
                        </p>
                      )}
                    </div>
                    <span className="shrink-0 text-[11px] text-[#64748B]">
                      {formatearFechaHora(hecho.fechaHecho)}
                    </span>
                  </div>
                ))}
              </div>
            </section>
          )}
        </div>
      )}

      {/* Modal: Detalle de beca */}
      <Modal
        open={modalActivo === "detalle" && becaSeleccionada !== null}
        onClose={() => setModalActivo(null)}
        eyebrow="Detalle de beca"
        title={becaSeleccionada?.codigoBeca || "Detalle de tu beca"}
        subtitle={
          becaSeleccionada
            ? (becaSeleccionada.nombrePrograma ??
              mapaProgramas.get(becaSeleccionada.programaBecaId) ??
              "Programa de beca")
            : undefined
        }
        maxWidthClass="max-w-2xl"
        footer={
          <button
            type="button"
            onClick={() => setModalActivo(null)}
            className={CLASE_BOTON_SECUNDARIO}
          >
            Cerrar
          </button>
        }
      >
        {becaSeleccionada && (
          <div className="space-y-4 text-xs">
            <div className="grid gap-3 sm:grid-cols-2">
              <DatoResumenBeca label="Estado">
                <Badge variant={varianteEstado(becaSeleccionada.estado)} dot>
                  {etiquetaCodigo(becaSeleccionada.estado)}
                </Badge>
              </DatoResumenBeca>
              <DatoResumenBeca label="Avance">
                {becaSeleccionada.periodosCursados} de {becaSeleccionada.duracionTotalPeriodos}{" "}
                períodos
              </DatoResumenBeca>
              <DatoResumenBeca label="Monto comprometido del período">
                {formatearMonedaUsd(becaSeleccionada.montoComprometidoPeriodoActual)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Monto desembolsado del período">
                {formatearMonedaUsd(becaSeleccionada.montoDesembolsadoPeriodoActual)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Fecha de otorgamiento">
                {formatearFecha(becaSeleccionada.fechaOtorgamiento)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Fecha de activación">
                {formatearFecha(becaSeleccionada.fechaActivacion)}
              </DatoResumenBeca>
            </div>

            {becaSeleccionada.oferta && (
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 space-y-2">
                <div className="flex items-center justify-between gap-2">
                  <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    Condiciones de permanencia
                  </p>
                  {becaSeleccionada.oferta.urlCartaPdf && (
                    <a
                      href={enlaceCartaOferta(becaSeleccionada.oferta.urlCartaPdf)}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1 font-semibold text-[#EA580C] hover:underline"
                    >
                      <ExternalLink className="h-3.5 w-3.5" />
                      Ver carta de oferta
                    </a>
                  )}
                </div>
                <div className="grid gap-2 sm:grid-cols-2">
                  <span>
                    Promedio mínimo:{" "}
                    <strong>
                      {becaSeleccionada.oferta.condicionesSnapshot.promedioMinimoRenovacion}
                    </strong>
                  </span>
                  <span>
                    Materias mínimas aprobadas:{" "}
                    <strong>
                      {becaSeleccionada.oferta.condicionesSnapshot.materiasMinimasAprobadas}
                    </strong>
                  </span>
                  <span>
                    Máximo materias reprobadas:{" "}
                    <strong>
                      {becaSeleccionada.oferta.condicionesSnapshot.maximoMateriasReprobadas}
                    </strong>
                  </span>
                  <span>
                    Horas de servicio:{" "}
                    <strong>
                      {becaSeleccionada.oferta.condicionesSnapshot.horasServicioPorPeriodo}
                    </strong>
                  </span>
                </div>
              </div>
            )}

            {becaSeleccionada.compromiso && (
              <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 space-y-2">
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    Compromiso del becario
                  </p>
                  <div className="flex items-center gap-2">
                    {becaSeleccionada.compromiso.urlPlantillaGenerada && (
                      <a
                        href={becaSeleccionada.compromiso.urlPlantillaGenerada}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex items-center gap-1 font-semibold text-[#0F172A] hover:underline"
                      >
                        <ExternalLink className="h-3.5 w-3.5" />
                        Plantilla
                      </a>
                    )}
                    {becaSeleccionada.compromiso.urlPdfFirmado && (
                      <a
                        href={becaSeleccionada.compromiso.urlPdfFirmado}
                        target="_blank"
                        rel="noopener noreferrer"
                        className="inline-flex items-center gap-1 font-semibold text-[#EA580C] hover:underline"
                      >
                        <ExternalLink className="h-3.5 w-3.5" />
                        PDF firmado
                      </a>
                    )}
                  </div>
                </div>
                <p className="text-[#475569]">
                  Estado:{" "}
                  <strong>{etiquetaCodigo(becaSeleccionada.compromiso.estado)}</strong> · Intento{" "}
                  {becaSeleccionada.compromiso.numeroIntentoCarga}
                </p>
                {becaSeleccionada.compromiso.observacionesRevision && (
                  <p className="text-[#64748B]">
                    Observaciones:{" "}
                    {textoVisibleBeca(becaSeleccionada.compromiso.observacionesRevision)}
                  </p>
                )}
              </div>
            )}
          </div>
        )}
      </Modal>

      {/* Modal: Cargar compromiso */}
      <Modal
        open={modalActivo === "compromiso" && becaSeleccionada !== null}
        onClose={() => !procesando && setModalActivo(null)}
        eyebrow="Compromiso del becario"
        title="Cargar compromiso firmado"
        subtitle={becaSeleccionada?.codigoBeca}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={procesando}
              onClick={() => setModalActivo(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-mi-compromiso"
              disabled={procesando || !archivoCompromiso}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              <span>Subir compromiso</span>
            </button>
          </>
        }
      >
        <form id="form-mi-compromiso" onSubmit={manejarAccionModal} className="space-y-4">
          {Boolean(errorModal) && (
            <ProblemAlert error={errorModal} onDismiss={() => setErrorModal(null)} />
          )}
          <SelectorPdfBeca
            label="Documento de compromiso firmado (PDF)"
            archivo={archivoCompromiso}
            onCambiar={setArchivoCompromiso}
            helperText="Sube el documento firmado en formato PDF (máximo 5 MB)."
          />
        </form>
      </Modal>

      {/* Modal: Solicitar renovación */}
      <Modal
        open={modalActivo === "renovacion" && becaSeleccionada !== null}
        onClose={() => !procesando && setModalActivo(null)}
        eyebrow="Renovación de beca"
        title="Solicitar renovación"
        subtitle={becaSeleccionada?.codigoBeca}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={procesando}
              onClick={() => setModalActivo(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-mi-renovacion"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              <span>Enviar solicitud</span>
            </button>
          </>
        }
      >
        <form id="form-mi-renovacion" onSubmit={manejarAccionModal} className="space-y-4">
          {Boolean(errorModal) && (
            <ProblemAlert error={errorModal} onDismiss={() => setErrorModal(null)} />
          )}
          <div>
            <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-renovacion-periodo">
              Identificador del período solicitado (UUID)
            </label>
            <input
              id="mi-renovacion-periodo"
              type="text"
              value={periodoRenovacionId}
              onChange={(e) => setPeriodoRenovacionId(e.target.value)}
              className={`${CLASE_CAMPO_BECA} font-mono`}
              required
            />
          </div>
          <div>
            <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-renovacion-monto">
              Monto solicitado (USD)
            </label>
            <input
              id="mi-renovacion-monto"
              type="number"
              step="0.01"
              min="0.01"
              value={montoRenovacion}
              onChange={(e) => setMontoRenovacion(e.target.value)}
              className={CLASE_CAMPO_BECA}
              required
            />
          </div>
        </form>
      </Modal>

      {/* Modal: Solicitar pausa */}
      <Modal
        open={modalActivo === "pausa" && becaSeleccionada !== null}
        onClose={() => !procesando && setModalActivo(null)}
        eyebrow="Pausa o aplazamiento"
        title="Solicitar pausa de beca"
        subtitle={becaSeleccionada?.codigoBeca}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={procesando}
              onClick={() => setModalActivo(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-mi-pausa"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              <span>Enviar solicitud</span>
            </button>
          </>
        }
      >
        <form id="form-mi-pausa" onSubmit={manejarAccionModal} className="space-y-3">
          {Boolean(errorModal) && (
            <ProblemAlert error={errorModal} onDismiss={() => setErrorModal(null)} />
          )}
          <div className="grid gap-3 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-pausa-tipo">
                Tipo
              </label>
              <select
                id="mi-pausa-tipo"
                value={tipoPausa}
                onChange={(e) => setTipoPausa(e.target.value as TipoPausa)}
                className={CLASE_CAMPO_BECA}
              >
                <option value="PAUSA">Pausa</option>
                <option value="APLAZAMIENTO">Aplazamiento</option>
              </select>
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-pausa-duracion">
                Duración (períodos)
              </label>
              <input
                id="mi-pausa-duracion"
                type="number"
                min="1"
                value={duracionPausa}
                onChange={(e) => setDuracionPausa(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-pausa-inicio">
                Fecha de inicio
              </label>
              <input
                id="mi-pausa-inicio"
                type="date"
                value={fechaInicioPausa}
                onChange={(e) => setFechaInicioPausa(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-pausa-fin">
                Fecha fin estimada
              </label>
              <input
                id="mi-pausa-fin"
                type="date"
                value={fechaFinPausa}
                onChange={(e) => setFechaFinPausa(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
          </div>
          <div>
            <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-pausa-motivo">
              Motivo (mínimo 10 caracteres)
            </label>
            <textarea
              id="mi-pausa-motivo"
              rows={3}
              value={motivoPausa}
              onChange={(e) => setMotivoPausa(e.target.value)}
              className={CLASE_AREA_BECA}
              required
            />
          </div>
          <SelectorPdfBeca
            label="Soporte documental (PDF)"
            archivo={archivoPausa}
            onCambiar={setArchivoPausa}
            helperText="Documento de respaldo en formato PDF (máximo 5 MB)."
          />
        </form>
      </Modal>

      {/* Modal: Registrar reporte académico */}
      <Modal
        open={modalActivo === "reporte-academico" && becaSeleccionada !== null}
        onClose={() => !procesando && setModalActivo(null)}
        eyebrow="Seguimiento académico"
        title="Registrar reporte académico"
        subtitle={becaSeleccionada?.codigoBeca}
        maxWidthClass="max-w-xl"
        footer={
          <>
            <button
              type="button"
              disabled={procesando}
              onClick={() => setModalActivo(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-mi-reporte"
              disabled={procesando}
              className={CLASE_BOTON_PRIMARIO}
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              <span>Registrar reporte</span>
            </button>
          </>
        }
      >
        <form id="form-mi-reporte" onSubmit={manejarAccionModal} className="space-y-3">
          {Boolean(errorModal) && (
            <ProblemAlert error={errorModal} onDismiss={() => setErrorModal(null)} />
          )}
          <div className="grid gap-3 sm:grid-cols-2">
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-periodo">
                Período académico (UUID)
              </label>
              <input
                id="mi-reporte-periodo"
                type="text"
                value={periodoReporteId}
                onChange={(e) => setPeriodoReporteId(e.target.value)}
                className={`${CLASE_CAMPO_BECA} font-mono`}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-univ">
                Universidad aliada (UUID)
              </label>
              <input
                id="mi-reporte-univ"
                type="text"
                value={universidadReporteId}
                onChange={(e) => setUniversidadReporteId(e.target.value)}
                className={`${CLASE_CAMPO_BECA} font-mono`}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-promedio">
                Promedio (0 a 20)
              </label>
              <input
                id="mi-reporte-promedio"
                type="number"
                step="0.01"
                min="0"
                max="20"
                value={promedioPeriodo}
                onChange={(e) => setPromedioPeriodo(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-matricula">
                Estado de matrícula
              </label>
              <select
                id="mi-reporte-matricula"
                value={estadoMatricula}
                onChange={(e) => setEstadoMatricula(e.target.value as EstadoMatricula)}
                className={CLASE_CAMPO_BECA}
              >
                {OPCIONES_MATRICULA.map((op) => (
                  <option key={op.value} value={op.value}>
                    {op.label}
                  </option>
                ))}
              </select>
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-aprobadas">
                Materias aprobadas
              </label>
              <input
                id="mi-reporte-aprobadas"
                type="number"
                min="0"
                value={materiasAprobadas}
                onChange={(e) => setMateriasAprobadas(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-reprobadas">
                Materias reprobadas
              </label>
              <input
                id="mi-reporte-reprobadas"
                type="number"
                min="0"
                value={materiasReprobadas}
                onChange={(e) => setMateriasReprobadas(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-cursando">
                Materias en curso
              </label>
              <input
                id="mi-reporte-cursando"
                type="number"
                min="0"
                value={materiasCursando}
                onChange={(e) => setMateriasCursando(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-creditos">
                Créditos aprobados
              </label>
              <input
                id="mi-reporte-creditos"
                type="number"
                min="0"
                value={creditosAprobados}
                onChange={(e) => setCreditosAprobados(e.target.value)}
                className={CLASE_CAMPO_BECA}
                required
              />
            </div>
            <div className="sm:col-span-2">
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-reporte-horas">
                Horas de servicio cumplidas (opcional)
              </label>
              <input
                id="mi-reporte-horas"
                type="number"
                min="0"
                value={horasServicio}
                onChange={(e) => setHorasServicio(e.target.value)}
                className={CLASE_CAMPO_BECA}
              />
            </div>
          </div>
          <SelectorPdfBeca
            label="Comprobante oficial de notas (PDF)"
            archivo={archivoReporte}
            onCambiar={setArchivoReporte}
            helperText="Sube tu constancia o récord de notas en PDF (máximo 5 MB)."
          />
        </form>
      </Modal>
    </div>
  );
}
