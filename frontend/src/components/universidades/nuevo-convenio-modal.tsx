"use client";

import { useEffect, useMemo, useState } from "react";
import { textoVisible } from "@/lib/presentacion";
import { AlertTriangle, X } from "lucide-react";
import { FileUploadDropzone } from "@/components/ui/file-upload-dropzone";
import { Modal } from "@/components/ui/modal";
import { ApiProblemError } from "@/lib/api/problem-details";
import type { ConvenioDto } from "@/lib/api/ms-prg/types";
import { registrarNuevoConvenio } from "@/lib/api/ms-prg/universidades.service";
import { firebaseStorageAdapter } from "@/lib/storage/firebase-storage.adapter";
import {
  validarFechaFinConvenio,
  validarFechaObligatoria,
  validarNumeroConvenio,
  validarTerminosConvenio,
} from "@/lib/validation/universidades-form";

export interface NuevoConvenioModalProps {
  open: boolean;
  onClose: () => void;
  universidadId: string;
  universidadNombre: string;
  onSuccess: (convenio: ConvenioDto) => void;
}

type CampoConvenio = "numeroConvenio" | "fechaInicio" | "fechaFin" | "terminosResumen";

const TODOS_CAMPOS: Record<CampoConvenio, boolean> = {
  numeroConvenio: true,
  fechaInicio: true,
  fechaFin: true,
  terminosResumen: true,
};

function claseInput(tieneError: boolean, extra = ""): string {
  const borde = tieneError
    ? "border-[#EF4444] focus:border-[#DC2626] focus:ring-1 focus:ring-[#FCA5A5]"
    : "border-[#E2E8F0] focus:border-[#F97316]";
  return `${borde} ${extra}`.trim();
}

