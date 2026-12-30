"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState } from "react";
import Link from "next/link";
import { useSession } from "next-auth/react";
import {
  AlertTriangle,
  ArrowLeft,
  CalendarDays,
  CheckCircle2,
  Clock,
  ExternalLink,
  Eye,
  FileText,
  History,
  IdCard,
  Mail,
  RotateCcw,
  ShieldAlert,
  ShieldCheck,
  UserRound,
  XCircle,
} from "lucide-react";
import { AnularElegibilidadModal } from "@/components/admision/anular-elegibilidad-modal";
import { ReabrirSubsanacionModal } from "@/components/admision/reabrir-subsanacion-modal";
import { RechazarDocumentoModal } from "@/components/admision/rechazar-documento-modal";
import {
  formatearFechaCorta,
  formatearFechaHoraCorta,
  formatearTamanoArchivo,
  humanizarValorReglaElegibilidad,
  obtenerEstadoDocumentoMeta,
  obtenerEstadoPostulacionMeta,
  obtenerEtiquetaReglaElegibilidad,
  obtenerEtiquetasFormatos,
  sanitizarTextoSinUuids,
} from "@/components/postulante/postulante-formatters";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import type {
  DocumentoPostulacionDto,
  HistorialEstadoPostulacionDto,
  PostulacionDto,
  VerificacionElegibilidadDto,
} from "@/lib/api/ms-pos/postulante.types";
import {
  aprobarDocumentoPostulacion,
  construirUrlArchivoDocumentoPostulacion,
  obtenerPostulacionEquipo,
  obtenerVerificacionElegibilidadEquipo,
} from "@/lib/api/ms-pos/revision-postulaciones.service";
import { obtenerConvocatoriaPorId } from "@/lib/api/ms-prg/convocatorias.service";
import type { ConvocatoriaDetalleDto, DocumentoRequeridoDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

export interface ExpedienteRevisionViewProps {
  postulacionId: string;
}

const PERMISOS_LECTURA_EQUIPO = [
  "postulaciones:leer_todas",
  "postulaciones:revisar_documentos",
] as const;

function colorPuntoHistorial(estadoNuevo: string): string {
  const clave = estadoNuevo.trim().toUpperCase();
  switch (clave) {
    case "EN_VERIFICACION":
      return "bg-[#2563EB]";
    case "EN_EVALUACION":
      return "bg-[#F97316]";
    case "OTORGADA":
      return "bg-[#10B981]";
    case "NO_ELEGIBLE":
    case "RECHAZADA":
      return "bg-[#EF4444]";
    default:
      return "bg-[#64748B]";
  }
}

function esDocumentoConProrrogaActiva(doc: DocumentoPostulacionDto): boolean {
  return doc.estado === "NO_SUBSANADO" && (doc.puedeSubsanar || !doc.congelado);
}

function iconoEstadoDocumentoLista(estado: string, seleccionado: boolean, prorrogaActiva = false) {
  if (estado === "APROBADO") {
    return <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />;
  }
  if (prorrogaActiva) {
    return <Clock className="h-4 w-4 shrink-0 text-[#D97706]" />;
  }
  if (estado === "RECHAZADO" || estado === "NO_SUBSANADO") {
    return <XCircle className="h-4 w-4 shrink-0 text-[#DC2626]" />;
  }
  if (seleccionado) {
    return <Eye className="h-4 w-4 shrink-0 text-[#EA580C]" />;
  }
  return <FileText className="h-4 w-4 shrink-0 text-[#94A3B8]" />;
}

export function ExpedienteRevisionView({ postulacionId }: ExpedienteRevisionViewProps) {
  const { data: session, status: estadoSesion } = useSession();
  const permisos = session?.user?.permissions ?? [];
  const puedeVer = tieneAlgunPermiso(permisos, PERMISOS_LECTURA_EQUIPO);
  const puedeRevisar = tienePermiso(permisos, "postulaciones:revisar_documentos");

  const [postulacion, setPostulacion] = useState<PostulacionDto | null>(null);
  const [verificacion, setVerificacion] = useState<VerificacionElegibilidadDto | null>(null);
  const [convocatoria, setConvocatoria] = useState<ConvocatoriaDetalleDto | null>(null);
  const [cargando, setCargando] = useState(true);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [docSeleccionadoId, setDocSeleccionadoId] = useState<string | null>(null);
  const [versionSeleccionada, setVersionSeleccionada] = useState<number | null>(null);
  const [errorImagenVisor, setErrorImagenVisor] = useState(false);

  const [aprobando, setAprobando] = useState(false);
  const [modalAprobarAbierto, setModalAprobarAbierto] = useState(false);
  const [modalRechazarAbierto, setModalRechazarAbierto] = useState(false);
  const [modalReabrirAbierto, setModalReabrirAbierto] = useState(false);
  const [modalAnularAbierto, setModalAnularAbierto] = useState(false);

  const cargarExpediente = useCallback(async () => {
    if (!puedeVer) {
      setCargando(false);
      return;
    }

    setCargando(true);
    setErrorCarga(null);
    try {
      const detalle = await obtenerPostulacionEquipo(postulacionId);
      setPostulacion(detalle);
      setVerificacion(detalle.verificacionElegibilidad ?? null);

      const [resVerif, resConv] = await Promise.allSettled([
        obtenerVerificacionElegibilidadEquipo(postulacionId),
        obtenerConvocatoriaPorId(detalle.convocatoriaId),
      ]);

      if (resVerif.status === "fulfilled") {
        setVerificacion(resVerif.value);
      }
      if (resConv.status === "fulfilled") {
        setConvocatoria(resConv.value);
      }

      setDocSeleccionadoId((prev) => {
        if (prev && detalle.documentos.some((d) => d.documentoRequeridoId === prev)) {
          return prev;
        }
        const corregido = detalle.documentos.find((d) => d.estado === "CORREGIDO");
        return corregido?.documentoRequeridoId ?? detalle.documentos[0]?.documentoRequeridoId ?? null;
      });
    } catch (error) {
      setErrorCarga(error);
    } finally {
      setCargando(false);
    }
  }, [postulacionId, puedeVer]);

  useEffect(() => {
    if (estadoSesion === "loading") return;
    void cargarExpediente();
  }, [cargarExpediente, estadoSesion]);

  const mapaRequisitos = useMemo(() => {
    const mapa = new Map<string, DocumentoRequeridoDto>();
    for (const req of convocatoria?.documentosRequeridos ?? []) {
      mapa.set(req.id, req);
    }
    return mapa;
  }, [convocatoria]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    if (convocatoria) {
      mapa.set(convocatoria.id, convocatoria.nombre);
      for (const req of convocatoria.documentosRequeridos ?? []) {
        mapa.set(req.id, req.nombre);
      }
    }
    return mapa;
  }, [convocatoria]);

  const documentosOrdenados = useMemo(() => {
    if (!postulacion) return [];
    return [...postulacion.documentos].sort((a, b) => {
      const reqA = mapaRequisitos.get(a.documentoRequeridoId);
      const reqB = mapaRequisitos.get(b.documentoRequeridoId);
      if (reqA && reqB && reqA.obligatorio !== reqB.obligatorio) {
        return reqA.obligatorio ? -1 : 1;
      }
      return (reqA?.nombre ?? a.nombreArchivoOriginal).localeCompare(
        reqB?.nombre ?? b.nombreArchivoOriginal,
        "es",
      );
    });
  }, [mapaRequisitos, postulacion]);

  const docSeleccionado = useMemo(
    () =>
      documentosOrdenados.find((d) => d.documentoRequeridoId === docSeleccionadoId) ??
      documentosOrdenados[0] ??
      null,
    [docSeleccionadoId, documentosOrdenados],
  );

  useEffect(() => {
    if (!docSeleccionado) {
      setVersionSeleccionada(null);
      return;
    }
    setVersionSeleccionada(docSeleccionado.versionActual);
    setErrorImagenVisor(false);
  }, [docSeleccionado?.documentoRequeridoId, docSeleccionado?.versionActual, docSeleccionado]);

  const historialVersionesDesc = useMemo(() => {
    if (!docSeleccionado) return [];
    return [...docSeleccionado.historial].sort((a, b) => b.numeroVersion - a.numeroVersion);
  }, [docSeleccionado]);

  const versionActivaInfo = useMemo(() => {
    if (!docSeleccionado) return null;
    const numero = versionSeleccionada ?? docSeleccionado.versionActual;
    const enHistorial = docSeleccionado.historial.find((h) => h.numeroVersion === numero);
    if (enHistorial) {
      return {
        numeroVersion: enHistorial.numeroVersion,
        esActual: enHistorial.numeroVersion === docSeleccionado.versionActual,
        nombreArchivo: enHistorial.nombreArchivoOriginal,
        tipoMime: enHistorial.tipoMime,
        tamanioBytes: enHistorial.tamanioBytes,
        estado: enHistorial.estado,
        observacion: enHistorial.observacion,
      };
    }
    return {
      numeroVersion: docSeleccionado.versionActual,
      esActual: true,
      nombreArchivo: docSeleccionado.nombreArchivoOriginal,
      tipoMime: docSeleccionado.tipoMime,
      tamanioBytes: docSeleccionado.tamanioBytes,
      estado: docSeleccionado.estado,
      observacion: null,
    };
  }, [docSeleccionado, versionSeleccionada]);

  const totalDocs = postulacion?.documentos.length ?? 0;
  const totalAprobados =
    postulacion?.documentos.filter((d) => d.estado === "APROBADO").length ?? 0;
  const puedeReabrirSubsanacion = Boolean(
    puedeRevisar &&
      postulacion?.estado === "NO_ELEGIBLE" &&
      postulacion?.causaNoElegibilidad === "DOCUMENTACION_NO_SUBSANADA",
  );

  const historialEstadosDesc = useMemo<HistorialEstadoPostulacionDto[]>(() => {
    const eventos = [...(postulacion?.historialEstados ?? [])].sort(
      (a, b) => new Date(b.fechaCambio).getTime() - new Date(a.fechaCambio).getTime(),
    );
    return eventos;
  }, [postulacion]);

  const nombreDocumentoActivo = docSeleccionado
    ? textoVisible(mapaRequisitos.get(docSeleccionado.documentoRequeridoId)?.nombre ??
      docSeleccionado.nombreArchivoOriginal, "Documento")
    : "Documento";

  const puedeDecidirSobreDocActivo = Boolean(
    puedeRevisar &&
      postulacion?.estado === "EN_VERIFICACION" &&
      docSeleccionado &&
      versionActivaInfo?.esActual &&
      (docSeleccionado.estado === "CARGADO" ||
        docSeleccionado.estado === "EN_REVISION" ||
        docSeleccionado.estado === "CORREGIDO"),
  );

  const esUltimoObligatorio = useMemo(() => {
    if (!postulacion || !docSeleccionado) return false;
    const reqActual = mapaRequisitos.get(docSeleccionado.documentoRequeridoId);
    if (!reqActual?.obligatorio) return false;
    const otrosObligatorios = postulacion.documentos.filter((d) => {
      if (d.documentoRequeridoId === docSeleccionado.documentoRequeridoId) return false;
      return mapaRequisitos.get(d.documentoRequeridoId)?.obligatorio === true;
    });
    return otrosObligatorios.every((d) => d.estado === "APROBADO");
  }, [docSeleccionado, mapaRequisitos, postulacion]);

  const opcionalesPendientes = useMemo(() => {
    if (!postulacion) return [];
    return postulacion.documentos
      .filter((d) => {
        const req = mapaRequisitos.get(d.documentoRequeridoId);
        if (req?.obligatorio !== false) return false;
        return d.estado === "CARGADO" || d.estado === "EN_REVISION" || d.estado === "CORREGIDO";
      })
      .map(
        (d) =>
          textoVisible(mapaRequisitos.get(d.documentoRequeridoId)?.nombre ?? d.nombreArchivoOriginal, "Documento"),
      );
  }, [mapaRequisitos, postulacion]);

  async function manejarAprobarDocumento() {
    if (!postulacion || !docSeleccionado) return;
    setAprobando(true);
    setErrorAccion(null);
    setMensajeExito(null);
    try {
      const actualizado = await aprobarDocumentoPostulacion(
        postulacion.id,
        docSeleccionado.documentoRequeridoId,
      );
      if (actualizado.estado === "EN_EVALUACION" && postulacion.estado !== "EN_EVALUACION") {
        setMensajeExito(
          `${nombreDocumentoActivo} aprobado. Todos los documentos obligatorios quedaron conformes y el expediente avanzó automáticamente a En evaluación.`,
        );
      } else {
        setMensajeExito(`${nombreDocumentoActivo} marcado como aprobado.`);
      }
      setModalAprobarAbierto(false);
      await cargarExpediente();
    } catch (error) {
      setModalAprobarAbierto(false);
      setErrorAccion(error);
    } finally {
      setAprobando(false);
    }
  }

  if (estadoSesion !== "loading" && !puedeVer) {
    return (
      <div className="space-y-6">
        <Link
          href="/postulaciones"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-[#475569] hover:text-[#0F172A]"
        >
          <ArrowLeft className="h-4 w-4" />
          Volver a Revisión de Postulaciones
        </Link>
        <div className="rounded-xl border border-[#E2E8F0] bg-white p-8 text-center shadow-xs">
          <span className="mx-auto flex h-12 w-12 items-center justify-center rounded-full bg-[#FEF2F2] text-[#DC2626]">
            <ShieldAlert className="h-6 w-6" />
          </span>
          <h1 className="mt-4 font-display text-xl font-semibold text-[#0F172A]">
            Acceso restringido
          </h1>
          <p className="mx-auto mt-1.5 max-w-md text-sm text-[#475569]">
            Tu perfil no tiene autorización para revisar expedientes de postulación.
          </p>
        </div>
      </div>
    );
  }

  if (cargando) {
    return (
      <div className="space-y-6">
        <Skeleton className="h-5 w-56 rounded" />
        <Skeleton className="h-32 w-full rounded-xl" />
        <div className="grid grid-cols-1 gap-6 lg:grid-cols-12">
          <Skeleton className="h-96 rounded-xl lg:col-span-4" />
          <Skeleton className="h-96 rounded-xl lg:col-span-8" />
        </div>
        <Skeleton className="h-56 w-full rounded-xl" />
      </div>
    );
  }

  if (errorCarga || !postulacion) {
    return (
      <div className="space-y-6">
        <Link
          href="/postulaciones"
          className="inline-flex items-center gap-1.5 text-sm font-medium text-[#475569] hover:text-[#0F172A]"
        >
          <ArrowLeft className="h-4 w-4" />
          Volver a Revisión de Postulaciones
        </Link>
        <ProblemAlert
          error={humanizarErrorServidor(errorCarga, mapaNombresErrores)}
          ocultarMetadatosTecnicos
        />
      </div>
    );
  }

  const estadoMeta = obtenerEstadoPostulacionMeta(postulacion.estado);
  const urlArchivoVisor =
    docSeleccionado && versionActivaInfo
      ? construirUrlArchivoDocumentoPostulacion(
          postulacion.id,
          docSeleccionado.documentoRequeridoId,
          versionActivaInfo.numeroVersion,
        )
      : null;
  const esImagen = versionActivaInfo?.tipoMime.toLowerCase().startsWith("image/") ?? false;
  const esPdf = versionActivaInfo?.tipoMime.toLowerCase().includes("pdf") ?? false;

  const nombrePostulante = postulacion.postulante
    ? `${postulacion.postulante.nombres} ${postulacion.postulante.apellidos}`.trim()
    : "Postulante";

  return (
    <div className="space-y-6">
      <Link
        href="/postulaciones"
        className="inline-flex items-center gap-1.5 text-sm font-medium text-[#475569] transition-colors hover:text-[#0F172A]"
      >
        <ArrowLeft className="h-4 w-4" />
        Volver a Revisión de Postulaciones
      </Link>

      {/* Cabecera del expediente */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
        <div className="flex flex-col gap-5 lg:flex-row lg:items-center lg:justify-between">
          <div className="min-w-0 space-y-2.5">
            <div className="flex flex-wrap items-center gap-2">
              <span className="inline-flex items-center rounded-md border border-[#E2E8F0] bg-[#F1F5F9] px-2.5 py-0.5 font-mono text-xs font-semibold text-[#334155]">
                {textoVisible(postulacion.codigoPostulacion, referenciaVisible(postulacion.id, "Postulación"))}
              </span>
              <Badge variant={estadoMeta.variant}>{estadoMeta.label}</Badge>
            </div>

            <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-[26px]">
              {textoVisible(convocatoria?.nombre, "Expediente de postulación")}
            </h1>

            <div className="flex flex-wrap items-center gap-x-4 gap-y-1.5 text-xs text-[#475569]">
              <span className="inline-flex items-center gap-1.5 font-medium text-[#0F172A]">
                <UserRound className="h-3.5 w-3.5 text-[#94A3B8]" />
                {textoVisible(nombrePostulante, "Postulante")}
              </span>
              {postulacion.postulante?.documentoIdentidad && (
                <span className="inline-flex items-center gap-1.5">
                  <IdCard className="h-3.5 w-3.5 text-[#94A3B8]" />
                  Cédula {postulacion.postulante.documentoIdentidad}
                </span>
              )}
              {postulacion.postulante?.correoElectronico && (
                <span className="inline-flex items-center gap-1.5">
                  <Mail className="h-3.5 w-3.5 text-[#94A3B8]" />
                  {postulacion.postulante.correoElectronico}
                </span>
              )}
              <span className="inline-flex items-center gap-1.5">
                <CalendarDays className="h-3.5 w-3.5 text-[#94A3B8]" />
                Enviada el {formatearFechaCorta(postulacion.fechaEnvio)}
              </span>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2.5 shrink-0">
            <span className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs font-semibold text-[#0F172A]">
              <CheckCircle2 className="h-4 w-4 text-[#F97316]" />
              {totalAprobados} de {totalDocs} documentos aprobados
            </span>

            {puedeReabrirSubsanacion && (
                <button
                  type="button"
                  onClick={() => setModalReabrirAbierto(true)}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] shadow-2xs transition-colors hover:border-[#FED7AA] hover:bg-[#FFF7ED] hover:text-[#EA580C]"
                >
                  <RotateCcw className="h-3.5 w-3.5" />
                  Reabrir plazo de subsanación
                </button>
              )}
          </div>
        </div>
      </section>

      {mensajeExito && (
        <div
          role="status"
          className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-sm text-[#166534]"
        >
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
            <span className="font-medium">{mensajeExito}</span>
          </div>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold underline-offset-2 hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <ProblemAlert
        error={humanizarErrorServidor(errorAccion, mapaNombresErrores)}
        ocultarMetadatosTecnicos
        onDismiss={() => setErrorAccion(null)}
      />

      {postulacion.estado !== "EN_VERIFICACION" && (
        <div
          role="status"
          className="flex items-start gap-3 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3.5 text-sm text-[#1E3A8A]"
        >
          <Eye className="mt-0.5 h-5 w-5 shrink-0 text-[#2563EB]" />
          <div className="space-y-0.5">
            <p className="font-semibold">Expediente en modo solo lectura</p>
            <p className="text-xs leading-relaxed text-[#1E40AF]">
              {postulacion.estado === "NO_ELEGIBLE" &&
              postulacion.causaNoElegibilidad === "DOCUMENTACION_NO_SUBSANADA"
                ? "Este expediente quedó en estado No elegible por plazo de subsanación vencido. Si corresponde una prórroga, usa el botón «Reabrir plazo de subsanación» en la parte superior."
                : postulacion.estado === "NO_ELEGIBLE" &&
                    postulacion.causaNoElegibilidad === "REGLA_ELEGIBILIDAD"
                  ? `Este expediente fue dictaminado como No elegible en la verificación automática. Los documentos están en modo solo lectura.${
                      verificacion?.puedeAnularElegibilidad
                        ? " Puedes registrar una excepción desde el bloque Verificación de elegibilidad."
                        : ""
                    }`
                  : `Este expediente se encuentra en estado ${estadoMeta.label}; los documentos se muestran únicamente para consulta y no admiten aprobaciones ni rechazos en esta etapa.`}
            </p>
          </div>
        </div>
      )}

      {/* Workbench de Revisión Documental (2 columnas) */}
      <section className="grid grid-cols-1 gap-6 lg:grid-cols-12">
        {/* Columna izquierda: lista de documentos */}
        <aside className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs lg:col-span-4 lg:self-start">
          <div className="mb-3 flex items-center justify-between">
            <h2 className="font-display text-sm font-semibold text-[#0F172A]">
              Documentos del expediente
            </h2>
            <span className="text-xs text-[#64748B]">
              {totalDocs} {totalDocs === 1 ? "archivo" : "archivos"}
            </span>
          </div>

          <div className="space-y-2.5">
            {documentosOrdenados.map((doc) => {
              const req = mapaRequisitos.get(doc.documentoRequeridoId);
              const nombre = textoVisible(req?.nombre ?? doc.nombreArchivoOriginal, "Documento");
              const esObligatorio = req?.obligatorio;
              const seleccionado = doc.documentoRequeridoId === docSeleccionado?.documentoRequeridoId;
              const prorrogaActiva = esDocumentoConProrrogaActiva(doc);
              const metaEstado = obtenerEstadoDocumentoMeta(doc.estado);
              const formato = obtenerEtiquetasFormatos([doc.tipoMime])[0] ?? "Archivo";

              return (
                <button
                  key={doc.id}
                  type="button"
                  onClick={() => setDocSeleccionadoId(doc.documentoRequeridoId)}
                  className={`w-full rounded-xl border p-3.5 text-left transition-all ${
                    seleccionado
                      ? "border-[#F97316] bg-[#FFF7ED] shadow-2xs"
                      : "border-[#E2E8F0] bg-white hover:border-[#CBD5E1] hover:bg-[#F8FAFC]"
                  }`}
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="min-w-0 flex-1 space-y-1.5">
                      <p className="truncate text-sm font-semibold text-[#0F172A]">{nombre}</p>
                      <div className="flex flex-wrap items-center gap-1.5">
                        {esObligatorio !== undefined && (
                          <span className="inline-flex items-center rounded-full border border-[#E2E8F0] bg-[#F8FAFC] px-2 py-0.5 text-[11px] font-medium text-[#475569]">
                            {esObligatorio ? "Obligatorio" : "Opcional"}
                          </span>
                        )}
                        {prorrogaActiva ? (
                          <Badge variant="warning">Prórroga activa</Badge>
                        ) : (
                          <Badge variant={metaEstado.variant}>{metaEstado.label}</Badge>
                        )}
                      </div>
                      <p
                        className={`text-xs ${
                          seleccionado ? "font-medium text-[#EA580C]" : "text-[#64748B]"
                        }`}
                      >
                        v{doc.versionActual} · {formato} · {formatearTamanoArchivo(doc.tamanioBytes)}
                      </p>
                    </div>
                    {iconoEstadoDocumentoLista(doc.estado, seleccionado, prorrogaActiva)}
                  </div>
                </button>
              );
            })}
          </div>
        </aside>

        {/* Columna derecha: visor y decisiones */}
        <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs lg:col-span-8">
          {docSeleccionado && versionActivaInfo ? (
            <>
              <div className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
                <div className="min-w-0">
                  <h2 className="truncate font-display text-base font-semibold text-[#0F172A]">
                    {nombreDocumentoActivo}
                  </h2>
                  <p className="mt-0.5 truncate text-xs text-[#64748B]">
                    {textoVisible(versionActivaInfo.nombreArchivo, "Archivo")} ·{" "}
                    {formatearTamanoArchivo(versionActivaInfo.tamanioBytes)} · Versión{" "}
                    {versionActivaInfo.numeroVersion}
                    {versionActivaInfo.esActual ? " (actual)" : " (histórica)"}
                  </p>
                </div>

                <div className="flex flex-wrap items-center gap-2 shrink-0">
                  {historialVersionesDesc.length > 1 && (
                    <div className="relative inline-flex items-center">
                      <History className="pointer-events-none absolute left-2.5 h-3.5 w-3.5 text-[#475569]" />
                      <label htmlFor="selector-version-documento" className="sr-only">
                        Seleccionar versión del documento
                      </label>
                      <select
                        id="selector-version-documento"
                        value={versionActivaInfo.numeroVersion}
                        onChange={(e) => {
                          setVersionSeleccionada(Number(e.target.value));
                          setErrorImagenVisor(false);
                        }}
                        className="h-8 rounded-lg border border-[#CBD5E1] bg-white pl-8 pr-8 text-xs font-semibold text-[#0F172A] shadow-2xs transition-colors hover:border-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#FED7AA]"
                      >
                        {historialVersionesDesc.map((ver) => {
                          const esUltima = ver.numeroVersion === docSeleccionado.versionActual;
                          return (
                            <option key={ver.id} value={ver.numeroVersion}>
                              Versión {ver.numeroVersion}
                              {esUltima ? " (Actual)" : ""} · {formatearFechaCorta(ver.fechaRegistro)}
                            </option>
                          );
                        })}
                      </select>
                    </div>
                  )}

                  {urlArchivoVisor && (
                    <a
                      href={urlArchivoVisor}
                      target="_blank"
                      rel="noopener noreferrer"
                      className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                    >
                      <ExternalLink className="h-3.5 w-3.5" />
                      Abrir en nueva pestaña
                    </a>
                  )}
                </div>
              </div>

              <div className="space-y-4 p-5">
                {/* Banner contextual de subsanación / rechazo / vencimiento */}
                {docSeleccionado.estado === "CORREGIDO" && (
                  <div className="flex items-start gap-2.5 rounded-lg border border-[#FDE68A] bg-[#FEF9C3]/70 px-4 py-3 text-xs text-[#854D0E]">
                    <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#CA8A04]" />
                    <p>
                      <strong className="font-semibold">
                        Subsanado por el postulante
                      </strong>
                      {docSeleccionado.motivoRechazo
                        ? ` tras rechazo previo: «${sanitizarTextoSinUuids(docSeleccionado.motivoRechazo)}».`
                        : ". Revisa la nueva versión cargada antes de emitir tu decisión."}
                    </p>
                  </div>
                )}

                {docSeleccionado.estado === "RECHAZADO" && (
                  <div className="flex items-start gap-2.5 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-xs text-[#991B1B]">
                    <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
                    <div className="space-y-0.5">
                      <p className="font-semibold">Documento rechazado · En espera de subsanación</p>
                      {docSeleccionado.motivoRechazo && (
                        <p>Motivo: «{sanitizarTextoSinUuids(docSeleccionado.motivoRechazo)}»</p>
                      )}
                      {docSeleccionado.fechaLimiteCorreccion && (
                        <p className="inline-flex items-center gap-1 font-medium">
                          <Clock className="h-3 w-3" />
                          Fecha límite: {formatearFechaHoraCorta(docSeleccionado.fechaLimiteCorreccion)}
                        </p>
                      )}
                    </div>
                  </div>
                )}

                {docSeleccionado.estado === "NO_SUBSANADO" &&
                  (esDocumentoConProrrogaActiva(docSeleccionado) ? (
                    <div className="flex items-start gap-2.5 rounded-lg border border-[#FDE68A] bg-[#FEF9C3]/70 px-4 py-3 text-xs text-[#854D0E]">
                      <Clock className="mt-0.5 h-4 w-4 shrink-0 text-[#CA8A04]" />
                      <div className="space-y-1">
                        <p className="font-semibold">
                          Prórroga de subsanación activa · En espera del postulante
                        </p>
                        <p>
                          El plazo de subsanación fue reabierto. El postulante puede cargar una
                          nueva versión corregida de este documento antes de la fecha límite.
                        </p>
                        {docSeleccionado.fechaLimiteCorreccion && (
                          <p className="inline-flex items-center gap-1 font-medium">
                            <Clock className="h-3 w-3" />
                            Nueva fecha límite:{" "}
                            {formatearFechaHoraCorta(docSeleccionado.fechaLimiteCorreccion)}
                          </p>
                        )}
                        {postulacion.justificacionUltimaReapertura && (
                          <p>
                            Justificación registrada: «
                            {sanitizarTextoSinUuids(postulacion.justificacionUltimaReapertura)}»
                          </p>
                        )}
                      </div>
                    </div>
                  ) : (
                    <div className="flex items-start gap-2.5 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-xs text-[#991B1B]">
                      <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
                      <p>
                        El plazo de subsanación venció sin recibir una corrección.
                        {puedeReabrirSubsanacion ? (
                          <>
                            {" "}
                            Puedes habilitar una prórroga excepcional desde{" "}
                            <strong>Reabrir plazo de subsanación</strong>.
                          </>
                        ) : null}
                      </p>
                    </div>
                  ))}

                {/* Área de previsualización embebida */}
                <div className="flex min-h-[420px] items-center justify-center overflow-hidden rounded-lg border border-[#E2E8F0] bg-[#F1F5F9] p-3">
                  {urlArchivoVisor && esPdf ? (
                    <iframe
                      key={urlArchivoVisor}
                      src={urlArchivoVisor}
                      title={`Previsualización de ${nombreDocumentoActivo}`}
                      className="h-[500px] w-full rounded-md border border-[#E2E8F0] bg-white"
                    />
                  ) : urlArchivoVisor && esImagen && !errorImagenVisor ? (
                    // eslint-disable-next-line @next/next/no-img-element
                    <img
                      key={urlArchivoVisor}
                      src={urlArchivoVisor}
                      alt={`Previsualización de ${nombreDocumentoActivo}`}
                      onError={() => setErrorImagenVisor(true)}
                      className="max-h-[500px] w-auto rounded-md bg-white object-contain shadow-sm"
                    />
                  ) : (
                    <div className="space-y-3 p-6 text-center">
                      <FileText className="mx-auto h-10 w-10 text-[#94A3B8]" />
                      <p className="text-sm font-medium text-[#334155]">
                        No se pudo mostrar la vista previa dentro de la página.
                      </p>
                      {urlArchivoVisor && (
                        <a
                          href={urlArchivoVisor}
                          target="_blank"
                          rel="noopener noreferrer"
                          className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] shadow-2xs hover:bg-[#F8FAFC]"
                        >
                          <ExternalLink className="h-3.5 w-3.5" />
                          Abrir archivo en nueva pestaña
                        </a>
                      )}
                    </div>
                  )}
                </div>
              </div>

              {/* Barra inferior de decisión del revisor */}
              {puedeDecidirSobreDocActivo ? (
                <div className="flex flex-wrap items-center justify-end gap-3 border-t border-[#E2E8F0] bg-[#F8FAFC]/60 px-5 py-3.5">
                  <button
                    type="button"
                    disabled={aprobando}
                    onClick={() => setModalRechazarAbierto(true)}
                    className="inline-flex items-center gap-1.5 rounded-lg border border-[#FECACA] bg-white px-4 py-2 text-xs font-semibold text-[#DC2626] transition-colors hover:bg-[#FEF2F2] disabled:opacity-50"
                  >
                    <XCircle className="h-4 w-4" />
                    Rechazar y solicitar subsanación
                  </button>
                  <button
                    type="button"
                    disabled={aprobando}
                    onClick={() => setModalAprobarAbierto(true)}
                    className="inline-flex items-center gap-1.5 rounded-lg bg-[#10B981] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#059669] disabled:opacity-60"
                  >
                    <CheckCircle2 className="h-4 w-4" />
                    Aprobar documento
                  </button>
                </div>
              ) : postulacion.estado === "EN_VERIFICACION" || !versionActivaInfo.esActual ? (
                <div className="flex flex-wrap items-center justify-between gap-2 border-t border-[#E2E8F0] bg-[#F8FAFC]/60 px-5 py-3 text-xs text-[#475569]">
                  <span className="inline-flex items-center gap-1.5">
                    {docSeleccionado.estado === "APROBADO" && versionActivaInfo.esActual ? (
                      <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
                    ) : (
                      <Eye className="h-4 w-4 shrink-0 text-[#64748B]" />
                    )}
                    <span>
                      {!versionActivaInfo.esActual
                        ? `Estás consultando una versión histórica (v${versionActivaInfo.numeroVersion}). Cambia a la versión actual (v${docSeleccionado.versionActual}) para emitir una decisión.`
                        : docSeleccionado.estado === "APROBADO"
                          ? "Este documento ya fue aprobado y no requiere acciones adicionales."
                          : docSeleccionado.estado === "RECHAZADO"
                            ? "En espera de que el postulante cargue el archivo corregido antes de volver a revisarlo."
                            : docSeleccionado.estado === "NO_SUBSANADO"
                              ? esDocumentoConProrrogaActiva(docSeleccionado)
                                ? "Prórroga activa: en espera de que el postulante cargue el archivo corregido antes de la nueva fecha límite."
                                : puedeReabrirSubsanacion
                                  ? "El plazo de subsanación venció. Usa «Reabrir plazo de subsanación» si deseas conceder una prórroga."
                                  : "El plazo de subsanación venció sin recibir una corrección."
                              : "Este documento se muestra en modo solo lectura."}
                    </span>
                  </span>

                  {!versionActivaInfo.esActual && (
                    <button
                      type="button"
                      onClick={() => {
                        setVersionSeleccionada(docSeleccionado.versionActual);
                        setErrorImagenVisor(false);
                      }}
                      className="font-semibold text-[#EA580C] hover:underline"
                    >
                      Ir a versión actual
                    </button>
                  )}
                </div>
              ) : null}

              {/* Historial de versiones */}
              <div className="border-t border-[#E2E8F0] px-5 py-4">
                <h3 className="mb-3 text-xs font-semibold text-[#0F172A]">
                  Historial de versiones
                </h3>
                <ul className="space-y-2">
                  {historialVersionesDesc.map((ver) => {
                    const enVista = ver.numeroVersion === versionActivaInfo.numeroVersion;
                    const metaVer = obtenerEstadoDocumentoMeta(ver.estado);
                    return (
                      <li
                        key={ver.id}
                        className="flex flex-wrap items-center justify-between gap-2 text-xs"
                      >
                        <div className="flex flex-wrap items-center gap-2 min-w-0">
                          <span
                            className={`inline-flex items-center rounded-md px-2 py-0.5 font-semibold ${
                              enVista
                                ? "border border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                                : "border border-[#E2E8F0] bg-[#F1F5F9] text-[#475569]"
                            }`}
                          >
                            v{ver.numeroVersion}
                          </span>
                          <Badge variant={metaVer.variant}>{metaVer.label}</Badge>
                          <span className="text-[#64748B]">
                            {formatearFechaCorta(ver.fechaRegistro)}
                          </span>
                          <span
                            className={`truncate ${
                              enVista ? "font-semibold text-[#0F172A]" : "text-[#475569]"
                            }`}
                          >
                            {textoVisible(ver.nombreArchivoOriginal, "Archivo")}
                            {enVista ? " (En vista)" : ""}
                          </span>
                        </div>
                        {!enVista && (
                          <button
                            type="button"
                            onClick={() => {
                              setVersionSeleccionada(ver.numeroVersion);
                              setErrorImagenVisor(false);
                            }}
                            className="font-semibold text-[#EA580C] hover:underline"
                          >
                            Ver v{ver.numeroVersion}
                          </button>
                        )}
                      </li>
                    );
                  })}
                </ul>
              </div>
            </>
          ) : (
            <div className="p-10 text-center text-sm text-[#64748B]">
              Este expediente no tiene documentos adjuntos para mostrar.
            </div>
          )}
        </div>
      </section>

      {/* Verificación de elegibilidad */}
      {verificacion && (
        <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
          <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex flex-wrap items-center gap-2.5">
              <h2 className="font-display text-base font-semibold text-[#0F172A]">
                Verificación de elegibilidad
              </h2>
              {verificacion.anuladaPorCoordinador ? (
                <Badge variant="warning">Dictamen anulado por excepción</Badge>
              ) : verificacion.esElegible ? (
                <Badge variant="success">Elegible</Badge>
              ) : (
                <Badge variant="danger">No elegible</Badge>
              )}
            </div>

            <div className="flex flex-wrap items-center gap-3">
              <span className="text-xs text-[#64748B]">
                {verificacion.esElegible
                  ? "Todos los criterios de la convocatoria fueron validados automáticamente."
                  : "Se detectaron requisitos que no cumplieron el umbral automático."}
              </span>
              {verificacion.puedeAnularElegibilidad && (
                <button
                  type="button"
                  onClick={() => setModalAnularAbierto(true)}
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 py-2 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                >
                  <ShieldCheck className="h-3.5 w-3.5" />
                  Anular dictamen por excepción
                </button>
              )}
            </div>
          </div>

          {verificacion.anuladaPorCoordinador && verificacion.justificacionAnulacion && (
            <div className="mt-4 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
              <p className="font-semibold">
                Excepción registrada{" "}
                {verificacion.fechaAnulacion
                  ? `el ${formatearFechaHoraCorta(verificacion.fechaAnulacion)}`
                  : ""}
              </p>
              <p className="mt-1">
                Justificación: «{sanitizarTextoSinUuids(verificacion.justificacionAnulacion)}»
              </p>
            </div>
          )}

          <div className="mt-4 grid grid-cols-1 gap-3 md:grid-cols-2">
            {verificacion.reglasEvaluadas.map((regla) => {
              const etiqueta = obtenerEtiquetaReglaElegibilidad(regla.codigo);
              const valorObtenido = humanizarValorReglaElegibilidad(
                regla.valorObtenido,
                regla.codigo,
                mapaNombresErrores,
              );
              const valorEsperado = humanizarValorReglaElegibilidad(
                regla.valorEsperado,
                regla.codigo,
                mapaNombresErrores,
              );

              return (
                <div
                  key={regla.codigo}
                  className={`flex items-start gap-2.5 rounded-xl border px-4 py-3 ${
                    regla.cumple
                      ? "border-[#E2E8F0] bg-[#F8FAFC]/70"
                      : "border-[#FECACA] bg-[#FEF2F2]/60"
                  }`}
                >
                  {regla.cumple ? (
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#10B981]" />
                  ) : (
                    <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
                  )}
                  <div className="min-w-0">
                    <p className="text-xs font-semibold text-[#0F172A]">{etiqueta}</p>
                    <p className="mt-0.5 text-xs text-[#475569]">
                      {valorObtenido}
                      {valorEsperado && valorEsperado !== "—" ? ` · ${valorEsperado}` : ""}
                    </p>
                  </div>
                </div>
              );
            })}
          </div>
        </section>
      )}

      {/* Historial de estados */}
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
        <h2 className="font-display text-base font-semibold text-[#0F172A]">
          Historial de estados
        </h2>

        <ol className="mt-4 space-y-4">
          {historialEstadosDesc.map((evento) => {
            const metaNuevo = obtenerEstadoPostulacionMeta(evento.estadoNuevo);
            return (
              <li
                key={evento.id}
                className="flex flex-col gap-1 sm:flex-row sm:items-start sm:justify-between sm:gap-4"
              >
                <div className="flex items-start gap-3">
                  <span
                    className={`mt-1.5 h-2.5 w-2.5 shrink-0 rounded-full ${colorPuntoHistorial(evento.estadoNuevo)}`}
                  />
                  <div>
                    <p className="text-sm font-semibold text-[#0F172A]">{metaNuevo.label}</p>
                    <p className="text-xs text-[#475569]">
                      {sanitizarTextoSinUuids(evento.motivo, mapaNombresErrores)}
                    </p>
                  </div>
                </div>
                <span className="pl-5 text-xs text-[#64748B] whitespace-nowrap sm:pl-0">
                  {formatearFechaHoraCorta(evento.fechaCambio)}
                </span>
              </li>
            );
          })}

          <li className="flex flex-col gap-1 sm:flex-row sm:items-start sm:justify-between sm:gap-4">
            <div className="flex items-start gap-3">
              <span className="mt-1.5 h-2.5 w-2.5 shrink-0 rounded-full bg-[#F97316]" />
              <div>
                <p className="text-sm font-semibold text-[#0F172A]">Postulación enviada</p>
                <p className="text-xs text-[#475569]">
                  Expediente registrado y documentos congelados para revisión inicial.
                </p>
              </div>
            </div>
            <span className="pl-5 text-xs text-[#64748B] whitespace-nowrap sm:pl-0">
              {formatearFechaHoraCorta(postulacion.fechaEnvio)}
            </span>
          </li>
        </ol>
      </section>

      {/* Modales */}
      {docSeleccionado && (
        <Modal
          open={modalAprobarAbierto}
          onClose={() => {
            if (!aprobando) setModalAprobarAbierto(false);
          }}
          eyebrow="Revisión documental"
          title="Confirmar aprobación del documento"
          subtitle={`${nombreDocumentoActivo} · Versión ${docSeleccionado.versionActual}`}
          maxWidthClass="max-w-lg"
          footer={
            <>
              <button
                type="button"
                disabled={aprobando}
                onClick={() => setModalAprobarAbierto(false)}
                className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:opacity-50"
              >
                Cancelar
              </button>
              <button
                type="button"
                disabled={aprobando}
                onClick={() => void manejarAprobarDocumento()}
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#10B981] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#059669] disabled:opacity-60"
              >
                <CheckCircle2 className="h-3.5 w-3.5" />
                {aprobando ? "Aprobando..." : "Confirmar aprobación"}
              </button>
            </>
          }
        >
          <div className="space-y-4">
            <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#334155]">
              <p className="font-semibold text-[#0F172A]">{nombreDocumentoActivo}</p>
              <p className="mt-0.5 text-[#64748B]">
                Archivo: {textoVisible(docSeleccionado.nombreArchivoOriginal, "Archivo")} ·{" "}
                {formatearTamanoArchivo(docSeleccionado.tamanioBytes)} · v
                {docSeleccionado.versionActual}
              </p>
            </div>

            <p className="text-xs leading-relaxed text-[#475569]">
              ¿Confirmas que este documento cumple con la legibilidad y requisitos exigidos? Una
              vez aprobado, no podrá volver a modificarse en esta etapa.
            </p>

            {esUltimoObligatorio && opcionalesPendientes.length > 0 && (
              <div className="flex items-start gap-2.5 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E]">
                <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
                <div className="space-y-1">
                  <p className="font-semibold">
                    El expediente avanzará automáticamente a En evaluación
                  </p>
                  <p className="leading-relaxed">
                    Al aprobar este último documento obligatorio, quedarán sin revisar los
                    siguientes documentos opcionales:{" "}
                    <strong>{opcionalesPendientes.join(", ")}</strong>. Si deseas revisarlos
                    antes, cancela esta ventana y evalúalos primero.
                  </p>
                </div>
              </div>
            )}

            {esUltimoObligatorio && opcionalesPendientes.length === 0 && (
              <div className="flex items-start gap-2.5 rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E40AF]">
                <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
                <p>
                  Al confirmar esta aprobación, todos los documentos obligatorios quedarán
                  conformes y el expediente avanzará automáticamente a{" "}
                  <strong>En evaluación</strong>.
                </p>
              </div>
            )}
          </div>
        </Modal>
      )}

      {docSeleccionado && (
        <RechazarDocumentoModal
          open={modalRechazarAbierto}
          onClose={() => setModalRechazarAbierto(false)}
          postulacionId={postulacion.id}
          documentoRequeridoId={docSeleccionado.documentoRequeridoId}
          nombreDocumento={nombreDocumentoActivo}
          fechaLimiteSubsanacionConvocatoria={convocatoria?.fechaLimiteSubsanacionDocumentos}
          mapaNombresErrores={mapaNombresErrores}
          onSuccess={async () => {
            setMensajeExito(
              `Se registró el rechazo de ${nombreDocumentoActivo} y se notificará el plazo de subsanación.`,
            );
            await cargarExpediente();
          }}
        />
      )}

      <ReabrirSubsanacionModal
        open={modalReabrirAbierto}
        onClose={() => setModalReabrirAbierto(false)}
        postulacionId={postulacion.id}
        codigoPostulacion={textoVisible(postulacion.codigoPostulacion, referenciaVisible(postulacion.id, "Postulación"))}
        fechaCierreEvaluacionConvocatoria={convocatoria?.fechaCierreEvaluacion}
        mapaNombresErrores={mapaNombresErrores}
        onSuccess={async () => {
          setMensajeExito(
            "Se reabrió el plazo de subsanación para que el postulante cargue los documentos pendientes.",
          );
          await cargarExpediente();
        }}
      />

      <AnularElegibilidadModal
        open={modalAnularAbierto}
        onClose={() => setModalAnularAbierto(false)}
        postulacionId={postulacion.id}
        codigoPostulacion={textoVisible(postulacion.codigoPostulacion, referenciaVisible(postulacion.id, "Postulación"))}
        versionActual={postulacion.version ?? 1}
        mapaNombresErrores={mapaNombresErrores}
        onSuccess={async () => {
          setMensajeExito(
            "El dictamen de no elegibilidad fue anulado por excepción y quedó registrado en auditoría.",
          );
          await cargarExpediente();
        }}
        onRecargarExpediente={cargarExpediente}
      />
    </div>
  );
}
