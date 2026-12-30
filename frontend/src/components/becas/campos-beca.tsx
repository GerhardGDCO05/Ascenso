"use client";

import { textoVisible } from "@/lib/presentacion";
import { useRef, useState, type ReactNode } from "react";
import {
  AlertTriangle,
  CheckCircle2,
  FileText,
  Info,
  Loader2,
  RefreshCw,
  ShieldAlert,
  Trash2,
  Upload,
  X,
} from "lucide-react";
import { validarPdfSeleccionado } from "@/lib/api/ms-becas/http";

export const CLASE_ETIQUETA_BECA =
  "block text-xs font-semibold text-[#0F172A]";

export const CLASE_CAMPO_BECA =
  "mt-1 h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none";

export const CLASE_AREA_BECA =
  "mt-1 min-h-24 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none";

export const CLASE_BOTON_PRIMARIO =
  "inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:bg-[#CBD5E1] disabled:text-white";

export const CLASE_BOTON_SECUNDARIO =
  "inline-flex h-9 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50";

export const CLASE_BOTON_PELIGRO =
  "inline-flex h-9 items-center justify-center gap-1.5 rounded-lg border border-[#FECACA] bg-white px-3 text-xs font-semibold text-[#B91C1C] transition-colors hover:bg-[#FEF2F2] disabled:cursor-not-allowed disabled:opacity-50";

interface AvisoPendienteContratoProps {
  titulo: string;
  descripcion: string;
  onReintentar?: () => void;
  reintentando?: boolean;
}

export function AvisoPendienteContrato({
  titulo,
  descripcion,
  onReintentar,
  reintentando = false,
}: AvisoPendienteContratoProps) {
  return (
    <div className="flex flex-col justify-between gap-3 rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-xs text-[#92400E] sm:flex-row sm:items-center">
      <div className="flex items-start gap-2.5">
        <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
        <div>
          <p className="font-semibold">{titulo}</p>
          <p className="mt-0.5 leading-relaxed text-[#A16207]">{descripcion}</p>
        </div>
      </div>
      {onReintentar && (
        <button
          type="button"
          onClick={onReintentar}
          disabled={reintentando}
          className="inline-flex h-8 shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#FDE68A] bg-white px-2.5 text-xs font-semibold text-[#92400E] hover:bg-[#FEF3C7] disabled:opacity-60"
        >
          {reintentando ? (
            <Loader2 className="h-3.5 w-3.5 animate-spin" />
          ) : (
            <RefreshCw className="h-3.5 w-3.5" />
          )}
          Reintentar
        </button>
      )}
    </div>
  );
}

interface AvisoExitoBecaProps {
  mensaje: string;
  onCerrar?: () => void;
}

export function AvisoExitoBeca({ mensaje, onCerrar }: AvisoExitoBecaProps) {
  return (
    <div className="flex items-center justify-between gap-2 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-2.5 text-xs font-medium text-[#166534]">
      <span className="flex items-center gap-2">
        <CheckCircle2 className="h-4 w-4 shrink-0" />
        {mensaje}
      </span>
      {onCerrar && (
        <button
          type="button"
          onClick={onCerrar}
          className="rounded p-0.5 opacity-70 hover:opacity-100"
          aria-label="Ocultar mensaje"
        >
          <X className="h-3.5 w-3.5" />
        </button>
      )}
    </div>
  );
}

interface AvisoRolBecaProps {
  mensaje: string;
  tipo?: "info" | "alerta";
}

export function AvisoRolBeca({ mensaje, tipo = "info" }: AvisoRolBecaProps) {
  const esAlerta = tipo === "alerta";
  return (
    <div
      className={`flex items-start gap-2.5 rounded-lg border px-4 py-2.5 text-xs ${
        esAlerta
          ? "border-[#FDE68A] bg-[#FFFBEB] text-[#92400E]"
          : "border-[#BFDBFE] bg-[#EFF6FF] text-[#1E40AF]"
      }`}
    >
      {esAlerta ? (
        <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0" />
      ) : (
        <Info className="mt-0.5 h-4 w-4 shrink-0" />
      )}
      <span className="leading-relaxed">{mensaje}</span>
    </div>
  );
}

interface SelectorPdfBecaProps {
  archivo: File | null;
  onCambiar: (archivo: File | null) => void;
  label?: string;
  helperText?: string;
  disabled?: boolean;
}

export function SelectorPdfBeca({
  archivo,
  onCambiar,
  label = "Documento PDF",
  helperText = "Únicamente PDF (.pdf) de hasta 5 MB con contenido válido.",
  disabled = false,
}: SelectorPdfBecaProps) {
  const inputRef = useRef<HTMLInputElement>(null);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);

  function manejarArchivo(seleccionado: File | null) {
    setErrorValidacion(null);
    if (!seleccionado) {
      onCambiar(null);
      return;
    }

    const error = validarPdfSeleccionado(seleccionado);
    if (error) {
      setErrorValidacion(error);
      onCambiar(null);
      return;
    }

    onCambiar(seleccionado);
  }

  return (
    <div className="space-y-1.5">
      <label className={CLASE_ETIQUETA_BECA}>
        {label} <span className="text-[#EF4444]">*</span>
      </label>
      <input
        ref={inputRef}
        type="file"
        accept=".pdf,application/pdf"
        disabled={disabled}
        className="hidden"
        onChange={(event) => {
          const elegido = event.target.files?.[0] ?? null;
          manejarArchivo(elegido);
          event.target.value = "";
        }}
      />

      {archivo ? (
        <div className="flex items-center justify-between gap-3 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3">
          <div className="flex min-w-0 items-center gap-2.5">
            <span className="flex h-9 w-9 shrink-0 items-center justify-center rounded-lg bg-[#FEE2E2] text-[#DC2626]">
              <FileText className="h-4 w-4" />
            </span>
            <div className="min-w-0">
              <p className="truncate text-xs font-semibold text-[#0F172A]">{textoVisible(archivo.name, "Documento adjunto")}</p>
              <p className="text-[11px] text-[#64748B]">
                {(archivo.size / (1024 * 1024)).toFixed(2)} MB · PDF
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
            Seleccionar documento PDF
          </span>
          <span className="text-[11px] text-[#64748B]">{helperText}</span>
        </button>
      )}

      {errorValidacion && <p className="text-xs font-medium text-[#DC2626]">{errorValidacion}</p>}
    </div>
  );
}

interface DatoResumenBecaProps {
  label: string;
  children: ReactNode;
  className?: string;
}

export function DatoResumenBeca({ label, children, className = "" }: DatoResumenBecaProps) {
  return (
    <div className={`rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs ${className}`}>
      <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">{label}</p>
      <div className="mt-1 text-[#0F172A]">{children}</div>
    </div>
  );
}
