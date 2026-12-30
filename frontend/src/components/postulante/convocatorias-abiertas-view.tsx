"use client";

import { textoVisible } from "@/lib/presentacion";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  AlertCircle,
  ArrowRight,
  Calendar,
  FileCheck2,
  GraduationCap,
  Search,
  Users,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import {
  iniciarORetomarBorrador,
  listarMisBorradores,
} from "@/lib/api/ms-pos/borradores.service";
import { consultarConvocatoriasAbiertas } from "@/lib/api/ms-pos/convocatorias-publicas.service";
import { listarMisPostulaciones } from "@/lib/api/ms-pos/postulaciones-propias.service";
import { obtenerMiPerfilPostulante } from "@/lib/api/ms-pos/postulantes.service";
import type {
  BorradorPostulacionResumenDto,
  ConvocatoriaAbiertaDto,
  PostulacionResumenDto,
  PostulanteDto,
} from "@/lib/api/ms-pos/postulante.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto, UniversidadResumenDto } from "@/lib/api/ms-prg/types";
import { consultarUniversidades } from "@/lib/api/ms-prg/universidades.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  formatearFechaCorta,
  formatearMonedaUsd,
  obtenerEtiquetasFormatos,
} from "@/components/postulante/postulante-formatters";

export function ConvocatoriasAbiertasView() {
  const router = useRouter();
  const [cargando, setCargando] = useState(true);
  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAbiertaDto[]>([]);
  const [perfil, setPerfil] = useState<PostulanteDto | null>(null);
  const [perfilConsultado, setPerfilConsultado] = useState(false);
  const [borradores, setBorradores] = useState<BorradorPostulacionResumenDto[]>([]);
  const [postulaciones, setPostulaciones] = useState<PostulacionResumenDto[]>([]);
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [universidades, setUniversidades] = useState<UniversidadResumenDto[]>([]);

  const [busqueda, setBusqueda] = useState("");
  const [errorVista, setErrorVista] = useState<unknown>(null);
  const [iniciandoId, setIniciandoId] = useState<string | null>(null);
  const [convocatoriaDetalle, setConvocatoriaDetalle] = useState<ConvocatoriaAbiertaDto | null>(
    null,
  );

  const cargarTodo = useCallback(async () => {
    setCargando(true);
    setErrorVista(null);

    const [
      convRes,
      perfilRes,
      borradoresRes,
      postulacionesRes,
      programasRes,
      periodosRes,
      universidadesRes,
    ] = await Promise.allSettled([
      consultarConvocatoriasAbiertas(),
      obtenerMiPerfilPostulante(),
      listarMisBorradores(),
      listarMisPostulaciones(),
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
      consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
    ]);

    if (convRes.status === "fulfilled") {
      setConvocatorias(convRes.value ?? []);
    } else {
      setErrorVista(convRes.reason);
    }

    if (perfilRes.status === "fulfilled") {
      setPerfil(perfilRes.value);
    } else if (perfilRes.reason instanceof ApiProblemError && perfilRes.reason.status === 404) {
      setPerfil(null);
    }
    setPerfilConsultado(true);

    if (borradoresRes.status === "fulfilled") {
      setBorradores(borradoresRes.value ?? []);
    }

    if (postulacionesRes.status === "fulfilled") {
      setPostulaciones(postulacionesRes.value ?? []);
    }

    if (programasRes.status === "fulfilled") {
      setProgramas(programasRes.value.items ?? []);
    }

    if (periodosRes.status === "fulfilled") {
      setPeriodos(periodosRes.value ?? []);
    }

    if (universidadesRes.status === "fulfilled") {
      setUniversidades(universidadesRes.value.items ?? []);
    }

    setCargando(false);
  }, []);

  useEffect(() => {
    void cargarTodo();
  }, [cargarTodo]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [programas]);

  const mapaPeriodos = useMemo(() => {
    const mapa = new Map<string, string>();
    periodos.forEach((p) => mapa.set(p.id, p.codigo));
    return mapa;
  }, [periodos]);

  const mapaUniversidades = useMemo(() => {
    const mapa = new Map<string, string>();
    universidades.forEach((u) => mapa.set(u.id, u.nombre));
    return mapa;
  }, [universidades]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    convocatorias.forEach((c) => mapa.set(c.id, c.nombre));
    mapaProgramas.forEach((nombre, id) => mapa.set(id, nombre));
    mapaUniversidades.forEach((nombre, id) => mapa.set(id, nombre));
    return mapa;
  }, [convocatorias, mapaProgramas, mapaUniversidades]);

  const borradorPorConvocatoria = useMemo(() => {
    const mapa = new Map<string, BorradorPostulacionResumenDto>();
    for (const b of borradores) {
      if (b.estado === "EN_PROGRESO") {
        mapa.set(b.convocatoriaId, b);
      }
    }
    return mapa;
  }, [borradores]);

  const postulacionPorConvocatoria = useMemo(() => {
    const mapa = new Map<string, PostulacionResumenDto>();
    for (const p of postulaciones) {
      mapa.set(p.convocatoriaId, p);
    }
    return mapa;
  }, [postulaciones]);

  const convocatoriasFiltradas = useMemo(() => {
    const termino = busqueda.trim().toLowerCase();
    if (!termino) return convocatorias;
    return convocatorias.filter((c) => {
      const nombrePrograma = (mapaProgramas.get(c.programaBecaId) ?? "").toLowerCase();
      return (
        c.nombre.toLowerCase().includes(termino) ||
        c.codigo.toLowerCase().includes(termino) ||
        nombrePrograma.includes(termino)
      );
    });
  }, [busqueda, convocatorias, mapaProgramas]);

  async function manejarPostularme(convocatoria: ConvocatoriaAbiertaDto) {
    setErrorVista(null);

    const postulacionExistente = postulacionPorConvocatoria.get(convocatoria.id);
    if (postulacionExistente) {
      router.push(`/mis-postulaciones/${referenciaRuta(postulacionExistente.id)}`);
      return;
    }

    const borradorExistente = borradorPorConvocatoria.get(convocatoria.id);
    if (borradorExistente) {
      router.push(`/mis-postulaciones/${referenciaRuta(borradorExistente.id)}?origen=borrador`);
      return;
    }

    if (!perfil) {
      setErrorVista(
        new ApiProblemError({
          status: 422,
          title: "Completa tu perfil antes de postularte",
          detail:
            "Necesitamos tus datos personales y académicos en Mi Perfil para iniciar tu postulación.",
          codigo: "PERFIL_POSTULANTE_INCOMPLETO",
        }),
      );
      return;
    }

    setIniciandoId(convocatoria.id);
    try {
      const borrador = await iniciarORetomarBorrador(convocatoria.id);
      router.push(`/mis-postulaciones/${referenciaRuta(borrador.id)}?origen=borrador`);
    } catch (error) {
      setErrorVista(error);
    } finally {
      setIniciandoId(null);
    }
  }

  const mostrarAvisoPerfil =
    perfilConsultado && (!perfil || perfil.estadoPerfil !== "COMPLETO");

  return (
    <div className="mx-auto max-w-[1200px] space-y-6">
      <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Convocatorias Abiertas
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            Explora los ciclos de becas disponibles, revisa los requisitos y comienza tu
            postulación.
          </p>
        </div>

        <div className="relative w-full lg:w-80">
          <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
          <input
            type="search"
            value={busqueda}
            onChange={(e) => setBusqueda(e.target.value)}
            placeholder="Buscar por nombre de convocatoria o programa..."
            aria-label="Buscar convocatorias abiertas"
            className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-sm text-[#0F172A] shadow-[0_1px_2px_rgba(15,23,42,0.03)] outline-none placeholder:text-[#94A3B8] focus:border-[#F97316]"
          />
        </div>
      </div>

      {mostrarAvisoPerfil && (
        <div className="flex flex-col gap-2 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-sm text-[#92400E] sm:flex-row sm:items-center sm:justify-between">
          <p className="inline-flex items-center gap-2">
            <AlertCircle className="h-4 w-4 shrink-0 text-[#D97706]" />
            <span>
              {perfil
                ? "Completa tu perfil socioeconómico para poder enviar tu postulación."
                : "Registra tu perfil personal, académico y socioeconómico para poder postularte."}
            </span>
          </p>
          <Link
            href="/mi-perfil"
            className="inline-flex shrink-0 items-center gap-1 text-xs font-semibold text-[#B45309] hover:underline"
          >
            <span>Ir a Mi Perfil</span>
            <ArrowRight className="h-3.5 w-3.5" />
          </Link>
        </div>
      )}

      {errorVista ? (
        <ProblemAlert
          error={humanizarErrorServidor(errorVista, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorVista(null)}
        />
      ) : null}

      {cargando ? (
        <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
          <Skeleton className="h-52 rounded-xl" />
          <Skeleton className="h-52 rounded-xl" />
          <Skeleton className="h-52 rounded-xl" />
        </div>
      ) : convocatoriasFiltradas.length === 0 && Boolean(errorVista) ? null : convocatoriasFiltradas.length === 0 ? (
        <EmptyState
          icon={<GraduationCap className="h-5 w-5" />}
          title={
            busqueda.trim()
              ? "No encontramos convocatorias que coincidan"
              : "No hay convocatorias abiertas por ahora"
          }
          description={
            busqueda.trim()
              ? "Prueba con otro término de búsqueda o limpia el filtro para ver todas las disponibles."
              : "Cuando la institución publique un nuevo ciclo de becas, aparecerá aquí automáticamente."
          }
          action={
            busqueda.trim() ? (
              <button
                type="button"
                onClick={() => setBusqueda("")}
                className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
              >
                Limpiar búsqueda
              </button>
            ) : undefined
          }
        />
      ) : (
        <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
          {convocatoriasFiltradas.map((convocatoria) => {
            const nombrePrograma =
              mapaProgramas.get(convocatoria.programaBecaId) ?? "Programa de beca";
            const etiquetaPeriodo =
              mapaPeriodos.get(convocatoria.periodoAcademicoId) ?? "Periodo vigente";
            const borrador = borradorPorConvocatoria.get(convocatoria.id);
            const postulacion = postulacionPorConvocatoria.get(convocatoria.id);
            const iniciando = iniciandoId === convocatoria.id;
            const criterios = convocatoria.criteriosElegibilidad;

            return (
              <article
                key={convocatoria.id}
                className="flex flex-col justify-between rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)] transition-shadow hover:shadow-[0_4px_12px_rgba(15,23,42,0.06)]"
              >
                <div>
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex flex-wrap items-center gap-2">
                      <Badge variant="success">Abierta</Badge>
                      <Badge variant="neutral">{nombrePrograma}</Badge>
                    </div>

                    {postulacion ? (
                      <Badge variant="info">Postulación enviada</Badge>
                    ) : borrador ? (
                      <Badge variant="primary">Tienes un borrador en curso</Badge>
                    ) : null}
                  </div>

                  <h2 className="mt-3 text-base font-bold text-[#0F172A]">{convocatoria.nombre}</h2>

                  <div className="mt-2 flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs text-[#64748B]">
                    <span className="inline-flex items-center gap-1.5">
                      <Calendar className="h-3.5 w-3.5 text-[#94A3B8]" />
                      Cierra el {formatearFechaCorta(convocatoria.fechaCierre)}
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                      <Users className="h-3.5 w-3.5 text-[#94A3B8]" />
                      {convocatoria.cuposAsignados}{" "}
                      {convocatoria.cuposAsignados === 1 ? "cupo" : "cupos"}
                    </span>
                    <span className="inline-flex items-center gap-1.5">
                      <GraduationCap className="h-3.5 w-3.5 text-[#94A3B8]" />
                      Periodo {etiquetaPeriodo}
                    </span>
                  </div>

                  <div className="mt-4 flex flex-wrap gap-2 border-t border-[#F1F5F9] pt-3">
                    <span className="rounded-md bg-[#F1F5F9] px-2.5 py-1 text-[11px] font-medium text-[#475569]">
                      Promedio mín. {criterios.promedioMinimo}/20
                    </span>
                    <span className="rounded-md bg-[#F1F5F9] px-2.5 py-1 text-[11px] font-medium text-[#475569]">
                      Edad {criterios.edadMinima}–{criterios.edadMaxima} años
                    </span>
                    <span className="rounded-md bg-[#F1F5F9] px-2.5 py-1 text-[11px] font-medium text-[#475569]">
                      Ingreso máx. {formatearMonedaUsd(criterios.topeIngresoFamiliar)}
                    </span>
                    <span className="inline-flex items-center gap-1 rounded-md bg-[#F1F5F9] px-2.5 py-1 text-[11px] font-medium text-[#475569]">
                      <FileCheck2 className="h-3 w-3 text-[#64748B]" />
                      {convocatoria.documentosRequeridos.length}{" "}
                      {convocatoria.documentosRequeridos.length === 1
                        ? "documento exigido"
                        : "documentos exigidos"}
                    </span>
                  </div>
                </div>

                <div className="mt-5 flex items-center justify-end gap-2.5">
                  <button
                    type="button"
                    onClick={() => setConvocatoriaDetalle(convocatoria)}
                    className="inline-flex h-9 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                  >
                    Ver requisitos
                  </button>
                  <button
                    type="button"
                    disabled={iniciando}
                    onClick={() => void manejarPostularme(convocatoria)}
                    className="inline-flex h-9 items-center justify-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
                  >
                    <span>
                      {iniciando
                        ? "Abriendo..."
                        : postulacion
                          ? "Ver expediente"
                          : borrador
                            ? "Retomar borrador"
                            : "Postularme"}
                    </span>
                    <ArrowRight className="h-3.5 w-3.5" />
                  </button>
                </div>
              </article>
            );
          })}
        </div>
      )}

      <Modal
        open={convocatoriaDetalle !== null}
        onClose={() => setConvocatoriaDetalle(null)}
        eyebrow={
          convocatoriaDetalle
            ? mapaProgramas.get(convocatoriaDetalle.programaBecaId) ?? "Convocatoria abierta"
            : undefined
        }
        title={convocatoriaDetalle?.nombre ?? ""}
        subtitle={
          convocatoriaDetalle
            ? `Cierre de postulación: ${formatearFechaCorta(convocatoriaDetalle.fechaCierre)} · ${convocatoriaDetalle.cuposAsignados} cupos`
            : undefined
        }
        footer={
          convocatoriaDetalle ? (
            <>
              <button
                type="button"
                onClick={() => setConvocatoriaDetalle(null)}
                className="inline-flex h-9 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC]"
              >
                Cerrar
              </button>
              <button
                type="button"
                onClick={() => {
                  const actual = convocatoriaDetalle;
                  setConvocatoriaDetalle(null);
                  void manejarPostularme(actual);
                }}
                className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C]"
              >
                <span>
                  {postulacionPorConvocatoria.has(convocatoriaDetalle.id)
                    ? "Ver expediente"
                    : borradorPorConvocatoria.has(convocatoriaDetalle.id)
                      ? "Retomar borrador"
                      : "Postularme"}
                </span>
                <ArrowRight className="h-3.5 w-3.5" />
              </button>
            </>
          ) : undefined
        }
      >
        {convocatoriaDetalle && (
          <div className="space-y-5">
            <div>
              <h3 className="text-xs font-bold uppercase tracking-wider text-[#64748B]">
                Cronograma de la convocatoria
              </h3>
              <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-2">
                <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs">
                  <span className="text-[#64748B]">Apertura:</span>{" "}
                  <strong className="text-[#0F172A]">
                    {formatearFechaCorta(convocatoriaDetalle.fechaApertura)}
                  </strong>
                </div>
                <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs">
                  <span className="text-[#64748B]">Cierre de postulación:</span>{" "}
                  <strong className="text-[#0F172A]">
                    {formatearFechaCorta(convocatoriaDetalle.fechaCierre)}
                  </strong>
                </div>
                <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs">
                  <span className="text-[#64748B]">Límite de subsanación:</span>{" "}
                  <strong className="text-[#0F172A]">
                    {formatearFechaCorta(convocatoriaDetalle.fechaLimiteSubsanacionDocumentos)}
                  </strong>
                </div>
                <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs">
                  <span className="text-[#64748B]">Evaluación:</span>{" "}
                  <strong className="text-[#0F172A]">
                    {formatearFechaCorta(convocatoriaDetalle.fechaInicioEvaluacion)} –{" "}
                    {formatearFechaCorta(convocatoriaDetalle.fechaCierreEvaluacion)}
                  </strong>
                </div>
              </div>
            </div>

            <div>
              <h3 className="text-xs font-bold uppercase tracking-wider text-[#64748B]">
                Criterios de elegibilidad
              </h3>
              <div className="mt-2 grid grid-cols-1 gap-2 sm:grid-cols-3">
                <div className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-2.5 text-xs">
                  <p className="text-[#64748B]">Promedio mínimo</p>
                  <p className="mt-0.5 text-sm font-bold text-[#0F172A]">
                    {convocatoriaDetalle.criteriosElegibilidad.promedioMinimo} / 20
                  </p>
                </div>
                <div className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-2.5 text-xs">
                  <p className="text-[#64748B]">Rango de edad</p>
                  <p className="mt-0.5 text-sm font-bold text-[#0F172A]">
                    {convocatoriaDetalle.criteriosElegibilidad.edadMinima} –{" "}
                    {convocatoriaDetalle.criteriosElegibilidad.edadMaxima} años
                  </p>
                </div>
                <div className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-2.5 text-xs">
                  <p className="text-[#64748B]">Tope ingreso familiar</p>
                  <p className="mt-0.5 text-sm font-bold text-[#0F172A]">
                    {formatearMonedaUsd(
                      convocatoriaDetalle.criteriosElegibilidad.topeIngresoFamiliar,
                    )}
                  </p>
                </div>
              </div>

              {convocatoriaDetalle.criteriosElegibilidad.universidadesPermitidasIds.length > 0 && (
                <div className="mt-3">
                  <p className="mb-1.5 text-xs text-[#64748B]">Universidades aliadas elegibles:</p>
                  <div className="flex flex-wrap gap-1.5">
                    {convocatoriaDetalle.criteriosElegibilidad.universidadesPermitidasIds.map(
                      (uniId) => (
                        <Badge key={uniId} variant="primary">
                          {mapaUniversidades.get(uniId) ?? "Universidad aliada"}
                        </Badge>
                      ),
                    )}
                  </div>
                </div>
              )}
            </div>

            <div>
              <h3 className="text-xs font-bold uppercase tracking-wider text-[#64748B]">
                Documentos requeridos ({convocatoriaDetalle.documentosRequeridos.length})
              </h3>
              <div className="mt-2 space-y-2">
                {convocatoriaDetalle.documentosRequeridos.map((doc) => (
                  <div
                    key={doc.id}
                    className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <span className="text-sm font-semibold text-[#0F172A]">{doc.nombre}</span>
                        <Badge variant={doc.obligatorio ? "warning" : "neutral"}>
                          {doc.obligatorio ? "Obligatorio" : "Opcional"}
                        </Badge>
                      </div>
                      <span className="text-[11px] font-medium text-[#64748B]">
                        {obtenerEtiquetasFormatos(doc.tiposMimePermitidos).join(", ")} · Máx.{" "}
                        {doc.tamanioMaximoMb} MB
                      </span>
                    </div>
                    {doc.descripcion && (
                      <p className="mt-1 text-xs text-[#64748B]">{textoVisible(doc.descripcion, "—")}</p>
                    )}
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
