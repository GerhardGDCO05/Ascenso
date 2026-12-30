"use client";

import { textoVisible } from "@/lib/presentacion";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import {
  AlertTriangle,
  ArrowRight,
  CheckCircle2,
  Clock,
  FileText,
  FolderOpen,
  Megaphone,
  Trash2,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  descartarBorrador,
  listarMisBorradores,
  obtenerMiBorrador,
} from "@/lib/api/ms-pos/borradores.service";
import {
  consultarConvocatoriasAbiertas,
  obtenerConvocatoriaPublica,
} from "@/lib/api/ms-pos/convocatorias-publicas.service";
import {
  listarMisPostulaciones,
  obtenerMiPostulacion,
} from "@/lib/api/ms-pos/postulaciones-propias.service";
import type {
  BorradorPostulacionDto,
  BorradorPostulacionResumenDto,
  ConvocatoriaAbiertaDto,
  PostulacionDto,
  PostulacionResumenDto,
} from "@/lib/api/ms-pos/postulante.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  formatearFechaCorta,
  formatearFechaHoraCorta,
  formatearTiempoRelativo,
  obtenerEstadoPostulacionMeta,
} from "@/components/postulante/postulante-formatters";

export function MisPostulacionesView() {
  const [cargando, setCargando] = useState(true);
  const [borradores, setBorradores] = useState<BorradorPostulacionResumenDto[]>([]);
  const [detallesBorrador, setDetallesBorrador] = useState<
    Record<string, BorradorPostulacionDto>
  >({});
  const [postulaciones, setPostulaciones] = useState<PostulacionResumenDto[]>([]);
  const [detallesPostulacion, setDetallesPostulacion] = useState<Record<string, PostulacionDto>>(
    {},
  );
  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAbiertaDto[]>([]);
  const [nombresConvocatoriasExtra, setNombresConvocatoriasExtra] = useState<Record<string, string>>(
    {},
  );
  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [errorVista, setErrorVista] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [borradorADescartar, setBorradorADescartar] = useState<{
    id: string;
    nombre: string;
    version?: number;
  } | null>(null);
  const [descartando, setDescartando] = useState(false);

  const cargarTodo = useCallback(async () => {
    setCargando(true);
    setErrorVista(null);

    const [borradoresRes, postulacionesRes, convRes, programasRes] = await Promise.allSettled([
      listarMisBorradores(),
      listarMisPostulaciones(),
      consultarConvocatoriasAbiertas(),
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
    ]);

    if (borradoresRes.status === "fulfilled") {
      const activos = (borradoresRes.value ?? []).filter((b) => b.estado === "EN_PROGRESO");
      setBorradores(activos);

      const detalles = await Promise.allSettled(
        activos.map((b) => obtenerMiBorrador(b.id)),
      );
      const mapa: Record<string, BorradorPostulacionDto> = {};
      detalles.forEach((res) => {
        if (res.status === "fulfilled") {
          mapa[res.value.id] = res.value;
        }
      });
      setDetallesBorrador(mapa);
    } else {
      setErrorVista(borradoresRes.reason);
    }

    if (postulacionesRes.status === "fulfilled") {
      const lista = postulacionesRes.value ?? [];
      setPostulaciones(lista);

      const enRevision = lista.filter(
        (p) => p.estado === "EN_VERIFICACION" || p.estado === "RECIBIDA",
      );
      if (enRevision.length > 0) {
        const detallesRes = await Promise.allSettled(
          enRevision.map((p) => obtenerMiPostulacion(p.id)),
        );
        const mapaPost: Record<string, PostulacionDto> = {};
        detallesRes.forEach((res) => {
          if (res.status === "fulfilled") {
            mapaPost[res.value.id] = res.value;
          }
        });
        setDetallesPostulacion(mapaPost);
      } else {
        setDetallesPostulacion({});
      }
    } else if (borradoresRes.status === "fulfilled") {
      setErrorVista(postulacionesRes.reason);
    }

    const idsConvocatoriasAbiertas = new Set<string>();
    if (convRes.status === "fulfilled") {
      const listaAbiertas = convRes.value ?? [];
      setConvocatorias(listaAbiertas);
      listaAbiertas.forEach((c) => idsConvocatoriasAbiertas.add(c.id));
    }

    const idsFaltantes = new Set<string>();
    if (borradoresRes.status === "fulfilled") {
      (borradoresRes.value ?? [])
        .filter((b) => b.estado === "EN_PROGRESO")
        .forEach((b) => {
          if (!idsConvocatoriasAbiertas.has(b.convocatoriaId)) {
            idsFaltantes.add(b.convocatoriaId);
          }
        });
    }
    if (postulacionesRes.status === "fulfilled") {
      (postulacionesRes.value ?? []).forEach((p) => {
        if (!idsConvocatoriasAbiertas.has(p.convocatoriaId)) {
          idsFaltantes.add(p.convocatoriaId);
        }
      });
    }
    if (idsFaltantes.size > 0) {
      const resueltas = await Promise.allSettled(
        Array.from(idsFaltantes).map((id) => obtenerConvocatoriaPublica(id)),
      );
      const extras: Record<string, string> = {};
      resueltas.forEach((res) => {
        if (res.status === "fulfilled") {
          extras[res.value.id] = res.value.nombre;
        }
      });
      setNombresConvocatoriasExtra(extras);
    } else {
      setNombresConvocatoriasExtra({});
    }

    if (programasRes.status === "fulfilled") {
      setProgramas(programasRes.value.items ?? []);
    }

    setCargando(false);
  }, []);

  useEffect(() => {
    void cargarTodo();
  }, [cargarTodo]);

  const mapaConvocatorias = useMemo(() => {
    const mapa = new Map<string, string>();
    Object.entries(nombresConvocatoriasExtra).forEach(([id, nombre]) => mapa.set(id, nombre));
    convocatorias.forEach((c) => mapa.set(c.id, c.nombre));
    return mapa;
  }, [convocatorias, nombresConvocatoriasExtra]);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, p.nombre));
    return mapa;
  }, [programas]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    mapaConvocatorias.forEach((nombre, id) => mapa.set(id, nombre));
    mapaProgramas.forEach((nombre, id) => mapa.set(id, nombre));
    return mapa;
  }, [mapaConvocatorias, mapaProgramas]);

  async function confirmarDescarte() {
    if (!borradorADescartar) return;
    setErrorVista(null);
    setMensajeExito(null);
    setDescartando(true);
    try {
      await descartarBorrador(borradorADescartar.id, borradorADescartar.version);
      const nombre = borradorADescartar.nombre;
      setBorradorADescartar(null);
      await cargarTodo();
      setMensajeExito(`Se descartó el borrador de "${nombre}".`);
    } catch (error) {
      setBorradorADescartar(null);
      setErrorVista(error);
    } finally {
      setDescartando(false);
    }
  }

  const sinRegistros = !cargando && borradores.length === 0 && postulaciones.length === 0;

  return (
    <div className="mx-auto max-w-[1140px] space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mis Postulaciones
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            Retoma tus borradores en curso y haz seguimiento al estado de tus postulaciones
            enviadas.
          </p>
        </div>

        <Link
          href="/convocatorias-abiertas"
          className="inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
        >
          <Megaphone className="h-4 w-4" />
          <span>Explorar convocatorias</span>
        </Link>
      </div>

      {mensajeExito && (
        <div className="flex items-center gap-2 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <CheckCircle2 className="h-4 w-4 shrink-0" />
          <span>{mensajeExito}</span>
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
        <div className="space-y-4">
          <Skeleton className="h-32 rounded-xl" />
          <Skeleton className="h-24 rounded-xl" />
          <Skeleton className="h-24 rounded-xl" />
        </div>
      ) : sinRegistros && Boolean(errorVista) ? null : sinRegistros ? (
        <EmptyState
          icon={<FolderOpen className="h-5 w-5" />}
          title="Aún no tienes postulaciones"
          description="Explora las convocatorias abiertas, completa tu perfil e inicia tu primera postulación en pocos pasos."
          action={
            <Link
              href="/convocatorias-abiertas"
              className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C]"
            >
              <span>Explorar convocatorias abiertas</span>
              <ArrowRight className="h-3.5 w-3.5" />
            </Link>
          }
        />
      ) : (
        <div className="space-y-8">
          <section className="space-y-3">
            <h2 className="text-base font-bold text-[#0F172A]">
              Borradores en curso ({borradores.length})
            </h2>

            {borradores.length === 0 ? (
              <div className="rounded-xl border border-dashed border-[#CBD5E1] bg-white px-5 py-6 text-center text-sm text-[#64748B]">
                No tienes borradores pendientes en este momento.
              </div>
            ) : (
              <div className="space-y-3">
                {borradores.map((borrador) => {
                  const detalle = detallesBorrador[borrador.id];
                  const nombrePrograma =
                    mapaProgramas.get(borrador.programaBecaId) ?? "Programa de beca";
                  const nombreConvocatoria =
                    mapaConvocatorias.get(borrador.convocatoriaId) ?? nombrePrograma;
                  const obligatoriosCargados = detalle?.obligatoriosCargados ?? 0;
                  const totalObligatorios = detalle?.totalObligatorios ?? 0;
                  const porcentaje =
                    totalObligatorios > 0
                      ? Math.min(100, Math.round((obligatoriosCargados / totalObligatorios) * 100))
                      : 0;

                  return (
                    <article
                      key={borrador.id}
                      className="flex flex-col gap-4 rounded-xl border border-[#FED7AA] bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)] lg:flex-row lg:items-center lg:justify-between"
                    >
                      <div className="min-w-0 flex-1 space-y-2.5">
                        <div className="flex flex-wrap items-center gap-2">
                          <h3 className="text-base font-bold text-[#0F172A]">
                            {nombreConvocatoria}
                          </h3>
                          <Badge variant="warning">Borrador en progreso</Badge>
                        </div>

                        <p className="text-xs text-[#64748B]">
                          {nombrePrograma} ·{" "}
                          <span className="inline-flex items-center gap-1">
                            <Clock className="h-3 w-3 text-[#94A3B8]" />
                            Última actualización:{" "}
                            {formatearTiempoRelativo(borrador.fechaUltimaModificacion)}
                          </span>
                        </p>

                        {totalObligatorios > 0 && (
                          <div className="max-w-md space-y-1.5">
                            <div className="flex items-center justify-between text-xs">
                              <span className="font-medium text-[#475569]">
                                {obligatoriosCargados} de {totalObligatorios} documentos
                                obligatorios cargados
                              </span>
                              <span className="font-semibold text-[#EA580C]">{porcentaje}%</span>
                            </div>
                            <div className="h-2 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
                              <div
                                className="h-full rounded-full bg-[#F97316] transition-all duration-300"
                                style={{ width: `${porcentaje}%` }}
                              />
                            </div>
                          </div>
                        )}
                      </div>

                      <div className="flex shrink-0 flex-wrap items-center gap-2.5">
                        <button
                          type="button"
                          onClick={() =>
                            setBorradorADescartar({
                              id: borrador.id,
                              nombre: nombreConvocatoria,
                              version: borrador.version,
                            })
                          }
                          className="inline-flex h-10 items-center justify-center gap-1.5 rounded-lg border border-[#FECACA] bg-white px-3.5 text-xs font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEF2F2]"
                        >
                          <Trash2 className="h-3.5 w-3.5" />
                          <span>Descartar</span>
                        </button>
                        <Link
                          href={`/mis-postulaciones/${referenciaRuta(borrador.id)}?origen=borrador`}
                          className="inline-flex h-10 shrink-0 items-center justify-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                        >
                          <span>Continuar postulación</span>
                          <ArrowRight className="h-3.5 w-3.5" />
                        </Link>
                      </div>
                    </article>
                  );
                })}
              </div>
            )}
          </section>

          <section className="space-y-3">
            <h2 className="text-base font-bold text-[#0F172A]">
              Postulaciones enviadas ({postulaciones.length})
            </h2>

            {postulaciones.length === 0 ? (
              <div className="rounded-xl border border-dashed border-[#CBD5E1] bg-white px-5 py-6 text-center text-sm text-[#64748B]">
                Todavía no has enviado ninguna postulación formal.
              </div>
            ) : (
              <div className="space-y-3">
                {postulaciones.map((postulacion) => {
                  const meta = obtenerEstadoPostulacionMeta(postulacion.estado);
                  const nombrePrograma =
                    mapaProgramas.get(postulacion.programaBecaId) ?? "Programa de beca";
                  const nombreConvocatoria =
                    mapaConvocatorias.get(postulacion.convocatoriaId) ?? nombrePrograma;
                  const detalle = detallesPostulacion[postulacion.id];
                  const docsSubsanables = (detalle?.documentos ?? []).filter(
                    (d) => d.puedeSubsanar,
                  );
                  const tieneProrrogaActiva = docsSubsanables.some(
                    (d) => d.estado === "NO_SUBSANADO",
                  );
                  const requiereSubsanacion = docsSubsanables.length > 0;
                  const fechaLimiteProxima = docsSubsanables
                    .map((d) => d.fechaLimiteCorreccion)
                    .filter((f): f is string => Boolean(f))
                    .sort((a, b) => new Date(a).getTime() - new Date(b).getTime())[0];

                  return (
                    <article
                      key={postulacion.id}
                      className={`flex flex-col gap-4 rounded-xl border bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)] transition-shadow hover:shadow-[0_4px_10px_rgba(15,23,42,0.05)] sm:flex-row sm:items-center sm:justify-between ${
                        tieneProrrogaActiva
                          ? "border-[#FDE68A]"
                          : requiereSubsanacion
                            ? "border-[#FECACA]"
                            : "border-[#E2E8F0]"
                      }`}
                    >
                      <div className="min-w-0 space-y-1.5">
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="rounded bg-[#F1F5F9] px-2 py-0.5 text-[11px] font-semibold tracking-wide text-[#475569]">
                            {textoVisible(postulacion.codigoPostulacion, "Postulación")}
                          </span>
                          <Badge variant={meta.variant}>{meta.label}</Badge>
                          {requiereSubsanacion && (
                            <Badge variant={tieneProrrogaActiva ? "warning" : "danger"}>
                              {tieneProrrogaActiva ? "Prórroga activa" : "Requiere subsanación"}
                            </Badge>
                          )}
                        </div>

                        <h3 className="text-base font-bold text-[#0F172A]">
                          {nombreConvocatoria}
                        </h3>

                        <p className="flex flex-wrap items-center gap-x-3 gap-y-1 text-xs text-[#64748B]">
                          <span>{nombrePrograma}</span>
                          <span>· Enviada el {formatearFechaCorta(postulacion.fechaEnvio)}</span>
                          <span className="inline-flex items-center gap-1">
                            <FileText className="h-3 w-3 text-[#94A3B8]" />
                            {postulacion.cantidadDocumentosCongelados}{" "}
                            {postulacion.cantidadDocumentosCongelados === 1
                              ? "documento"
                              : "documentos"}
                          </span>
                        </p>

                        {requiereSubsanacion && (
                          <p
                            className={`inline-flex items-center gap-1.5 text-xs font-medium ${
                              tieneProrrogaActiva ? "text-[#B45309]" : "text-[#B91C1C]"
                            }`}
                          >
                            <AlertTriangle className="h-3.5 w-3.5 shrink-0" />
                            <span>
                              {docsSubsanables.length}{" "}
                              {docsSubsanables.length === 1
                                ? "documento por subsanar"
                                : "documentos por subsanar"}
                              {fechaLimiteProxima
                                ? ` · antes del ${formatearFechaHoraCorta(fechaLimiteProxima)}`
                                : ""}
                            </span>
                          </p>
                        )}
                      </div>

                      <Link
                        href={`/mis-postulaciones/${referenciaRuta(postulacion.id)}`}
                        className={`inline-flex h-9 shrink-0 items-center justify-center gap-1.5 rounded-lg px-4 text-xs font-semibold transition-colors ${
                          requiereSubsanacion
                            ? "bg-[#F97316] text-white shadow-xs hover:bg-[#EA580C]"
                            : "border border-[#E2E8F0] bg-white text-[#0F172A] hover:bg-[#F8FAFC]"
                        }`}
                      >
                        <span>
                          {requiereSubsanacion ? "Subsanar documentos" : "Ver expediente"}
                        </span>
                        <ArrowRight
                          className={`h-3.5 w-3.5 ${
                            requiereSubsanacion ? "text-white" : "text-[#64748B]"
                          }`}
                        />
                      </Link>
                    </article>
                  );
                })}
              </div>
            )}
          </section>
        </div>
      )}

      <Modal
        open={borradorADescartar !== null}
        onClose={() => !descartando && setBorradorADescartar(null)}
        eyebrow="Descartar borrador"
        title="¿Descartar este borrador de postulación?"
        subtitle={borradorADescartar?.nombre}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={descartando}
              onClick={() => setBorradorADescartar(null)}
              className="inline-flex h-9 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              disabled={descartando}
              onClick={() => void confirmarDescarte()}
              className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#DC2626] px-4 text-xs font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              <Trash2 className="h-3.5 w-3.5" />
              <span>{descartando ? "Descartando..." : "Sí, descartar borrador"}</span>
            </button>
          </>
        }
      >
        <p className="text-sm text-[#475569]">
          Se eliminarán los archivos cargados en este borrador y desaparecerá de tu lista. Si luego
          cambias de opinión, podrás volver a postularte mientras la convocatoria siga abierta.
        </p>
      </Modal>
    </div>
  );
}
