import { Badge } from "@/components/ui/badge";
import { etiquetaCodigo } from "@/lib/api/ms-becas/catalogo";
import type { EvaluacionPermanenciaDto } from "@/lib/api/ms-becas/types";

export function CondicionesPermanencia({ evaluacion }: { evaluacion: EvaluacionPermanenciaDto }) {
  if (!evaluacion.detalleCondiciones.length) {
    return <p className="text-xs text-[#92400E]">El detalle de las condiciones no está disponible.</p>;
  }

  return (
    <ul className="grid gap-2 text-xs">
      {evaluacion.detalleCondiciones.map((detalle) => (
        <li
          key={detalle.condicion}
          className={`flex flex-wrap items-center justify-between gap-2 rounded-lg border px-3 py-2 ${
            detalle.cumple ? "border-[#E2E8F0] bg-white" : "border-[#FECACA] bg-[#FEF2F2]"
          }`}
        >
          <div>
            <p className="font-semibold text-[#0F172A]">{etiquetaCodigo(detalle.condicion)}</p>
            <p className="mt-1 tabular-nums text-[#475569]">
              Requerido <strong>{detalle.valorRequerido}</strong> · Obtenido{" "}
              <strong>{detalle.valorObtenido}</strong>
            </p>
          </div>
          <Badge variant={detalle.cumple ? "success" : "danger"}>
            {detalle.cumple ? "Cumple" : "No cumple"}
          </Badge>
        </li>
      ))}
    </ul>
  );
}

export function PermanenciaBecario({ evaluacion }: { evaluacion: EvaluacionPermanenciaDto | null }) {
  if (!evaluacion) {
    return <p className="w-full text-[#475569]">Pendiente de evaluación de permanencia.</p>;
  }

  const pendiente = evaluacion.estadoConfirmacion === "PENDIENTE_CONFIRMACION";
  const rechazada = evaluacion.estadoConfirmacion === "RECHAZADA";
  const aplicada = evaluacion.consecuenciaAplicada;
  const resultado = pendiente
    ? "La coordinación aún debe validar la evaluación."
    : rechazada
      ? "La coordinación rechazó la evaluación. No se aplicó ninguna consecuencia."
      : aplicada
        ? `Consecuencia aplicada — ${etiquetaCodigo(aplicada)}.`
        : evaluacion.cumpleCondiciones
          ? "Cumples las condiciones de permanencia."
          : "La coordinación confirmó el incumplimiento. La consecuencia está pendiente de aplicación.";

  return (
    <div className="w-full min-w-0 space-y-3 border-t border-[#E2E8F0] pt-3">
      <div>
        <h4 className="text-sm font-semibold text-[#0F172A]">Evaluación de permanencia</h4>
        <p className="mt-1 text-[#475569]">{resultado}</p>
      </div>
      <CondicionesPermanencia evaluacion={evaluacion} />
      <div className="rounded-lg border border-[#BFDBFE] bg-[#EFF6FF] px-3 py-2 text-[#1E40AF]">
        <p className="font-semibold">Tu siguiente paso</p>
        <p className="mt-1 whitespace-pre-wrap break-words leading-5">
          {pendiente
            ? "Espera la decisión de la coordinación. Podrás consultarla aquí."
            : evaluacion.siguientePasoBecario?.trim() || "Consulta con la coordinación de tu programa."}
        </p>
      </div>
    </div>
  );
}
