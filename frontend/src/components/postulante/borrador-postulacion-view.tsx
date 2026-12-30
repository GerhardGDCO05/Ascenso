"use client";

import { textoVisible } from "@/lib/presentacion";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { useRouter } from "next/navigation";
import {
  AlertCircle,
  ArrowLeft,
  CheckCircle2,
  Eye,
  FileText,
  Lock,
  RefreshCw,
  Send,
  Trash2,
  UploadCloud,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  cargarDocumentoBorrador,
  descartarBorrador,
  eliminarDocumentoBorrador,
  enviarPostulacion,
  obtenerMiBorrador,
  obtenerPrevisualizacionDocumentoBorrador,
  obtenerResumenPrevioEnvio,
} from "@/lib/api/ms-pos/borradores.service";
import type {
  BorradorPostulacionDto,
  DocumentoRequeridoConvocatoriaDto,
  DocumentoSoporteBorradorDto,
  ResumenPrevioEnvioBorradorDto,
} from "@/lib/api/ms-pos/postulante.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  ETIQUETAS_ESTADO_BORRADOR,
  ETIQUETAS_ESTADO_PERFIL,
  formatearFechaCorta,
  formatearTamanoArchivo,
  obtenerAcceptFormatos,
  obtenerEtiquetasFormatos,
  validarArchivoContraRequisito,
} from "@/components/postulante/postulante-formatters";

interface BorradorPostulacionViewProps {
  borradorId: string;
}

