"use client";

import { useEffect, useState } from "react";
import { FileUploadDropzone } from "@/components/ui/file-upload-dropzone";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import type { ConvenioDto } from "@/lib/api/ms-prg/types";
import { registrarNuevoConvenio } from "@/lib/api/ms-prg/universidades.service";
import { firebaseStorageAdapter } from "@/lib/storage/firebase-storage.adapter";

export interface NuevoConvenioModalProps {
  open: boolean;
  onClose: () => void;
  universidadId: string;
  universidadNombre: string;
  onSuccess: (convenio: ConvenioDto) => void;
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
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setNumeroConvenio("");
    setTerminosResumen("");
    setFechaInicio("");
    setFechaFin("");
    setPermiteIntercambio(true);
    setArchivoPdf(null);
  }, [open, universidadId]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);

    if (!archivoPdf) {
      setError(new Error("Debes adjuntar el documento PDF del nuevo convenio."));
      return;
    }

    if (fechaFin <= fechaInicio) {
      setError(new Error("La fecha de fin debe ser posterior a la fecha de inicio."));
      return;
    }

    setGuardando(true);
    try {
      const carga = await firebaseStorageAdapter.subirDocumento(archivoPdf, {
        perfil: "convenio-universidad",
        entidadId: universidadId,
      });

      const creado = await registrarNuevoConvenio(universidadId, {
        numeroConvenio: numeroConvenio.trim(),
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
        <>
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
        </>
      }
    >
      <form id="form-nuevo-convenio" onSubmit={manejarSubmit} className="space-y-4">
        <ProblemAlert error={error} onDismiss={() => setError(null)} />

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">N° Convenio *</label>
          <input
            type="text"
            required
            value={numeroConvenio}
            onChange={(e) => setNumeroConvenio(e.target.value)}
            placeholder="CONV-UCAB-2026-02"
            className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 font-mono text-sm focus:border-[#F97316] focus:outline-none"
          />
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Fecha Inicio *
            </label>
            <input
              type="date"
              required
              value={fechaInicio}
              onChange={(e) => setFechaInicio(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Fecha Fin *</label>
            <input
              type="date"
              required
              value={fechaFin}
              onChange={(e) => setFechaFin(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Resumen de Términos *
          </label>
          <textarea
            rows={3}
            required
            value={terminosResumen}
            onChange={(e) => setTerminosResumen(e.target.value)}
            placeholder="Alcance de cobertura, condiciones de renovación y facturación..."
            className="w-full rounded-lg border border-[#E2E8F0] px-3 py-2 text-sm focus:border-[#F97316] focus:outline-none"
          />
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
