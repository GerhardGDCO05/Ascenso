"use client";

import { textoVisible } from "@/lib/presentacion";

import { useRef, useState } from "react";
import { FileText, Trash2, Upload } from "lucide-react";
import type { PerfilCargaDocumento } from "@/lib/storage/types";
import {
  TIPOS_MIME_POR_PERFIL,
  obtenerTamanoMaximoBytes,
  validarArchivoParaCarga,
} from "@/lib/storage/validation";

export interface FileUploadDropzoneProps {
  perfil: PerfilCargaDocumento;
  entidadId: string;
  file: File | null;
  onSelectFile: (file: File | null) => void;
  label: string;
  helperText?: string;
  disabled?: boolean;
}

export function FileUploadDropzone({
  perfil,
  entidadId,
  file,
  onSelectFile,
  label,
  helperText,
  disabled = false,
}: FileUploadDropzoneProps) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);

  const accept = TIPOS_MIME_POR_PERFIL[perfil].join(",");
  const maxMb = (obtenerTamanoMaximoBytes() / (1024 * 1024)).toFixed(0);

  function manejarArchivo(seleccionado: File | null) {
    setErrorValidacion(null);
    if (!seleccionado) {
      onSelectFile(null);
      return;
    }

    try {
      validarArchivoParaCarga(seleccionado, perfil, entidadId || "borrador");
      onSelectFile(seleccionado);
    } catch (error) {
      setErrorValidacion(
        error instanceof Error ? error.message : "El archivo seleccionado no es válido.",
      );
      onSelectFile(null);
    }
  }

  return (
    <div className="space-y-1.5">
      <label className="block text-xs font-semibold text-[#0F172A]">
        {label} <span className="text-[#EF4444]">*</span>
      </label>

      <input
        ref={inputRef}
        type="file"
        accept={accept}
        disabled={disabled}
        className="hidden"
        onChange={(event) => {
          const elegido = event.target.files?.[0] ?? null;
          manejarArchivo(elegido);
          event.target.value = "";
        }}
      />

      {file ? (
        <div className="flex items-center justify-between gap-3 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
          <div className="flex min-w-0 items-center gap-2.5">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-[#FEE2E2] text-[#DC2626]">
              <FileText className="h-4 w-4" />
            </span>
            <div className="min-w-0">
              <p className="truncate text-xs font-semibold text-[#0F172A]">{textoVisible(file.name, "Documento adjunto")}</p>
              <p className="text-[11px] text-[#64748B]">
                {(file.size / (1024 * 1024)).toFixed(2)} MB · {file.type || "archivo"}
              </p>
            </div>
          </div>
          <div className="flex shrink-0 items-center gap-1">
            <button
              type="button"
              disabled={disabled}
              onClick={() => inputRef.current?.click()}
              className="rounded-md px-2 py-1 text-xs font-medium text-[#EA580C] hover:bg-[#FFF7ED]"
            >
              Cambiar
            </button>
            <button
              type="button"
              disabled={disabled}
              onClick={() => manejarArchivo(null)}
              className="rounded-md p-1 text-[#64748B] hover:bg-[#E2E8F0]/60 hover:text-[#DC2626]"
              aria-label="Quitar archivo"
            >
              <Trash2 className="h-4 w-4" />
            </button>
          </div>
        </div>
      ) : (
        <button
          type="button"
          disabled={disabled}
          onClick={() => inputRef.current?.click()}
          className="flex w-full flex-col items-center justify-center gap-1.5 rounded-lg border border-dashed border-[#CBD5E1] bg-[#F8FAFC] px-4 py-5 text-center transition-colors hover:border-[#F97316] hover:bg-[#FFF7ED]/50 disabled:cursor-not-allowed disabled:opacity-60"
        >
          <Upload className="h-5 w-5 text-[#F97316]" />
          <span className="text-xs font-semibold text-[#0F172A]">
            Seleccionar documento
          </span>
          <span className="text-[11px] text-[#64748B]">
            {helperText ??
              (perfil === "convenio-universidad"
                ? `Únicamente PDF (.pdf) · Máximo ${maxMb} MB`
                : `PDF recomendado (o PNG, JPEG, WebP) · Máximo ${maxMb} MB`)}
          </span>
        </button>
      )}

      {errorValidacion && <p className="text-xs font-medium text-[#DC2626]">{textoVisible(errorValidacion, "Archivo no válido")}</p>}
    </div>
  );
}
