"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import { FileText, Lock, Pencil, Plus, PlusCircle, Trash2 } from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  agregarDocumentoRequerido,
  editarDocumentoRequerido,
  eliminarDocumentoRequerido,
  listarDocumentosRequeridos,
  obtenerConvocatoriaPorId,
} from "@/lib/api/ms-prg/convocatorias.service";
import type {
  ConvocatoriaResumenDto,
  DocumentoRequeridoDto,
  GuardarDocumentoRequeridoRequest,
} from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

export interface DocumentosConvocatoriaDrawerProps {
  convocatoria: ConvocatoriaResumenDto | null;
  puedeEditar: boolean;
  onClose: () => void;
  onCambioDocumentos?: () => void;
}

interface FormatoArchivoOpcion {
  mime: string;
  etiqueta: string;
}

interface CamposDocumentoState {
  tipoSeleccionado: string;
  nombre: string;
  descripcion: string;
  obligatorio: boolean;
  tamanioMaximoMb: number;
  mimesSeleccionados: string[];
}

const FORMATOS_ARCHIVO: readonly FormatoArchivoOpcion[] = [
  { mime: "application/pdf", etiqueta: "PDF" },
  { mime: "image/jpeg", etiqueta: "JPG" },
  { mime: "image/png", etiqueta: "PNG" },
];

const TIPOS_DOCUMENTO_SUGERIDOS: readonly { codigo: string; etiqueta: string }[] = [
  { codigo: "CEDULA_IDENTIDAD", etiqueta: "Cédula de Identidad" },
  { codigo: "CONSTANCIA_NOTAS", etiqueta: "Constancia de Notas" },
  { codigo: "CONSTANCIA_MATRICULA", etiqueta: "Constancia de Matrícula" },
  { codigo: "COMPROBANTE_INGRESOS", etiqueta: "Comprobante de Ingresos" },
  { codigo: "CARTA_MOTIVACION", etiqueta: "Carta de Motivación" },
  { codigo: "OTRO_DOCUMENTO", etiqueta: "Otro documento de soporte" },
];

function crearEstadoDocInicial(): CamposDocumentoState {
  return {
    tipoSeleccionado: "CEDULA_IDENTIDAD",
    nombre: "",
    descripcion: "",
    obligatorio: true,
    tamanioMaximoMb: 5,
    mimesSeleccionados: ["application/pdf", "image/jpeg"],
  };
}

function formatearMimeEtiqueta(mime: string): string {
  const encontrado = FORMATOS_ARCHIVO.find(
    (item) => item.mime.toLowerCase() === mime.trim().toLowerCase(),
  );
  if (encontrado) return encontrado.etiqueta;
  if (mime.toLowerCase().includes("pdf")) return "PDF";
  if (mime.toLowerCase().includes("jpeg") || mime.toLowerCase().includes("jpg")) return "JPG";
  if (mime.toLowerCase().includes("png")) return "PNG";
  return mime.toUpperCase();
}

function normalizarTipoDesdeNombre(nombre: string): string {
  const limpio = nombre
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .replace(/[^a-zA-Z0-9]+/g, "_")
    .replace(/^_+|_+$/g, "")
    .toUpperCase()
    .slice(0, 60);
  return limpio || "DOCUMENTO_SOPORTE";
}

function validarYConstruirPayload(
  campos: CamposDocumentoState,
): { payload: GuardarDocumentoRequeridoRequest } | { error: string } {
  const nombreLimpio = campos.nombre.trim();
  if (!nombreLimpio) {
    return { error: "El nombre del documento es obligatorio." };
  }
  if (campos.mimesSeleccionados.length === 0) {
    return { error: "Debes seleccionar al menos un formato permitido." };
  }
  if (campos.tamanioMaximoMb < 1 || campos.tamanioMaximoMb > 5) {
    return { error: "El tamaño máximo permitido debe estar entre 1 y 5 MB." };
  }

  const tipoFinal =
    campos.tipoSeleccionado === "OTRO_DOCUMENTO"
      ? normalizarTipoDesdeNombre(nombreLimpio)
      : campos.tipoSeleccionado;

  return {
    payload: {
      tipoDocumento: tipoFinal,
      nombre: nombreLimpio,
      descripcion: campos.descripcion.trim() || null,
      obligatorio: campos.obligatorio,
      tiposMimePermitidos: campos.mimesSeleccionados,
      tamanioMaximoMb: campos.tamanioMaximoMb,
    },
  };
}

