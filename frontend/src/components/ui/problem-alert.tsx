import { AlertTriangle, ShieldAlert, X } from "lucide-react";
import { ApiProblemError } from "@/lib/api/problem-details";

export interface ProblemAlertProps {
  error: unknown;
  onDismiss?: () => void;
  className?: string;
  ocultarMetadatosTecnicos?: boolean;
}

export function ProblemAlert({
  error,
  onDismiss,
  className = "",
  ocultarMetadatosTecnicos = false,
}: ProblemAlertProps) {
  if (!error) {
    return null;
  }

  const esProblem = error instanceof ApiProblemError;
  const esPermisoDenegado = esProblem && error.esPermisoDenegado;
  const titulo = esProblem ? error.title : "No se pudo completar la operación";
  const detalle = esProblem
    ? error.detail ?? error.message
    : error instanceof Error
      ? error.message
      : "Ocurrió un error inesperado.";
  const codigo = esProblem ? error.codigo : undefined;
  const status = esProblem && error.status > 0 ? error.status : undefined;
  const fieldErrors = esProblem && error.errors ? Object.entries(error.errors) : [];
  const metadatosTooltip = [status ? `HTTP ${status}` : "", codigo ?? ""]
    .filter(Boolean)
    .join(" · ");

  return (
    <div
      role="alert"
      className={`rounded-lg border px-4 py-3 text-sm ${
        esPermisoDenegado
          ? "border-[#FDE68A] bg-[#FEF3C7] text-[#92400E]"
          : "border-[#FECACA] bg-[#FEF2F2] text-[#991B1B]"
      } ${className}`}
    >
      <div className="flex items-start gap-2.5">
        {esPermisoDenegado ? (
          <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
        ) : (
          <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
        )}
        <div className="min-w-0 flex-1">
          <div className="flex flex-wrap items-center gap-2">
            <span
              className="font-semibold"
              title={ocultarMetadatosTecnicos && metadatosTooltip ? metadatosTooltip : undefined}
            >
              {titulo}
            </span>
            {!ocultarMetadatosTecnicos && status && (
              <span className="rounded bg-white/70 px-1.5 py-0.5 font-mono text-[10px] font-semibold">
                HTTP {status}
              </span>
            )}
            {!ocultarMetadatosTecnicos && codigo && (
              <span className="rounded bg-white/70 px-1.5 py-0.5 font-mono text-[10px] font-semibold">
                {codigo}
              </span>
            )}
          </div>
          {detalle && <p className="mt-1 text-xs leading-relaxed opacity-90">{detalle}</p>}
          {fieldErrors.length > 0 && (
            <ul className="mt-2 list-disc space-y-0.5 pl-4 text-xs">
              {fieldErrors.map(([campo, mensajes]) => (
                <li key={campo}>
                  <strong className="font-semibold">{campo}:</strong> {mensajes.join(" ")}
                </li>
              ))}
            </ul>
          )}
        </div>
        {onDismiss && (
          <button
            type="button"
            onClick={onDismiss}
            className="rounded p-0.5 opacity-70 transition-opacity hover:opacity-100"
            aria-label="Ocultar aviso"
          >
            <X className="h-4 w-4" />
          </button>
        )}
      </div>
    </div>
  );
}
