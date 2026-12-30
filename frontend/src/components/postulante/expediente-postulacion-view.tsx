"use client";

import { textoVisible } from "@/lib/presentacion";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import {
  AlertTriangle,
  ArrowLeft,
  Calendar,
  CheckCircle2,
  FileText,
  MessageSquare,
  Upload,
  XCircle,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { obtenerConvocatoriaPublica } from "@/lib/api/ms-pos/convocatorias-publicas.service";
import {
  obtenerMiPostulacion,
  obtenerVerificacionElegibilidad,
  retirarPostulacion,
  subsanarDocumentoPostulacion,
} from "@/lib/api/ms-pos/postulaciones-propias.service";
import type {
  ConvocatoriaPublicaDto,
  DocumentoPostulacionDto,
  DocumentoRequeridoConvocatoriaDto,
  PostulacionDto,
  VerificacionElegibilidadDto,
} from "@/lib/api/ms-pos/postulante.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  formatearFechaCorta,
  formatearFechaHoraCorta,
  formatearTamanoArchivo,
  humanizarValorReglaElegibilidad,
  obtenerAcceptFormatos,
  obtenerEstadoDocumentoMeta,
  obtenerEstadoPostulacionMeta,
  obtenerEtiquetaReglaElegibilidad,
  sanitizarTextoSinUuids,
  validarArchivoContraRequisito,
} from "@/components/postulante/postulante-formatters";

interface ExpedientePostulacionViewProps {
  postulacionId: string;
}