interface CamposDocumentoFieldsProps {
  idPrefix: string;
  valores: CamposDocumentoState;
  onChange: (parcial: Partial<CamposDocumentoState>) => void;
  disabled: boolean;
}

function CamposDocumentoFields({
  idPrefix,
  valores,
  onChange,
  disabled,
}: CamposDocumentoFieldsProps) {
  function alternarMime(mime: string) {
    const siguientes = valores.mimesSeleccionados.includes(mime)
      ? valores.mimesSeleccionados.filter((item) => item !== mime)
      : [...valores.mimesSeleccionados, mime];
    onChange({ mimesSeleccionados: siguientes });
  }

  return (
    <div className="space-y-3">
      <div>
        <label
          htmlFor={`${idPrefix}-tipo`}
          className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
        >
          Categoría del documento
        </label>
        <select
          id={`${idPrefix}-tipo`}
          value={valores.tipoSeleccionado}
          onChange={(e) => {
            const valor = e.target.value;
            const sugerido = TIPOS_DOCUMENTO_SUGERIDOS.find((item) => item.codigo === valor);
            const actualizarNombre =
              sugerido && valor !== "OTRO_DOCUMENTO" && !valores.nombre.trim();
            onChange({
              tipoSeleccionado: valor,
              ...(actualizarNombre ? { nombre: sugerido.etiqueta } : {}),
            });
          }}
          disabled={disabled}
          className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:opacity-65"
        >
          {TIPOS_DOCUMENTO_SUGERIDOS.map((item) => (
            <option key={item.codigo} value={item.codigo}>
              {item.etiqueta}
            </option>
          ))}
        </select>
      </div>

      <div>
        <label
          htmlFor={`${idPrefix}-nombre`}
          className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
        >
          Nombre visible para el postulante *
        </label>
        <input
          id={`${idPrefix}-nombre`}
          type="text"
          value={valores.nombre}
          onChange={(e) => onChange({ nombre: e.target.value })}
          disabled={disabled}
          maxLength={200}
          placeholder="Ej. Constancia de Notas Certificadas"
          className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-65"
        />
      </div>

      <div>
        <label
          htmlFor={`${idPrefix}-descripcion`}
          className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
        >
          Indicaciones (opcional)
        </label>
        <textarea
          id={`${idPrefix}-descripcion`}
          rows={2}
          value={valores.descripcion}
          onChange={(e) => onChange({ descripcion: e.target.value })}
          disabled={disabled}
          maxLength={1000}
          placeholder="Ej. Documento vigente, legible y sin recortes."
          className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-65"
        />
      </div>

      <div className="grid grid-cols-2 gap-3">
        <div>
          <label
            htmlFor={`${idPrefix}-exigencia`}
            className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
          >
            Exigencia
          </label>
          <select
            id={`${idPrefix}-exigencia`}
            value={valores.obligatorio ? "obligatorio" : "opcional"}
            onChange={(e) => onChange({ obligatorio: e.target.value === "obligatorio" })}
            disabled={disabled}
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:opacity-65"
          >
            <option value="obligatorio">Obligatorio</option>
            <option value="opcional">Opcional</option>
          </select>
        </div>

        <div>
          <label
            htmlFor={`${idPrefix}-tamano`}
            className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
          >
            Tamaño máximo
          </label>
          <select
            id={`${idPrefix}-tamano`}
            value={valores.tamanioMaximoMb}
            onChange={(e) => onChange({ tamanioMaximoMb: Number(e.target.value) })}
            disabled={disabled}
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none disabled:opacity-65"
          >
            <option value={1}>Máx. 1 MB</option>
            <option value={2}>Máx. 2 MB</option>
            <option value={3}>Máx. 3 MB</option>
            <option value={4}>Máx. 4 MB</option>
            <option value={5}>Máx. 5 MB</option>
          </select>
        </div>
      </div>

      <div>
        <span className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
          Formatos permitidos *
        </span>
        <div className="flex flex-wrap items-center gap-4">
          {FORMATOS_ARCHIVO.map((formato) => {
            const marcado = valores.mimesSeleccionados.includes(formato.mime);
            return (
              <label
                key={formato.mime}
                className="inline-flex cursor-pointer items-center gap-2 text-sm text-[#0F172A]"
              >
                <input
                  type="checkbox"
                  checked={marcado}
                  onChange={() => alternarMime(formato.mime)}
                  disabled={disabled}
                  className="h-4 w-4 rounded border-[#CBD5E1] accent-[#F97316]"
                />
                <span>{formato.etiqueta}</span>
              </label>
            );
          })}
        </div>
      </div>
    </div>
  );
}

