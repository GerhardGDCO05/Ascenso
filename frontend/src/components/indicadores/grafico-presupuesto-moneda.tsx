import { Badge } from "@/components/ui/badge";
import {
  calcularSegmentosPresupuestoSvg,
  formatearMontoConMoneda,
  formatearPorcentaje,
} from "@/components/indicadores/indicadores-utils";
import type { PresupuestoIndicadorMonedaDto } from "@/lib/api/ms-aud/types";

export interface GraficoPresupuestoMonedaProps {
  totales: readonly PresupuestoIndicadorMonedaDto[];
}

const ANCHO_VIEWBOX = 1000;

export function GraficoPresupuestoMoneda({ totales }: GraficoPresupuestoMonedaProps) {
  return (
    <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs sm:p-6">
      <div className="flex flex-wrap items-start justify-between gap-2">
        <div>
          <h2 className="font-display text-base font-semibold text-[#0F172A]">
            Ejecución presupuestaria por moneda
          </h2>
          <p className="mt-0.5 text-xs text-[#64748B]">
            Distribución de fondos ejecutados, comprometidos y disponibles separados por divisa.
          </p>
        </div>
        {totales.length > 1 && (
          <Badge variant="neutral">{totales.length} monedas activas</Badge>
        )}
      </div>

      {totales.length === 0 ? (
        <div className="mt-4 rounded-lg border border-dashed border-[#CBD5E1] bg-[#F8FAFC] px-4 py-6 text-center text-xs text-[#64748B]">
          No existen saldos presupuestarios proyectados para los criterios seleccionados.
        </div>
      ) : (
        <div className="mt-5 space-y-4">
          {totales.map((item) => {
            const segmentos = calcularSegmentosPresupuestoSvg(item, ANCHO_VIEWBOX);
            const resumenAccesible = [
              `Ejecución presupuestaria en ${item.moneda}:`,
              `${formatearPorcentaje(item.porcentajeEjecutado)} ejecutado.`,
              `Ejecutado ${formatearMontoConMoneda(item.presupuestoEjecutado, item.moneda)},`,
              segmentos.tieneComprometido
                ? `comprometido ${formatearMontoConMoneda(item.presupuestoComprometido, item.moneda)},`
                : "",
              `disponible ${formatearMontoConMoneda(item.presupuestoDisponible, item.moneda)}`,
              `de ${formatearMontoConMoneda(item.presupuestoGestionado, item.moneda)} gestionados.`,
            ]
              .filter(Boolean)
              .join(" ");

            return (
              <div
                key={item.moneda}
                className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC]/80 p-4"
              >
                <div className="flex flex-wrap items-baseline justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-2">
                    <Badge variant="dark">{item.moneda}</Badge>
                    <span className="text-xs text-[#475569]">
                      Gestionado:{" "}
                      <strong className="font-semibold text-[#0F172A] tabular-nums">
                        {formatearMontoConMoneda(item.presupuestoGestionado, item.moneda)}
                      </strong>
                    </span>
                  </div>
                  <div className="flex items-baseline gap-1.5">
                    <span className="font-display text-lg font-bold text-[#0F172A] tabular-nums">
                      {formatearPorcentaje(item.porcentajeEjecutado)}
                    </span>
                    <span className="text-xs font-medium text-[#64748B]">ejecutado</span>
                  </div>
                </div>

                <div className="mt-3">
                  <svg
                    viewBox={`0 0 ${ANCHO_VIEWBOX} 20`}
                    preserveAspectRatio="none"
                    className="h-3.5 w-full overflow-hidden rounded-full"
                    role="img"
                    aria-label={resumenAccesible}
                  >
                    <rect x={0} y={0} width={ANCHO_VIEWBOX} height={20} fill="#E2E8F0" />
                    {segmentos.anchoEjecutado > 0 && (
                      <rect
                        x={0}
                        y={0}
                        width={segmentos.anchoEjecutado}
                        height={20}
                        fill="#F97316"
                      />
                    )}
                    {segmentos.tieneComprometido && segmentos.anchoComprometido > 0 && (
                      <rect
                        x={segmentos.anchoEjecutado}
                        y={0}
                        width={segmentos.anchoComprometido}
                        height={20}
                        fill="#F59E0B"
                      />
                    )}
                    {segmentos.anchoDisponible > 0 && (
                      <rect
                        x={segmentos.anchoEjecutado + segmentos.anchoComprometido}
                        y={0}
                        width={segmentos.anchoDisponible}
                        height={20}
                        fill="#10B981"
                      />
                    )}
                  </svg>
                </div>

                <dl
                  className={`mt-3 grid grid-cols-1 gap-2.5 text-xs ${
                    segmentos.tieneComprometido ? "sm:grid-cols-3" : "sm:grid-cols-2"
                  }`}
                >
                  <div className="flex items-center justify-between gap-2 rounded-md border border-[#E2E8F0] bg-white px-3 py-2">
                    <dt className="flex items-center gap-2 font-medium text-[#475569]">
                      <span className="h-2.5 w-2.5 shrink-0 rounded-full bg-[#F97316]" />
                      Ejecutado
                    </dt>
                    <dd className="font-semibold text-[#0F172A] tabular-nums">
                      {formatearMontoConMoneda(item.presupuestoEjecutado, item.moneda)}
                    </dd>
                  </div>

                  {segmentos.tieneComprometido && (
                    <div className="flex items-center justify-between gap-2 rounded-md border border-[#E2E8F0] bg-white px-3 py-2">
                      <dt className="flex items-center gap-2 font-medium text-[#475569]">
                        <span className="h-2.5 w-2.5 shrink-0 rounded-full bg-[#F59E0B]" />
                        Comprometido
                      </dt>
                      <dd className="font-semibold text-[#0F172A] tabular-nums">
                        {formatearMontoConMoneda(item.presupuestoComprometido, item.moneda)}
                      </dd>
                    </div>
                  )}

                  <div className="flex items-center justify-between gap-2 rounded-md border border-[#E2E8F0] bg-white px-3 py-2">
                    <dt className="flex items-center gap-2 font-medium text-[#475569]">
                      <span className="h-2.5 w-2.5 shrink-0 rounded-full bg-[#10B981]" />
                      Disponible
                    </dt>
                    <dd className="font-semibold text-[#0F172A] tabular-nums">
                      {formatearMontoConMoneda(item.presupuestoDisponible, item.moneda)}
                    </dd>
                  </div>
                </dl>
              </div>
            );
          })}
        </div>
      )}
    </section>
  );
}
