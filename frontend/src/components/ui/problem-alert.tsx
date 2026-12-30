import { textoVisible } from "@/lib/presentacion";
import { AlertTriangle, ShieldAlert, X } from "lucide-react";
import { ApiProblemError } from "@/lib/api/problem-details";

export interface ProblemAlertProps {
  error: unknown;
  onDismiss?: () => void;
  className?: string;
  ocultarMetadatosTecnicos?: boolean;
}

const ETIQUETAS_CAMPO: Record<string, string> = {
  universidadeselegiblesids: "Universidades elegibles",
  carreraselegiblesids: "Carreras elegibles",
  identificacionfiscal: "Identificación fiscal",
  numeroreferenciabancaria: "Número de referencia bancaria",
  urlcomprobantefirebase: "Comprobante de transferencia",
  montoaporte: "Monto del aporte",
  montoasignado: "Monto asignado",
  periodoacademicoid: "Período académico",
  razonsocialnombre: "Razón social o nombre",
  direccionfiscal: "Dirección fiscal",
  nombrerepresentante: "Nombre del representante",
  emailcontacto: "Correo del contacto",
  telefonocontacto: "Teléfono del contacto",
};

function limpiarDetalleUsuario(texto: string): string {
  return texto
    .replace(/\s*\(RN-[A-Z]{2,5}-\d{1,3}\)/gi, "")
    .replace(
      /\s*'[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}'/gi,
      " seleccionado",
    )
    .replace(/\s{2,}/g, " ")
    .trim();
}

function humanizarNombreCampo(campo: string): string {
  const segmento = campo.split(".").pop() ?? campo;
  const clave = segmento.replace(/[\[\]\d]/g, "").toLowerCase();
  if (ETIQUETAS_CAMPO[clave]) {
    return ETIQUETAS_CAMPO[clave];
  }
  return segmento
    .replace(/Ids?$/i, "")
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .trim();
}

function humanizarMensajeValidacion(mensaje: string): string {
  const limpio = mensaje.trim();
  if (/must not be empty\.?$/i.test(limpio)) {
    return "Este campo es obligatorio.";
  }
  const mayorQue = limpio.match(/must be greater than '([^']+)'\.?$/i);
  if (mayorQue) {
    return `Debe ser mayor que ${mayorQue[1]}.`;
  }
  return limpiarDetalleUsuario(limpio);
}

function humanizarTitulo(titulo: string, esPermisoDenegado: boolean): string {
  if (esPermisoDenegado) return "No tienes permiso para realizar esta acción";
  const normalizado = titulo.trim().toLowerCase();
  if (normalizado === "error de validación de solicitud" || normalizado === "one or more validation errors occurred.") {
    return "Revisa los datos ingresados";
  }
  if (normalizado === "error de regla de negocio") {
    return "No se pudo realizar la operación";
  }
  return titulo;
}

export function ProblemAlert({
  error,
  onDismiss,
  className = "",
  ocultarMetadatosTecnicos = true,
}: ProblemAlertProps) {
  if (!error) {
    return null;
  }

  const esProblem = error instanceof ApiProblemError;
  const esPermisoDenegado = esProblem && error.esPermisoDenegado;
  const tituloCrudo = textoVisible(esProblem ? error.title : null, "No se pudo completar la operación");
  const titulo = ocultarMetadatosTecnicos
    ? humanizarTitulo(tituloCrudo, esPermisoDenegado)
    : tituloCrudo;
  const detalleCrudo = esProblem
    ? error.detail ?? error.message
    : error instanceof Error
      ? error.message
      : "Ocurrió un error inesperado.";
  const detalle = textoVisible(ocultarMetadatosTecnicos ? limpiarDetalleUsuario(detalleCrudo) : detalleCrudo);
  const codigo = esProblem ? textoVisible(error.codigo) : undefined;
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
                  <strong className="font-semibold">
                    {ocultarMetadatosTecnicos ? humanizarNombreCampo(textoVisible(campo, "Campo")) : textoVisible(campo, "Campo")}:
                  </strong>{" "}
                  {mensajes
                    .map((m) => textoVisible(ocultarMetadatosTecnicos ? humanizarMensajeValidacion(m) : m, "Valor inválido"))
                    .join(" ")}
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