export function DocumentosConvocatoriaDrawer({
  convocatoria,
  puedeEditar,
  onClose,
  onCambioDocumentos,
}: DocumentosConvocatoriaDrawerProps) {
  const [documentos, setDocumentos] = useState<DocumentoRequeridoDto[]>([]);
  const [cargando, setCargando] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);

  // Estado de edición en línea sobre la tarjeta seleccionada
  const [editandoId, setEditandoId] = useState<string | null>(null);
  const [docEdicion, setDocEdicion] = useState<CamposDocumentoState>(crearEstadoDocInicial);
  const [errorValidacionEdicion, setErrorValidacionEdicion] = useState<string | null>(null);
  const [guardandoEdicion, setGuardandoEdicion] = useState(false);

  // Estado exclusivo del formulario inferior para agregar un documento nuevo
  const [nuevoDoc, setNuevoDoc] = useState<CamposDocumentoState>(crearEstadoDocInicial);
  const [errorValidacionNuevo, setErrorValidacionNuevo] = useState<string | null>(null);
  const [guardandoNuevo, setGuardandoNuevo] = useState(false);

  const [eliminandoId, setEliminandoId] = useState<string | null>(null);
  const [docAEliminar, setDocAEliminar] = useState<DocumentoRequeridoDto | null>(null);
  const [estadoVivo, setEstadoVivo] = useState<string | null>(null);

  const estadoActual = estadoVivo ?? convocatoria?.estado ?? null;
  const esBorrador = estadoActual === "BORRADOR";
  const modoEdicionHabilitado = esBorrador && puedeEditar;
  const ocupado = guardandoNuevo || guardandoEdicion;

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    if (convocatoria) {
      mapa.set(convocatoria.id, convocatoria.nombre);
    }
    for (const doc of documentos) {
      mapa.set(doc.id, doc.nombre);
    }
    return mapa;
  }, [convocatoria, documentos]);

  const reiniciarEstadosFormulario = useCallback(() => {
    setEditandoId(null);
    setDocEdicion(crearEstadoDocInicial());
    setErrorValidacionEdicion(null);
    setNuevoDoc(crearEstadoDocInicial());
    setErrorValidacionNuevo(null);
    setErrorAccion(null);
  }, []);

  const cargarDocumentos = useCallback(async (convocatoriaId: string) => {
    setCargando(true);
    setErrorCarga(null);
    try {
      const [docsRes, convRes] = await Promise.allSettled([
        listarDocumentosRequeridos(convocatoriaId),
        obtenerConvocatoriaPorId(convocatoriaId),
      ]);
      if (docsRes.status === "fulfilled") {
        setDocumentos(docsRes.value);
      } else {
        setErrorCarga(docsRes.reason);
      }
      if (convRes.status === "fulfilled") {
        setEstadoVivo(convRes.value.estado);
      }
    } finally {
      setCargando(false);
    }
  }, []);

  useEffect(() => {
    if (!convocatoria) {
      setDocumentos([]);
      setEstadoVivo(null);
      setDocAEliminar(null);
      reiniciarEstadosFormulario();
      return;
    }
    setEstadoVivo(convocatoria.estado);
    setDocAEliminar(null);
    reiniciarEstadosFormulario();
    void cargarDocumentos(convocatoria.id);
  }, [convocatoria, cargarDocumentos, reiniciarEstadosFormulario]);

  function iniciarEdicion(doc: DocumentoRequeridoDto) {
    const existeEnSugeridos = TIPOS_DOCUMENTO_SUGERIDOS.some((t) => t.codigo === doc.tipoDocumento);
    setDocEdicion({
      tipoSeleccionado: existeEnSugeridos ? doc.tipoDocumento : "OTRO_DOCUMENTO",
      nombre: doc.nombre,
      descripcion: doc.descripcion ?? "",
      obligatorio: doc.obligatorio,
      tamanioMaximoMb: Math.min(5, Math.max(1, doc.tamanioMaximoMb)),
      mimesSeleccionados:
        doc.tiposMimePermitidos.length > 0 ? [...doc.tiposMimePermitidos] : ["application/pdf"],
    });
    setEditandoId(doc.id);
    setErrorValidacionEdicion(null);
    setErrorAccion(null);
  }

  function cancelarEdicion() {
    setEditandoId(null);
    setErrorValidacionEdicion(null);
  }

  async function manejarGuardarEdicion(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!convocatoria || !modoEdicionHabilitado || !editandoId) return;

    setErrorValidacionEdicion(null);
    setErrorAccion(null);

    const validacion = validarYConstruirPayload(docEdicion);
    if ("error" in validacion) {
      setErrorValidacionEdicion(validacion.error);
      return;
    }

    setGuardandoEdicion(true);
    try {
      const actualizado = await editarDocumentoRequerido(
        convocatoria.id,
        editandoId,
        validacion.payload,
      );
      setDocumentos((prev) => prev.map((d) => (d.id === editandoId ? actualizado : d)));
      setEditandoId(null);
      setErrorValidacionEdicion(null);
      onCambioDocumentos?.();
    } catch (error) {
      setErrorAccion(error);
    } finally {
      setGuardandoEdicion(false);
    }
  }

  async function manejarAgregarNuevo(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!convocatoria || !modoEdicionHabilitado) return;

    setErrorValidacionNuevo(null);
    setErrorAccion(null);

    const validacion = validarYConstruirPayload(nuevoDoc);
    if ("error" in validacion) {
      setErrorValidacionNuevo(validacion.error);
      return;
    }

    setGuardandoNuevo(true);
    try {
      const creado = await agregarDocumentoRequerido(convocatoria.id, validacion.payload);
      setDocumentos((prev) => [...prev, creado]);
      setNuevoDoc(crearEstadoDocInicial());
      onCambioDocumentos?.();
    } catch (error) {
      setErrorAccion(error);
    } finally {
      setGuardandoNuevo(false);
    }
  }

  async function confirmarEliminacion() {
    if (!convocatoria || !modoEdicionHabilitado || !docAEliminar) return;
    const doc = docAEliminar;
    setEliminandoId(doc.id);
    setErrorAccion(null);
    try {
      const detalleActualizado = await eliminarDocumentoRequerido(convocatoria.id, doc.id);
      setDocumentos(detalleActualizado.documentosRequeridos);
      setEstadoVivo(detalleActualizado.estado);
      setDocAEliminar(null);
      if (editandoId === doc.id) {
        cancelarEdicion();
      }
      onCambioDocumentos?.();
    } catch (error) {
      setDocAEliminar(null);
      setErrorAccion(error);
    } finally {
      setEliminandoId(null);
    }
  }

  return (
    <Drawer
      open={convocatoria !== null}
      onClose={ocupado ? () => undefined : onClose}
      title="Documentos Requeridos de la Convocatoria"
      subtitle={convocatoria ? `${convocatoria.codigo} · ${convocatoria.nombre}` : undefined}
      eyebrow="Requisitos documentales"
      footer={
        <button
          type="button"
          onClick={onClose}
          disabled={ocupado}
          className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
        >
          Cerrar
        </button>
      }
    >
      <div className="space-y-5">
        {!esBorrador && convocatoria && (
          <div className="flex items-start gap-2.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-3 text-xs text-[#475569]">
            <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#64748B]" />
            <p>
              Esta convocatoria ya no se encuentra en estado Borrador. Los documentos requeridos se
              muestran en modo de solo lectura para preservar las reglas del ciclo.
            </p>
          </div>
        )}

        <ProblemAlert
          error={humanizarErrorServidor(errorCarga, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorCarga(null)}
        />
        <ProblemAlert
          error={humanizarErrorServidor(errorAccion, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorAccion(null)}
        />

        <div className="space-y-3">
          <div className="flex items-center justify-between">
            <span className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
              Requisitos configurados ({documentos.length})
            </span>
            <span className="text-[11px] font-medium text-[#64748B]">Límite institucional: 5 MB</span>
          </div>

          {cargando ? (
            <div className="space-y-2.5">
              <Skeleton className="h-24 w-full" />
              <Skeleton className="h-24 w-full" />
            </div>
          ) : documentos.length === 0 ? (
            <EmptyState
              icon={<FileText className="h-5 w-5" />}
              title="Sin documentos configurados"
              description={
                modoEdicionHabilitado
                  ? "Agrega al menos un documento requerido para poder publicar la convocatoria."
                  : "Esta convocatoria no tiene documentos registrados."
              }
            />
          ) : (
            <div className="space-y-2.5">
              {documentos.map((doc) => {
                const estaEditando = editandoId === doc.id && modoEdicionHabilitado;

                if (estaEditando) {
                  return (
                    <div
                      key={doc.id}
                      className="rounded-xl border border-[#F97316] bg-[#FFF7ED]/70 p-4 shadow-2xs"
                    >
                      <form noValidate onSubmit={manejarGuardarEdicion} className="space-y-3.5">
                        <div className="flex items-center justify-between gap-2">
                          <div className="flex items-center gap-1.5 text-xs font-semibold text-[#C2410C]">
                            <Pencil className="h-3.5 w-3.5" />
                            <span>Editando documento</span>
                          </div>
                        </div>

                        {errorValidacionEdicion && (
                          <div
                            role="alert"
                            className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
                          >
                            {errorValidacionEdicion}
                          </div>
                        )}

                        <CamposDocumentoFields
                          idPrefix={`edit-${doc.id}`}
                          valores={docEdicion}
                          onChange={(parcial) => setDocEdicion((prev) => ({ ...prev, ...parcial }))}
                          disabled={ocupado}
                        />

                        <div className="flex items-center justify-end gap-2 pt-1">
                          <button
                            type="button"
                            onClick={cancelarEdicion}
                            disabled={ocupado}
                            className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
                          >
                            Cancelar
                          </button>
                          <button
                            type="submit"
                            disabled={ocupado}
                            className="rounded-lg bg-[#F97316] px-3.5 py-1.5 text-xs font-semibold text-white shadow-2xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
                          >
                            {guardandoEdicion ? "Guardando..." : "Guardar cambios"}
                          </button>
                        </div>
                      </form>
                    </div>
                  );
                }

                return (
                  <div
                    key={doc.id}
                    className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 transition-colors"
                  >
                    <div className="flex items-start justify-between gap-3">
                      <div className="min-w-0 space-y-1">
                        <div className="flex flex-wrap items-center gap-1.5">
                          <span className="text-sm font-semibold text-[#0F172A]">{doc.nombre}</span>
                          {doc.obligatorio ? (
                            <Badge variant="warning">Obligatorio</Badge>
                          ) : (
                            <Badge variant="neutral">Opcional</Badge>
                          )}
                        </div>
                        {doc.descripcion && (
                          <p className="text-xs leading-relaxed text-[#475569]">
                            {doc.descripcion}
                          </p>
                        )}
                      </div>

                      {modoEdicionHabilitado && (
                        <div className="flex shrink-0 items-center gap-1.5">
                          <button
                            type="button"
                            onClick={() => iniciarEdicion(doc)}
                            disabled={ocupado || eliminandoId === doc.id}
                            title="Editar documento"
                            aria-label={`Editar ${doc.nombre}`}
                            className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#475569] transition-colors hover:bg-[#F1F5F9] hover:text-[#0F172A] disabled:opacity-60"
                          >
                            <Pencil className="h-3.5 w-3.5" />
                          </button>
                          <button
                            type="button"
                            onClick={() => setDocAEliminar(doc)}
                            disabled={ocupado || eliminandoId === doc.id}
                            title="Eliminar documento"
                            aria-label={`Eliminar ${doc.nombre}`}
                            className="inline-flex h-8 w-8 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white text-[#B91C1C] transition-colors hover:border-[#FECACA] hover:bg-[#FEE2E2] disabled:opacity-60"
                          >
                            <Trash2 className="h-3.5 w-3.5" />
                          </button>
                        </div>
                      )}
                    </div>

                    <div className="mt-3 flex flex-wrap items-center justify-between gap-2 border-t border-[#E2E8F0]/80 pt-2.5">
                      <div className="flex flex-wrap items-center gap-1.5">
                        {doc.tiposMimePermitidos.map((mime) => (
                          <span
                            key={mime}
                            className="rounded-md border border-[#E2E8F0] bg-white px-2 py-0.5 text-[11px] font-medium text-[#475569]"
                          >
                            {formatearMimeEtiqueta(mime)}
                          </span>
                        ))}
                      </div>
                      <span className="text-xs font-medium text-[#64748B] tabular-nums">
                        Máx. {doc.tamanioMaximoMb} MB
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          )}
        </div>

        {modoEdicionHabilitado && (
          <form
            noValidate
            onSubmit={manejarAgregarNuevo}
            className="space-y-3.5 rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-2xs"
          >
            <div className="flex items-center gap-1.5">
              <PlusCircle className="h-4 w-4 text-[#EA580C]" />
              <h3 className="font-display text-sm font-semibold text-[#0F172A]">
                Agregar documento
              </h3>
            </div>

            {errorValidacionNuevo && (
              <div
                role="alert"
                className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
              >
                {errorValidacionNuevo}
              </div>
            )}

            <CamposDocumentoFields
              idPrefix="nuevo-doc"
              valores={nuevoDoc}
              onChange={(parcial) => setNuevoDoc((prev) => ({ ...prev, ...parcial }))}
              disabled={ocupado}
            />

            <div className="flex justify-end pt-1">
              <button
                type="submit"
                disabled={ocupado}
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-2xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
              >
                <Plus className="h-3.5 w-3.5" />
                {guardandoNuevo ? "Agregando..." : "Agregar documento"}
              </button>
            </div>
          </form>
        )}
      </div>

      <Modal
        open={docAEliminar !== null}
        onClose={() => !eliminandoId && setDocAEliminar(null)}
        eyebrow="Eliminar documento requerido"
        title="¿Quitar este documento de la convocatoria?"
        subtitle={docAEliminar?.nombre}
        maxWidthClass="max-w-md"
        footer={
          <>
            <button
              type="button"
              disabled={eliminandoId !== null}
              onClick={() => setDocAEliminar(null)}
              className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#475569] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="button"
              disabled={eliminandoId !== null}
              onClick={() => void confirmarEliminacion()}
              className="rounded-lg bg-[#DC2626] px-4 py-2 text-xs font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {eliminandoId ? "Eliminando..." : "Sí, eliminar"}
            </button>
          </>
        }
      >
        <p className="text-sm text-[#475569]">
          El requisito documental dejará de solicitarse a los postulantes de esta convocatoria.
        </p>
      </Modal>
    </Drawer>
  );
}