export function ExpedientePostulacionView({ postulacionId }: ExpedientePostulacionViewProps) {
  const [cargando, setCargando] = useState(true);
  const [postulacion, setPostulacion] = useState<PostulacionDto | null>(null);
  const [verificacion, setVerificacion] = useState<VerificacionElegibilidadDto | null>(null);
  const [convocatoria, setConvocatoria] = useState<ConvocatoriaPublicaDto | null>(null);
  const [nombrePrograma, setNombrePrograma] = useState<string>("Programa de beca");
  const [errorVista, setErrorVista] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [erroresPorDocumento, setErroresPorDocumento] = useState<Record<string, string>>({});
  const [subsanandoDocId, setSubsanandoDocId] = useState<string | null>(null);

  const [modalRetiroAbierto, setModalRetiroAbierto] = useState(false);
  const [motivoRetiro, setMotivoRetiro] = useState("");
  const [retirando, setRetirando] = useState(false);

  const inputsSubsanarRef = useRef<Record<string, HTMLInputElement | null>>({});

  const cargarExpediente = useCallback(async () => {
    setCargando(true);
    setErrorVista(null);

    try {
      const data = await obtenerMiPostulacion(postulacionId);
      setPostulacion(data);

      const [verifRes, convRes, programasRes] = await Promise.allSettled([
        data.verificacionElegibilidad
          ? Promise.resolve(data.verificacionElegibilidad)
          : obtenerVerificacionElegibilidad(postulacionId),
        obtenerConvocatoriaPublica(data.convocatoriaId),
        consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
      ]);

      if (verifRes.status === "fulfilled") {
        setVerificacion(verifRes.value);
      } else {
        setVerificacion(null);
      }

      if (convRes.status === "fulfilled") {
        setConvocatoria(convRes.value);
      }

      if (programasRes.status === "fulfilled") {
        const encontrado = (programasRes.value.items ?? []).find(
          (p) => p.id === data.programaBecaId,
        );
        if (encontrado) {
          setNombrePrograma(encontrado.nombre);
        }
      }
    } catch (error) {
      setErrorVista(error);
    } finally {
      setCargando(false);
    }
  }, [postulacionId]);

  useEffect(() => {
    void cargarExpediente();
  }, [cargarExpediente]);

  const requisitosPorId = useMemo(() => {
    const mapa = new Map<string, DocumentoRequeridoConvocatoriaDto>();
    (convocatoria?.documentosRequeridos ?? []).forEach((req) => mapa.set(req.id, req));
    return mapa;
  }, [convocatoria?.documentosRequeridos]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    if (convocatoria) {
      mapa.set(convocatoria.id, convocatoria.nombre);
      convocatoria.documentosRequeridos.forEach((doc) => mapa.set(doc.id, doc.nombre));
    }
    if (postulacion) {
      mapa.set(postulacion.programaBecaId, nombrePrograma);
    }
    return mapa;
  }, [convocatoria, nombrePrograma, postulacion]);

  async function manejarSubsanacion(doc: DocumentoPostulacionDto, archivo: File) {
    setMensajeExito(null);
    setErrorVista(null);

    const requisito = requisitosPorId.get(doc.documentoRequeridoId);
    const errorValidacion = validarArchivoContraRequisito(
      archivo,
      requisito?.tiposMimePermitidos ?? ["application/pdf", "image/jpeg", "image/png"],
      requisito?.tamanioMaximoMb ?? 5,
    );
    if (errorValidacion) {
      setErroresPorDocumento((prev) => ({ ...prev, [doc.documentoRequeridoId]: errorValidacion }));
      return;
    }

    setErroresPorDocumento((prev) => {
      const copia = { ...prev };
      delete copia[doc.documentoRequeridoId];
      return copia;
    });

    setSubsanandoDocId(doc.documentoRequeridoId);
    try {
      await subsanarDocumentoPostulacion(postulacionId, doc.documentoRequeridoId, archivo);
      await cargarExpediente();
      setMensajeExito(
        `Tu archivo corregido para "${requisito?.nombre ?? "el documento"}" fue enviado para nueva revisión.`,
      );
    } catch (error) {
      setErrorVista(error);
    } finally {
      setSubsanandoDocId(null);
    }
  }

  async function confirmarRetiro() {
    if (!postulacion) return;
    setErrorVista(null);
    setMensajeExito(null);
    setRetirando(true);
    try {
      const actualizada = await retirarPostulacion(postulacion.id, {
        versionEsperada: postulacion.version ?? 1,
        motivo: motivoRetiro.trim() || null,
      });
      setPostulacion(actualizada);
      setModalRetiroAbierto(false);
      setMotivoRetiro("");
      setMensajeExito("Tu postulación fue retirada correctamente.");
      await cargarExpediente();
    } catch (error) {
      setModalRetiroAbierto(false);
      setErrorVista(error);
      await cargarExpediente();
    } finally {
      setRetirando(false);
    }
  }

  if (cargando) {
    return (
      <div className="mx-auto max-w-[1140px] space-y-6">
        <Skeleton className="h-5 w-48" />
        <Skeleton className="h-16 w-96" />
        <Skeleton className="h-44 rounded-xl" />
        <Skeleton className="h-64 rounded-xl" />
      </div>
    );
  }

  if (!postulacion) {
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
              : new Error("No se encontró el expediente solicitado.")
          }
          ocultarMetadatosTecnicos
        />
      </div>
    );
  }

  const estadoMeta = obtenerEstadoPostulacionMeta(postulacion.estado);
  const historialOrdenado = [...(postulacion.historialEstados ?? [])].sort(
    (a, b) => new Date(b.fechaCambio).getTime() - new Date(a.fechaCambio).getTime(),
  );

  return (
    <div className="mx-auto max-w-[1140px] space-y-6">
      <Link
        href="/mis-postulaciones"
        className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#64748B] transition-colors hover:text-[#0F172A]"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        <span>Volver a Mis Postulaciones</span>
      </Link>

      <div className="flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <span className="inline-flex items-center rounded-md border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-0.5 text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            Expediente {textoVisible(postulacion.codigoPostulacion, "Postulación")}
          </span>
          <h1 className="mt-2 font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            {convocatoria?.nombre ?? nombrePrograma}
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            Enviada el {formatearFechaCorta(postulacion.fechaEnvio)} · {nombrePrograma}
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5">
          <Badge variant={estadoMeta.variant} className="px-3 py-1 text-xs">
            {estadoMeta.label}
          </Badge>
          <Link
            href={`/consultas?nueva=1&tipo=POSTULACION&referenciaId=${referenciaRuta(postulacion.id)}`}
            className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
          >
            <MessageSquare className="h-3.5 w-3.5" />
            <span>Consultar sobre esta postulación</span>
          </Link>
          {postulacion.puedeRetirar && (
            <button
              type="button"
              onClick={() => setModalRetiroAbierto(true)}
              className="inline-flex h-9 items-center rounded-lg border border-[#FECACA] bg-white px-3.5 text-xs font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEF2F2]"
            >
              Retirar postulación
            </button>
          )}
        </div>
      </div>

      {(() => {
        if (postulacion.estado === "RETIRADA") {
          return (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#CBD5E1] bg-[#F8FAFC] px-4 py-3 text-xs text-[#334155]">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#64748B]" />
              <p>
                <strong className="font-semibold">Expediente retirado (solo lectura):</strong>{" "}
                Esta postulación fue retirada voluntariamente y no admite modificaciones ni nueva evaluación.
              </p>
            </div>
          );
        }
        if (postulacion.estado === "OTORGADA") {
          return (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-xs text-[#166534]">
              <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
              <p>
                <strong className="font-semibold">¡Beca otorgada!</strong>{" "}
                Este expediente completó satisfactoriamente el proceso de selección y se muestra en modo solo lectura.
              </p>
            </div>
          );
        }
        if (postulacion.estado === "RECHAZADA") {
          return (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-xs text-[#991B1B]">
              <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
              <p>
                <strong className="font-semibold">Postulación no seleccionada:</strong>{" "}
                El proceso de selección finalizó para este expediente y se conserva en modo solo lectura.
              </p>
            </div>
          );
        }
        if (postulacion.estado === "EN_EVALUACION") {
          return (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] px-4 py-3 text-xs text-[#9A3412]">
              <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#EA580C]" />
              <p>
                <strong className="font-semibold">En evaluación académica:</strong>{" "}
                Tu documentación fue aprobada y el expediente está siendo valorado por el comité (solo lectura).
              </p>
            </div>
          );
        }
        if (postulacion.estado === "NO_ELEGIBLE") {
          const esCausaDocumental =
            postulacion.causaNoElegibilidad === "DOCUMENTACION_NO_SUBSANADA";
          return (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] px-4 py-3 text-xs text-[#991B1B]">
              <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
              <p>
                <strong className="font-semibold">Expediente no elegible (solo lectura):</strong>{" "}
                {esCausaDocumental
                  ? "El plazo de subsanación documental venció sin que se cargara la corrección solicitada."
                  : "Tu postulación no cumplió alguno de los requisitos básicos de elegibilidad automática."}
              </p>
            </div>
          );
        }
        return null;
      })()}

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

      <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
        <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
          <div className="flex flex-wrap items-center gap-2.5">
            <h2 className="text-base font-bold text-[#0F172A]">Verificación de elegibilidad</h2>
            {verificacion ? (
              <Badge variant={verificacion.esElegible ? "success" : "danger"}>
                {verificacion.esElegible ? "Elegible" : "No elegible"}
              </Badge>
            ) : (
              <Badge variant="neutral">Pendiente</Badge>
            )}
          </div>

          {verificacion?.mensajeEstadoPostulante && (
            <p className="text-xs text-[#64748B]">
              {sanitizarTextoSinUuids(verificacion.mensajeEstadoPostulante, mapaNombresErrores)}
            </p>
          )}
        </div>

        {verificacion?.anuladaPorCoordinador && (
          <div className="mt-4 flex items-start gap-2.5 rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E40AF]">
            <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0" />
            <div>
              <p className="font-semibold">
                Evaluación actualizada por revisión excepcional del equipo
              </p>
              {verificacion.justificacionAnulacion && (
                <p className="mt-0.5">{textoVisible(verificacion.justificacionAnulacion, "—")}</p>
              )}
              {verificacion.fechaAnulacion && (
                <p className="mt-1 text-[11px] text-[#1D4ED8]">
                  Registrado el {formatearFechaHoraCorta(verificacion.fechaAnulacion)}
                </p>
              )}
            </div>
          </div>
        )}

        {verificacion && verificacion.reglasEvaluadas.length > 0 ? (
          <div className="mt-4 grid grid-cols-1 gap-3 md:grid-cols-2">
            {verificacion.reglasEvaluadas.map((regla) => (
              <div
                key={regla.codigo}
                className={`flex items-start gap-2.5 rounded-lg border px-3.5 py-2.5 text-xs ${
                  regla.cumple
                    ? "border-[#E2E8F0] bg-[#F8FAFC] text-[#0F172A]"
                    : "border-[#FECACA] bg-[#FEF2F2] text-[#991B1B]"
                }`}
              >
                {regla.cumple ? (
                  <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                ) : (
                  <XCircle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
                )}
                <div className="min-w-0">
                  <p className="font-semibold">
                    {obtenerEtiquetaReglaElegibilidad(regla.codigo)}:{" "}
                    <span className="font-normal">
                      {humanizarValorReglaElegibilidad(
                        regla.valorObtenido,
                        regla.codigo,
                        mapaNombresErrores,
                      )}
                    </span>
                  </p>
                  <p className="mt-0.5 text-[11px] text-[#64748B]">
                    Requisito:{" "}
                    {humanizarValorReglaElegibilidad(
                      regla.valorEsperado,
                      regla.codigo,
                      mapaNombresErrores,
                    )}
                  </p>
                </div>
              </div>
            ))}
          </div>
        ) : (
          <p className="mt-3 text-xs text-[#64748B]">
            El detalle de verificación automática estará disponible en cuanto finalice el análisis
            inicial de tu expediente.
          </p>
        )}
      </section>

      <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-base font-bold text-[#0F172A]">Documentos del expediente</h2>
          <span className="text-xs text-[#64748B]">
            {postulacion.documentos.length}{" "}
            {postulacion.documentos.length === 1 ? "documento adjunto" : "documentos adjuntos"}
          </span>
        </div>

        <div className="mt-4 space-y-3">
          {postulacion.documentos.map((doc) => {
            const requisito = requisitosPorId.get(doc.documentoRequeridoId);
            const nombreDocumento = requisito?.nombre ?? "Documento requerido";
            const metaDoc = obtenerEstadoDocumentoMeta(doc.estado);
            const esRechazado = doc.estado === "RECHAZADO";
            const esProrrogaActiva = doc.estado === "NO_SUBSANADO" && doc.puedeSubsanar;
            const plazoVencido =
              (doc.estado === "RECHAZADO" || doc.estado === "NO_SUBSANADO") &&
              !doc.puedeSubsanar;
            const requiereAccion = esRechazado || esProrrogaActiva;
            const mostrarDetalleObservacion =
              (doc.estado === "RECHAZADO" || doc.estado === "NO_SUBSANADO");
            const subsanando = subsanandoDocId === doc.documentoRequeridoId;
            const errorDoc = erroresPorDocumento[doc.documentoRequeridoId];
            const acceptAttr = obtenerAcceptFormatos(
              requisito?.tiposMimePermitidos ?? ["application/pdf", "image/jpeg", "image/png"],
            );

            return (
              <div
                key={doc.id}
                className={`rounded-xl border p-4 ${
                  esProrrogaActiva
                    ? "border-[#FDE68A] bg-[#FFFBEB]"
                    : esRechazado || plazoVencido
                      ? "border-[#FECACA] bg-[#FEF2F2]"
                      : "border-[#E2E8F0] bg-[#F8FAFC]"
                }`}
              >
                <input
                  ref={(el) => {
                    inputsSubsanarRef.current[doc.documentoRequeridoId] = el;
                  }}
                  type="file"
                  accept={acceptAttr}
                  className="hidden"
                  onChange={(e) => {
                    const archivo = e.target.files?.[0];
                    e.target.value = "";
                    if (archivo) {
                      void manejarSubsanacion(doc, archivo);
                    }
                  }}
                />

                <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                  <div className="min-w-0 space-y-1">
                    <div className="flex flex-wrap items-center gap-2">
                      <FileText
                        className={`h-4 w-4 shrink-0 ${
                          doc.estado === "APROBADO"
                            ? "text-[#16A34A]"
                            : esProrrogaActiva
                              ? "text-[#D97706]"
                              : doc.estado === "RECHAZADO" || doc.estado === "NO_SUBSANADO"
                                ? "text-[#DC2626]"
                                : doc.estado === "EN_REVISION"
                                  ? "text-[#2563EB]"
                                  : doc.estado === "CORREGIDO"
                                    ? "text-[#EA580C]"
                                    : "text-[#64748B]"
                        }`}
                      />
                      <span className="text-sm font-bold text-[#0F172A]">{nombreDocumento}</span>
                      {esProrrogaActiva && (
                        <Badge variant="warning">Prórroga activa · Requiere subsanación</Badge>
                      )}
                      {!esProrrogaActiva && plazoVencido && (
                        <Badge variant="danger">Plazo vencido</Badge>
                      )}
                      {!esProrrogaActiva && !plazoVencido && esRechazado && (
                        <Badge variant={metaDoc.variant}>{metaDoc.label}</Badge>
                      )}
                    </div>

                    <p className="pl-6 text-xs text-[#64748B]">
                      {textoVisible(doc.nombreArchivoOriginal, "Documento adjunto")} · {formatearTamanoArchivo(doc.tamanioBytes)}
                    </p>

                    {mostrarDetalleObservacion && doc.motivoRechazo && (
                      <p
                        className={`pl-6 text-xs font-medium ${
                          esProrrogaActiva ? "text-[#92400E]" : "text-[#991B1B]"
                        }`}
                      >
                        Motivo del revisor: &ldquo;{textoVisible(doc.motivoRechazo, "—")}&rdquo;
                      </p>
                    )}

                    {esProrrogaActiva && postulacion.justificacionUltimaReapertura && (
                      <p className="pl-6 text-xs text-[#92400E]">
                        <strong>Prórroga excepcional:</strong>{" "}
                        {textoVisible(postulacion.justificacionUltimaReapertura, "—")}
                        {postulacion.fechaUltimaReapertura
                          ? ` (${formatearFechaHoraCorta(postulacion.fechaUltimaReapertura)})`
                          : ""}
                      </p>
                    )}

                    {mostrarDetalleObservacion && doc.fechaLimiteCorreccion && (
                      <p
                        className={`flex items-center gap-1.5 pl-6 text-xs font-semibold ${
                          esProrrogaActiva ? "text-[#B45309]" : "text-[#B91C1C]"
                        }`}
                      >
                        <Calendar className="h-3.5 w-3.5" />
                        <span>
                          {plazoVencido ? "Plazo vencido el " : "Subsanar antes del "}
                          {formatearFechaHoraCorta(doc.fechaLimiteCorreccion)}
                        </span>
                      </p>
                    )}
                  </div>

                  <div className="flex shrink-0 items-center gap-2 pl-6 sm:pl-0">
                    {!requiereAccion && !plazoVencido && (
                      <Badge variant={metaDoc.variant}>{metaDoc.label}</Badge>
                    )}
                    {doc.puedeSubsanar && (
                      <button
                        type="button"
                        disabled={subsanando}
                        onClick={() => inputsSubsanarRef.current[doc.documentoRequeridoId]?.click()}
                        className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
                      >
                        <Upload className="h-3.5 w-3.5" />
                        <span>{subsanando ? "Subiendo..." : "Subir archivo corregido"}</span>
                      </button>
                    )}
                  </div>
                </div>

                {errorDoc && (
                  <p className="mt-2 pl-6 text-xs font-medium text-[#B91C1C]">{errorDoc}</p>
                )}
              </div>
            );
          })}
        </div>
      </section>

      <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
        <h2 className="text-base font-bold text-[#0F172A]">Historial de estados</h2>

        <ol className="mt-4 space-y-4">
          {historialOrdenado.map((hito, indice) => {
            const meta = obtenerEstadoPostulacionMeta(hito.estadoNuevo);
            const colorDot =
              indice === 0
                ? "bg-[#F97316] ring-4 ring-[#FFF7ED]"
                : "bg-[#CBD5E1]";

            return (
              <li key={hito.id} className="relative flex items-start gap-3">
                <span
                  className="absolute left-[4.5px] top-4 h-[calc(100%+0.5rem)] w-px bg-[#E2E8F0]"
                  aria-hidden="true"
                />
                <span className={`mt-1.5 h-2.5 w-2.5 shrink-0 rounded-full ${colorDot}`} />
                <div className="flex min-w-0 flex-1 flex-col gap-1 sm:flex-row sm:items-start sm:justify-between">
                  <div>
                    <p className="text-sm font-semibold text-[#0F172A]">{meta.label}</p>
                    <p className="text-xs text-[#64748B]">
                      {sanitizarTextoSinUuids(hito.motivo, mapaNombresErrores)}
                    </p>
                  </div>
                  <span className="shrink-0 text-xs text-[#94A3B8]">
                    {formatearFechaHoraCorta(hito.fechaCambio)}
                  </span>
                </div>
              </li>
            );
          })}

          <li className="relative flex items-start gap-3">
            <span
              className={`mt-1.5 h-2.5 w-2.5 shrink-0 rounded-full ${
                historialOrdenado.length === 0
                  ? "bg-[#F97316] ring-4 ring-[#FFF7ED]"
                  : "bg-[#CBD5E1]"
              }`}
            />
            <div className="flex min-w-0 flex-1 flex-col gap-1 sm:flex-row sm:items-start sm:justify-between">
              <div>
                <p className="text-sm font-semibold text-[#0F172A]">Postulación enviada</p>
                <p className="text-xs text-[#64748B]">
                  Expediente registrado y documentos congelados para revisión inicial.
                </p>
              </div>
              <span className="shrink-0 text-xs text-[#94A3B8]">
                {formatearFechaHoraCorta(postulacion.fechaEnvio)}
              </span>
            </div>
          </li>
        </ol>
      </section>

      <Modal
        open={modalRetiroAbierto}
        onClose={() => !retirando && setModalRetiroAbierto(false)}
        eyebrow="Retiro voluntario"
        title="¿Confirmas que deseas retirar tu postulación?"
        subtitle="Esta acción es definitiva y cerrará tu participación en esta convocatoria."
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={retirando}
              onClick={() => setModalRetiroAbierto(false)}
              className="inline-flex h-9 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              disabled={retirando}
              onClick={() => void confirmarRetiro()}
              className="inline-flex h-9 items-center rounded-lg bg-[#DC2626] px-4 text-xs font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {retirando ? "Retirando..." : "Confirmar retiro"}
            </button>
          </>
        }
      >
        <div className="space-y-4">
          <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs text-[#991B1B]">
            Al retirar el expediente <strong>{textoVisible(postulacion.codigoPostulacion, "Postulación")}</strong>, ya no será
            evaluado ni podrá reactivarse.
          </div>

          <div>
            <label
              htmlFor="motivo-retiro"
              className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
            >
              Motivo (opcional)
            </label>
            <textarea
              id="motivo-retiro"
              rows={3}
              maxLength={500}
              value={motivoRetiro}
              onChange={(e) => setMotivoRetiro(e.target.value)}
              placeholder="Cuéntanos brevemente por qué deseas retirarte..."
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] outline-none placeholder:text-[#94A3B8] focus:border-[#F97316]"
            />
            <p className="mt-1 text-right text-[11px] text-[#94A3B8]">
              {motivoRetiro.length} / 500
            </p>
          </div>
        </div>
      </Modal>
    </div>
  );
}