export function NuevoConvenioModal({
  open,
  onClose,
  universidadId,
  universidadNombre,
  onSuccess,
}: NuevoConvenioModalProps) {
  const [numeroConvenio, setNumeroConvenio] = useState("");
  const [terminosResumen, setTerminosResumen] = useState("");
  const [fechaInicio, setFechaInicio] = useState("");
  const [fechaFin, setFechaFin] = useState("");
  const [permiteIntercambio, setPermiteIntercambio] = useState(true);
  const [archivoPdf, setArchivoPdf] = useState<File | null>(null);
  const [tocados, setTocados] = useState<Partial<Record<CampoConvenio, boolean>>>({});
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setTocados({});
    setNumeroConvenio("");
    setTerminosResumen("");
    setFechaInicio("");
    setFechaFin("");
    setPermiteIntercambio(true);
    setArchivoPdf(null);
  }, [open, universidadId]);

  const erroresCampos = useMemo<Record<CampoConvenio, string | null>>(
    () => ({
      numeroConvenio: validarNumeroConvenio(numeroConvenio),
      fechaInicio: validarFechaObligatoria(fechaInicio, "fecha de inicio"),
      fechaFin: validarFechaFinConvenio(fechaInicio, fechaFin),
      terminosResumen: validarTerminosConvenio(terminosResumen),
    }),
    [numeroConvenio, fechaInicio, fechaFin, terminosResumen],
  );

  const formularioValido = useMemo(
    () => Object.values(erroresCampos).every((msg) => msg === null),
    [erroresCampos],
  );

  function marcarTocado(campo: CampoConvenio) {
    setTocados((prev) => (prev[campo] ? prev : { ...prev, [campo]: true }));
  }

  function errorVisible(campo: CampoConvenio): string | null {
    return tocados[campo] ? erroresCampos[campo] : null;
  }

  const mensajeErrorServidor = useMemo(() => {
    if (!error) return null;
    if (error instanceof ApiProblemError) {
      return error.detail ?? error.message;
    }
    return error instanceof Error ? error.message : "No se pudo completar la operación.";
  }, [error]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setTocados(TODOS_CAMPOS);

    if (!formularioValido) {
      return;
    }

    if (!archivoPdf) {
      setError(new Error("Debes adjuntar el documento PDF del nuevo convenio."));
      return;
    }

    setGuardando(true);
    try {
      const carga = await firebaseStorageAdapter.subirDocumento(archivoPdf, {
        perfil: "convenio-universidad",
        entidadId: universidadId,
      });

      const creado = await registrarNuevoConvenio(universidadId, {
        numeroConvenio: numeroConvenio.trim().toUpperCase(),
        terminosResumen: terminosResumen.trim(),
        fechaInicio,
        fechaFin,
        urlDocumentoPdfFirebase: carga.uri,
        permiteIntercambioAutomaticoDatos: permiteIntercambio,
      });

      onSuccess(creado);
      onClose();
    } catch (err) {
      setError(err);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow="Convenio interinstitucional"
      title="Registrar Nuevo Convenio"
      subtitle={universidadNombre}
      maxWidthClass="max-w-xl"
      footer={
        <div className="flex w-full flex-wrap items-center justify-end gap-3">
          {mensajeErrorServidor && (
            <div
              role="alert"
              className="mr-auto flex min-w-0 flex-1 items-center gap-2 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
            >
              <AlertTriangle className="h-4 w-4 shrink-0 text-[#DC2626]" />
              <span className="min-w-0 flex-1 leading-snug">
                {textoVisible(mensajeErrorServidor, "No se pudo completar la operación.")}
              </span>
              <button
                type="button"
                onClick={() => setError(null)}
                className="shrink-0 rounded p-0.5 text-[#991B1B]/70 hover:text-[#991B1B]"
                aria-label="Ocultar error"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>
          )}
          <div className="flex shrink-0 items-center gap-2.5">
            <button
              type="button"
              onClick={onClose}
              disabled={guardando}
              className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-nuevo-convenio"
              disabled={guardando}
              className="h-10 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-70"
            >
              {guardando ? "Subiendo y guardando..." : "Guardar convenio"}
            </button>
          </div>
        </div>
      }
    >
      <form id="form-nuevo-convenio" onSubmit={manejarSubmit} noValidate className="space-y-4">
        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">N° Convenio *</label>
          <input
            type="text"
            required
            aria-invalid={Boolean(errorVisible("numeroConvenio"))}
            value={numeroConvenio}
            onChange={(e) => {
              setNumeroConvenio(e.target.value.replace(/[^A-Za-z0-9-]/g, "").toUpperCase());
              marcarTocado("numeroConvenio");
            }}
            onBlur={() => marcarTocado("numeroConvenio")}
            placeholder="CONV-UCAB-2026-02"
            className={claseInput(
              Boolean(errorVisible("numeroConvenio")),
              "h-10 w-full rounded-lg border px-3 font-mono text-sm focus:outline-none",
            )}
          />
          {errorVisible("numeroConvenio") && (
            <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
              {errorVisible("numeroConvenio")}
            </p>
          )}
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Fecha de inicio *
            </label>
            <input
              type="date"
              required
              aria-invalid={Boolean(errorVisible("fechaInicio"))}
              value={fechaInicio}
              onChange={(e) => {
                setFechaInicio(e.target.value);
                marcarTocado("fechaInicio");
              }}
              onBlur={() => marcarTocado("fechaInicio")}
              className={claseInput(
                Boolean(errorVisible("fechaInicio")),
                "h-10 w-full rounded-lg border px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("fechaInicio") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("fechaInicio")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Fecha de fin *
            </label>
            <input
              type="date"
              required
              min={fechaInicio || undefined}
              aria-invalid={Boolean(errorVisible("fechaFin"))}
              value={fechaFin}
              onChange={(e) => {
                setFechaFin(e.target.value);
                marcarTocado("fechaFin");
              }}
              onBlur={() => marcarTocado("fechaFin")}
              className={claseInput(
                Boolean(errorVisible("fechaFin")),
                "h-10 w-full rounded-lg border px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("fechaFin") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("fechaFin")}
              </p>
            )}
          </div>
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Resumen de Términos *
          </label>
          <textarea
            rows={3}
            required
            aria-invalid={Boolean(errorVisible("terminosResumen"))}
            value={terminosResumen}
            onChange={(e) => {
              setTerminosResumen(e.target.value);
              marcarTocado("terminosResumen");
            }}
            onBlur={() => marcarTocado("terminosResumen")}
            placeholder="Alcance de cobertura, condiciones de renovación y facturación..."
            className={claseInput(
              Boolean(errorVisible("terminosResumen")),
              "w-full rounded-lg border px-3 py-2 text-sm focus:outline-none",
            )}
          />
          {errorVisible("terminosResumen") && (
            <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
              {errorVisible("terminosResumen")}
            </p>
          )}
        </div>

        <label className="flex cursor-pointer items-center gap-2 text-xs text-[#475569]">
          <input
            type="checkbox"
            checked={permiteIntercambio}
            onChange={(e) => setPermiteIntercambio(e.target.checked)}
            className="accent-[#F97316]"
          />
          Permite intercambio automático de datos
        </label>

        <FileUploadDropzone
          perfil="convenio-universidad"
          entidadId={universidadId}
          file={archivoPdf}
          onSelectFile={setArchivoPdf}
          label="Documento PDF del Convenio"
          disabled={guardando}
        />
      </form>
    </Modal>
  );
}