export function BorradorPostulacionView({ borradorId }: BorradorPostulacionViewProps) {
  const router = useRouter();
  const [cargando, setCargando] = useState(true);
  const [borrador, setBorrador] = useState<BorradorPostulacionDto | null>(null);
  const [resumen, setResumen] = useState<ResumenPrevioEnvioBorradorDto | null>(null);
  const [nombrePrograma, setNombrePrograma] = useState<string>("Programa de beca");
  const [errorVista, setErrorVista] = useState<unknown>(null);
  const [erroresPorDocumento, setErroresPorDocumento] = useState<Record<string, string>>({});
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [subiendoDocId, setSubiendoDocId] = useState<string | null>(null);
  const [eliminandoDocId, setEliminandoDocId] = useState<string | null>(null);
  const [previsualizandoDocId, setPrevisualizandoDocId] = useState<string | null>(null);
  const [dragOverDocId, setDragOverDocId] = useState<string | null>(null);

  const [modalEnvioAbierto, setModalEnvioAbierto] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [modalDescarteAbierto, setModalDescarteAbierto] = useState(false);
  const [descartando, setDescartando] = useState(false);

  const inputsArchivoRef = useRef<Record<string, HTMLInputElement | null>>({});

  const cargarBorrador = useCallback(async () => {
    setCargando(true);
    setErrorVista(null);

    const [borradorRes, resumenRes, programasRes] = await Promise.allSettled([
      obtenerMiBorrador(borradorId),
      obtenerResumenPrevioEnvio(borradorId),
      consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
    ]);

    if (borradorRes.status === "fulfilled") {
      setBorrador(borradorRes.value);
      if (programasRes.status === "fulfilled") {
        const encontrado = (programasRes.value.items ?? []).find(
          (p) => p.id === borradorRes.value.programaBecaId,
        );
        if (encontrado) {
          setNombrePrograma(encontrado.nombre);
        }
      }
    } else {
      setErrorVista(borradorRes.reason);
    }

    if (resumenRes.status === "fulfilled") {
      setResumen(resumenRes.value);
    }

    setCargando(false);
  }, [borradorId]);

  useEffect(() => {
    void cargarBorrador();
  }, [cargarBorrador]);

  const refrescarBorradorYResumen = useCallback(async () => {
    const [borradorRes, resumenRes] = await Promise.allSettled([
      obtenerMiBorrador(borradorId),
      obtenerResumenPrevioEnvio(borradorId),
    ]);
    if (borradorRes.status === "fulfilled") {
      setBorrador(borradorRes.value);
    }
    if (resumenRes.status === "fulfilled") {
      setResumen(resumenRes.value);
    }
  }, [borradorId]);

  const documentosCargadosPorRequerido = useMemo(() => {
    const mapa = new Map<string, DocumentoSoporteBorradorDto>();
    (borrador?.documentosCargados ?? []).forEach((doc) => {
      mapa.set(doc.documentoRequeridoId, doc);
    });
    return mapa;
  }, [borrador?.documentosCargados]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    if (borrador) {
      mapa.set(borrador.programaBecaId, nombrePrograma);
      borrador.documentosRequeridos.forEach((doc) => mapa.set(doc.id, doc.nombre));
    }
    if (resumen) {
      mapa.set(resumen.convocatoriaId, resumen.nombreConvocatoria);
    }
    return mapa;
  }, [borrador, nombrePrograma, resumen]);

  async function manejarSubidaArchivo(
    requisito: DocumentoRequeridoConvocatoriaDto,
    archivo: File,
  ) {
    setMensajeExito(null);
    setErrorVista(null);

    const errorValidacion = validarArchivoContraRequisito(
      archivo,
      requisito.tiposMimePermitidos,
      requisito.tamanioMaximoMb,
    );
    if (errorValidacion) {
      setErroresPorDocumento((prev) => ({ ...prev, [requisito.id]: errorValidacion }));
      return;
    }

    setErroresPorDocumento((prev) => {
      const copia = { ...prev };
      delete copia[requisito.id];
      return copia;
    });

    setSubiendoDocId(requisito.id);
    try {
      await cargarDocumentoBorrador(borradorId, requisito.id, archivo);
      await refrescarBorradorYResumen();
      setMensajeExito(`Se cargó correctamente "${requisito.nombre}".`);
    } catch (error) {
      setErrorVista(error);
      if (error instanceof ApiProblemError && error.status === 409) {
        await refrescarBorradorYResumen();
      }
    } finally {
      setSubiendoDocId(null);
    }
  }

  async function manejarEliminar(requisito: DocumentoRequeridoConvocatoriaDto) {
    setMensajeExito(null);
    setErrorVista(null);
    setEliminandoDocId(requisito.id);
    try {
      await eliminarDocumentoBorrador(borradorId, requisito.id);
      await refrescarBorradorYResumen();
      setMensajeExito(`Se eliminó el archivo de "${requisito.nombre}".`);
    } catch (error) {
      setErrorVista(error);
      if (error instanceof ApiProblemError && error.status === 409) {
        await refrescarBorradorYResumen();
      }
    } finally {
      setEliminandoDocId(null);
    }
  }

  async function manejarPrevisualizar(requisito: DocumentoRequeridoConvocatoriaDto) {
    setErrorVista(null);
    setPrevisualizandoDocId(requisito.id);
    try {
      const { url } = await obtenerPrevisualizacionDocumentoBorrador(borradorId, requisito.id);
      window.open(url, "_blank", "noopener,noreferrer");
    } catch (error) {
      setErrorVista(error);
    } finally {
      setPrevisualizandoDocId(null);
    }
  }

  async function confirmarEnvio() {
    setErrorVista(null);
    setEnviando(true);
    try {
      const postulacion = await enviarPostulacion(borradorId);
      setModalEnvioAbierto(false);
      router.push(`/mis-postulaciones/${referenciaRuta(postulacion.id)}`);
    } catch (error) {
      setModalEnvioAbierto(false);
      setErrorVista(error);
      if (error instanceof ApiProblemError && error.status === 409) {
        await refrescarBorradorYResumen();
      }
    } finally {
      setEnviando(false);
    }
  }

  async function confirmarDescarte() {
    setErrorVista(null);
    setDescartando(true);
    try {
      await descartarBorrador(borradorId, borrador?.version);
      setModalDescarteAbierto(false);
      router.push("/mis-postulaciones");
    } catch (error) {
      setModalDescarteAbierto(false);
      setErrorVista(error);
      if (error instanceof ApiProblemError && error.status === 409) {
        await refrescarBorradorYResumen();
      }
    } finally {
      setDescartando(false);
    }
  }

  if (cargando) {
    return (
      <div className="mx-auto max-w-[1140px] space-y-6">
        <Skeleton className="h-5 w-48" />
        <Skeleton className="h-14 w-96" />
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1fr)_360px]">
          <Skeleton className="h-96 rounded-xl" />
          <Skeleton className="h-80 rounded-xl" />
        </div>
      </div>
    );
  }

  if (!borrador) {
    return (
      <div className="mx-auto max-w-[1140px] space-y-5">
        <Link
          href="/mis-postulaciones"
          className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#64748B] hover:text-[#0F172A]"
        >
          <ArrowLeft className="h-3.5 w-3.5" />
          <span>Volver a Mis Postulaciones</span>
        </Link>
        <ProblemAlert
          error={
            errorVista
              ? humanizarErrorServidor(errorVista, mapaNombresErrores)
              : new Error("No se encontró el borrador solicitado.")
          }
          ocultarMetadatosTecnicos
        />
      </div>
    );
  }

  const obligatoriosCargados = borrador.obligatoriosCargados;
  const totalObligatorios = borrador.totalObligatorios;
  const porcentaje =
    totalObligatorios > 0
      ? Math.min(100, Math.round((obligatoriosCargados / totalObligatorios) * 100))
      : 100;
  const convocatoriaCerrada = Boolean(
    resumen?.fechaCierreConvocatoria &&
      new Date(resumen.fechaCierreConvocatoria).getTime() <= Date.now(),
  );
  const esEditable = borrador.estado === "EN_PROGRESO" && !convocatoriaCerrada;
  const metaEstadoBorrador = ETIQUETAS_ESTADO_BORRADOR[borrador.estado] ?? {
    label: borrador.estado,
    variant: "neutral" as const,
  };
  const puedeEnviar =
    esEditable && (resumen?.puedeEnviar ?? obligatoriosCargados >= totalObligatorios);
  const estadoPerfilMeta = resumen
    ? ETIQUETAS_ESTADO_PERFIL[resumen.postulante.estadoPerfil]
    : null;

  return (
    <div className="mx-auto max-w-[1140px] space-y-6">
      <Link
        href="/mis-postulaciones"
        className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#64748B] transition-colors hover:text-[#0F172A]"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        <span>Volver a Mis Postulaciones</span>
      </Link>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            {resumen?.nombreConvocatoria ?? nombrePrograma}
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            {nombrePrograma}
            {resumen?.fechaCierreConvocatoria
              ? ` · Cierre de postulación: ${formatearFechaCorta(resumen.fechaCierreConvocatoria)}`
              : ""}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5 self-start">
          <Badge variant={metaEstadoBorrador.variant} className="px-3 py-1 text-xs">
            {metaEstadoBorrador.label}
          </Badge>
          {esEditable && (
            <button
              type="button"
              onClick={() => setModalDescarteAbierto(true)}
              className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#FECACA] bg-white px-3 text-xs font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEF2F2]"
            >
              <Trash2 className="h-3.5 w-3.5" />
              <span>Descartar borrador</span>
            </button>
          )}
        </div>
      </div>

      {!esEditable && (
        <div className="flex items-start gap-2.5 rounded-xl border border-[#CBD5E1] bg-[#F8FAFC] px-4 py-3 text-xs text-[#334155]">
          <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#64748B]" />
          <p>
            <strong className="font-semibold">Modo solo lectura:</strong>{" "}
            {borrador.estado === "ENVIADO"
              ? "Este borrador ya fue enviado formalmente y sus documentos quedaron congelados."
              : borrador.estado === "DESCARTADO"
                ? "Este borrador fue descartado y ya no admite modificaciones."
                : "El plazo de recepción de la convocatoria ya cerró; no se pueden cargar ni enviar documentos."}
          </p>
        </div>
      )}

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

      <div className="grid grid-cols-1 gap-6 lg:grid-cols-[minmax(0,1fr)_360px] lg:items-start">
        <section className="space-y-4">
          <div className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
            <div className="flex flex-wrap items-center justify-between gap-2 text-sm">
              <h2 className="font-bold text-[#0F172A]">Documentos requeridos</h2>
              <span className="text-xs font-semibold text-[#EA580C]">
                {obligatoriosCargados} de {totalObligatorios} documentos obligatorios cargados
              </span>
            </div>
            <div className="mt-3 h-2 w-full overflow-hidden rounded-full bg-[#F1F5F9]">
              <div
                className="h-full rounded-full bg-[#F97316] transition-all duration-300"
                style={{ width: `${porcentaje}%` }}
              />
            </div>
          </div>

          {borrador.documentosRequeridos.map((requisito) => {
            const cargado = documentosCargadosPorRequerido.get(requisito.id);
            const subiendo = subiendoDocId === requisito.id;
            const eliminando = eliminandoDocId === requisito.id;
            const previsualizando = previsualizandoDocId === requisito.id;
            const dragOver = dragOverDocId === requisito.id;
            const errorDoc = erroresPorDocumento[requisito.id];
            const formatosTexto = obtenerEtiquetasFormatos(requisito.tiposMimePermitidos).join(
              ", ",
            );
            const acceptAttr = obtenerAcceptFormatos(requisito.tiposMimePermitidos);

            return (
              <article
                key={requisito.id}
                className={`rounded-xl border bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)] transition-colors ${
                  cargado ? "border-[#BBF7D0]" : "border-[#E2E8F0]"
                }`}
              >
                <input
                  ref={(el) => {
                    inputsArchivoRef.current[requisito.id] = el;
                  }}
                  type="file"
                  accept={acceptAttr}
                  className="hidden"
                  onChange={(e) => {
                    const archivo = e.target.files?.[0];
                    e.target.value = "";
                    if (archivo) {
                      void manejarSubidaArchivo(requisito, archivo);
                    }
                  }}
                />

                <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
                  <div className="min-w-0 flex-1 space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <h3 className="text-sm font-bold text-[#0F172A]">{requisito.nombre}</h3>
                      <Badge variant={requisito.obligatorio ? "warning" : "neutral"}>
                        {requisito.obligatorio ? "Obligatorio" : "Opcional"}
                      </Badge>
                      {cargado ? (
                        <Badge variant="success">Cargado</Badge>
                      ) : (
                        <Badge variant="neutral">Pendiente</Badge>
                      )}
                    </div>

                    {requisito.descripcion && (
                      <p className="text-xs text-[#64748B]">{textoVisible(requisito.descripcion, "—")}</p>
                    )}
                    <p className="text-[11px] font-medium text-[#64748B]">
                      Formatos: {formatosTexto} · Máx. {requisito.tamanioMaximoMb} MB
                    </p>
                  </div>

                  {cargado && (
                    <div className="flex shrink-0 flex-wrap items-center gap-1.5 sm:flex-nowrap">
                      <button
                        type="button"
                        disabled={previsualizando}
                        onClick={() => void manejarPrevisualizar(requisito)}
                        className="inline-flex h-8 items-center gap-1 whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs font-semibold text-[#334155] hover:bg-[#F8FAFC] disabled:opacity-60"
                      >
                        <Eye className="h-3.5 w-3.5" />
                        <span>{previsualizando ? "Abriendo..." : "Previsualizar"}</span>
                      </button>
                      {esEditable && (
                        <>
                          <button
                            type="button"
                            disabled={subiendo}
                            onClick={() => inputsArchivoRef.current[requisito.id]?.click()}
                            className="inline-flex h-8 items-center gap-1 whitespace-nowrap rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs font-semibold text-[#334155] hover:bg-[#F8FAFC] disabled:opacity-60"
                          >
                            <RefreshCw className={`h-3.5 w-3.5 ${subiendo ? "animate-spin" : ""}`} />
                            <span>{subiendo ? "Subiendo..." : "Reemplazar"}</span>
                          </button>
                          <button
                            type="button"
                            disabled={eliminando}
                            onClick={() => void manejarEliminar(requisito)}
                            className="inline-flex h-8 items-center gap-1 whitespace-nowrap rounded-lg border border-[#FECACA] bg-white px-2.5 text-xs font-semibold text-[#DC2626] hover:bg-[#FEF2F2] disabled:opacity-60"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                            <span>{eliminando ? "Eliminando..." : "Eliminar"}</span>
                          </button>
                        </>
                      )}
                    </div>
                  )}
                </div>

                {cargado ? (
                  <div className="mt-3 flex items-center gap-2 rounded-lg bg-[#F0FDF4] px-3 py-2 text-xs text-[#166534]">
                    <FileText className="h-4 w-4 shrink-0" />
                    <span className="truncate font-medium">{textoVisible(cargado.nombreArchivoOriginal, "Documento adjunto")}</span>
                    <span className="shrink-0 text-[#15803D]">
                      · {formatearTamanoArchivo(cargado.tamanioBytes)}
                    </span>
                  </div>
                ) : esEditable ? (
                  <div
                    role="button"
                    tabIndex={0}
                    onClick={() => inputsArchivoRef.current[requisito.id]?.click()}
                    onKeyDown={(e) => {
                      if (e.key === "Enter" || e.key === " ") {
                        e.preventDefault();
                        inputsArchivoRef.current[requisito.id]?.click();
                      }
                    }}
                    onDragOver={(e) => {
                      e.preventDefault();
                      setDragOverDocId(requisito.id);
                    }}
                    onDragLeave={() => setDragOverDocId(null)}
                    onDrop={(e) => {
                      e.preventDefault();
                      setDragOverDocId(null);
                      const archivo = e.dataTransfer.files?.[0];
                      if (archivo) {
                        void manejarSubidaArchivo(requisito, archivo);
                      }
                    }}
                    className={`mt-4 flex cursor-pointer flex-col items-center justify-center rounded-xl border-2 border-dashed px-4 py-6 text-center transition-colors ${
                      dragOver
                        ? "border-[#F97316] bg-[#FFF7ED]"
                        : "border-[#CBD5E1] bg-[#F8FAFC] hover:border-[#F97316]/60 hover:bg-[#FFF7ED]/50"
                    }`}
                  >
                    <span className="mb-2 flex h-10 w-10 items-center justify-center rounded-full bg-white text-[#EA580C] shadow-xs">
                      <UploadCloud className="h-5 w-5" />
                    </span>
                    <p className="text-xs font-semibold text-[#0F172A]">
                      {subiendo
                        ? "Subiendo archivo..."
                        : "Arrastra tu archivo aquí o haz clic para seleccionar"}
                    </p>
                    <p className="mt-0.5 text-[11px] text-[#64748B]">
                      Documento legible en formato {formatosTexto} (máx. {requisito.tamanioMaximoMb}{" "}
                      MB)
                    </p>
                  </div>
                ) : (
                  <div className="mt-3 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs text-[#64748B]">
                    Sin archivo adjunto (el borrador está en modo solo lectura).
                  </div>
                )}

                {errorDoc && (
                  <p className="mt-2.5 flex items-center gap-1.5 text-xs font-medium text-[#B91C1C]">
                    <AlertCircle className="h-3.5 w-3.5 shrink-0" />
                    <span>{errorDoc}</span>
                  </p>
                )}
              </article>
            );
          })}
        </section>

        <aside className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)] lg:sticky lg:top-24">
          <h2 className="text-base font-bold text-[#0F172A]">Resumen previo al envío</h2>

          {resumen ? (
            <div className="mt-4 space-y-4">
              <div className="space-y-2.5 text-xs">
                <div>
                  <p className="text-[10px] font-semibold uppercase tracking-wider text-[#94A3B8]">
                    Postulante
                  </p>
                  <p className="mt-0.5 font-semibold text-[#0F172A]">
                    {resumen.postulante.nombres} {resumen.postulante.apellidos}
                  </p>
                </div>

                <div className="grid grid-cols-2 gap-2">
                  <div>
                    <p className="text-[10px] font-semibold uppercase tracking-wider text-[#94A3B8]">
                      Documento
                    </p>
                    <p className="mt-0.5 font-medium text-[#0F172A]">
                      {resumen.postulante.documentoIdentidad}
                    </p>
                  </div>
                  <div>
                    <p className="text-[10px] font-semibold uppercase tracking-wider text-[#94A3B8]">
                      Estado de perfil
                    </p>
                    {estadoPerfilMeta && (
                      <Badge variant={estadoPerfilMeta.variant} className="mt-0.5">
                        {estadoPerfilMeta.label === "Perfil completo" ? "Completo" : "Incompleto"}
                      </Badge>
                    )}
                  </div>
                </div>

                <div>
                  <p className="text-[10px] font-semibold uppercase tracking-wider text-[#94A3B8]">
                    Correo electrónico
                  </p>
                  <p className="mt-0.5 truncate font-medium text-[#0F172A]">
                    {resumen.postulante.correoElectronico}
                  </p>
                </div>
              </div>

              <div className="space-y-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
                <p
                  className={`flex items-center gap-2 font-medium ${
                    resumen.postulante.estadoPerfil === "COMPLETO"
                      ? "text-[#166534]"
                      : "text-[#92400E]"
                  }`}
                >
                  {resumen.postulante.estadoPerfil === "COMPLETO" ? (
                    <CheckCircle2 className="h-4 w-4 shrink-0" />
                  ) : (
                    <AlertCircle className="h-4 w-4 shrink-0" />
                  )}
                  <span>
                    {resumen.postulante.estadoPerfil === "COMPLETO"
                      ? "Perfil completo"
                      : "Perfil socioeconómico incompleto"}
                  </span>
                </p>

                <p
                  className={`flex items-center gap-2 font-medium ${
                    resumen.documentosObligatoriosFaltantes.length === 0
                      ? "text-[#166534]"
                      : "text-[#475569]"
                  }`}
                >
                  {resumen.documentosObligatoriosFaltantes.length === 0 ? (
                    <CheckCircle2 className="h-4 w-4 shrink-0" />
                  ) : (
                    <AlertCircle className="h-4 w-4 shrink-0 text-[#D97706]" />
                  )}
                  <span>
                    Documentos obligatorios: {resumen.obligatoriosCargados}/
                    {resumen.totalObligatorios} cargados
                  </span>
                </p>

                {resumen.documentosObligatoriosFaltantes.length > 0 && (
                  <ul className="mt-1 space-y-1 pl-6 text-[11px] text-[#92400E]">
                    {resumen.documentosObligatoriosFaltantes.map((faltante) => (
                      <li key={faltante.documentoRequeridoId}>• Falta: {faltante.nombre}</li>
                    ))}
                  </ul>
                )}
              </div>

              <div className="flex items-start gap-2 text-xs text-[#64748B]">
                <Lock className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#94A3B8]" />
                <span>
                  Al enviar, tus documentos quedarán congelados para revisión del equipo evaluador.
                </span>
              </div>

              {resumen.postulante.estadoPerfil !== "COMPLETO" && (
                <Link
                  href="/mi-perfil"
                  className="block text-center text-xs font-semibold text-[#EA580C] hover:underline"
                >
                  Ir a completar Mi Perfil →
                </Link>
              )}

              <button
                type="button"
                disabled={!puedeEnviar}
                onClick={() => setModalEnvioAbierto(true)}
                className="inline-flex h-10 w-full items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
              >
                <Send className="h-4 w-4" />
                <span>Enviar postulación</span>
              </button>
            </div>
          ) : (
            <div className="mt-4 space-y-3">
              <p className="text-xs text-[#64748B]">
                No fue posible cargar el resumen previo. Intenta recargar la página antes de
                enviar.
              </p>
              <button
                type="button"
                onClick={() => void refrescarBorradorYResumen()}
                className="inline-flex h-9 w-full items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                <span>Reintentar resumen</span>
              </button>
            </div>
          )}
        </aside>
      </div>

      <Modal
        open={modalEnvioAbierto}
        onClose={() => !enviando && setModalEnvioAbierto(false)}
        eyebrow="Confirmación de envío"
        title="¿Enviar postulación formalmente?"
        subtitle="Una vez enviada, no podrás modificar los documentos cargados salvo que se te solicite una subsanación."
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={enviando}
              onClick={() => setModalEnvioAbierto(false)}
              className="inline-flex h-9 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              disabled={enviando}
              onClick={() => void confirmarEnvio()}
              className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C] disabled:opacity-60"
            >
              <Send className="h-3.5 w-3.5" />
              <span>{enviando ? "Enviando..." : "Confirmar y enviar"}</span>
            </button>
          </>
        }
      >
        <div className="space-y-3 text-sm text-[#475569]">
          <p>
            Estás a punto de enviar tu expediente para{" "}
            <strong className="text-[#0F172A]">
              {resumen?.nombreConvocatoria ?? nombrePrograma}
            </strong>
            .
          </p>
          <p className="rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-2.5 text-xs text-[#9A3412]">
            Al confirmar, el sistema congelará tus documentos y verificará automáticamente tu
            elegibilidad inicial con base en los criterios de la convocatoria.
          </p>
        </div>
      </Modal>

      <Modal
        open={modalDescarteAbierto}
        onClose={() => !descartando && setModalDescarteAbierto(false)}
        eyebrow="Descartar borrador"
        title="¿Descartar este borrador de postulación?"
        subtitle={resumen?.nombreConvocatoria ?? nombrePrograma}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={descartando}
              onClick={() => setModalDescarteAbierto(false)}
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
