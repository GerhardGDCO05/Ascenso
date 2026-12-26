import { Badge } from "@/components/ui/badge";
import {
  formatearEntero,
  formatearMontoConMoneda,
  formatearPorcentaje,
} from "@/components/indicadores/indicadores-utils";
import type { IndicadorDireccionItemDto } from "@/lib/api/ms-aud/types";

export interface FilaIndicadorDesglose {
  id: string;
  nombrePrograma: string;
  nombrePeriodo: string;
  item: IndicadorDireccionItemDto;
}

export interface GraficoDesgloseProgramasProps {
  filas: readonly FilaIndicadorDesglose[];
}

const ANCHO_VIEWBOX = 1000;

export function GraficoDesgloseProgramas({ filas }: GraficoDesgloseProgramasProps) {
  const filasOrdenadasGrafico = [...filas].sort((a, b) => {
    const difTasa = b.item.tasaAprobacionPorcentaje - a.item.tasaAprobacionPorcentaje;
    if (difTasa !== 0) {
      return difTasa;
    }
    const difPrograma = a.nombrePrograma.localeCompare(b.nombrePrograma, "es");
    if (difPrograma !== 0) {
      return difPrograma;
    }
    return a.nombrePeriodo.localeCompare(b.nombrePeriodo, "es");
  });

  const filasOrdenadasTabla = [...filas].sort((a, b) => {
    const difPeriodo = a.nombrePeriodo.localeCompare(b.nombrePeriodo, "es");
    if (difPeriodo !== 0) {
      return difPeriodo;
    }
    return a.nombrePrograma.localeCompare(b.nombrePrograma, "es");
  });

  return (
    <div className="space-y-6">
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs sm:p-6">
        <div className="flex flex-wrap items-start justify-between gap-2">
          <div>
            <h2 className="font-display text-base font-semibold text-[#0F172A]">
              Tasa de aprobación por programa y periodo
            </h2>
            <p className="mt-0.5 text-xs text-[#64748B]">
              Comparativa de becas activadas respecto a las postulaciones recibidas en cada ciclo.
            </p>
          </div>
          <Badge variant="neutral">
            {filas.length} {filas.length === 1 ? "registro" : "registros"}
          </Badge>
        </div>

        <div className="mt-5 space-y-4">
          {filasOrdenadasGrafico.map((fila) => {
            const tasaAcotada = Number.isFinite(fila.item.tasaAprobacionPorcentaje)
              ? Math.max(0, Math.min(100, fila.item.tasaAprobacionPorcentaje))
              : 0;
            const anchoBarra = Math.round((tasaAcotada / 100) * ANCHO_VIEWBOX);
            const colorBarra = tasaAcotada >= 50 ? "#10B981" : "#F97316";
            const descripcionGrafico = `${fila.nombrePrograma}, ${fila.nombrePeriodo}: tasa de aprobación de ${formatearPorcentaje(tasaAcotada)} (${formatearEntero(fila.item.becasActivadas)} becas activadas de ${formatearEntero(fila.item.postulantesRecibidos)} postulaciones recibidas).`;

            return (
              <div key={fila.id} className="space-y-1.5">
                <div className="flex flex-wrap items-baseline justify-between gap-x-3 gap-y-1">
                  <div className="flex min-w-0 flex-wrap items-baseline gap-x-2">
                    <span className="text-sm font-medium text-[#0F172A]">
                      {fila.nombrePrograma}
                    </span>
                    <span className="text-xs text-[#64748B]">{fila.nombrePeriodo}</span>
                  </div>
                  <div className="flex shrink-0 items-baseline gap-2">
                    <span className="text-xs text-[#64748B] tabular-nums">
                      {formatearEntero(fila.item.becasActivadas)} /{" "}
                      {formatearEntero(fila.item.postulantesRecibidos)}
                    </span>
                    <span className="font-display text-sm font-semibold text-[#0F172A] tabular-nums">
                      {formatearPorcentaje(tasaAcotada)}
                    </span>
                  </div>
                </div>

                <svg
                  viewBox={`0 0 ${ANCHO_VIEWBOX} 14`}
                  preserveAspectRatio="none"
                  className="h-3 w-full overflow-hidden rounded-full"
                  role="img"
                  aria-label={descripcionGrafico}
                >
                  <rect x={0} y={0} width={ANCHO_VIEWBOX} height={14} fill="#F1F5F9" />
                  {anchoBarra > 0 && (
                    <rect x={0} y={0} width={anchoBarra} height={14} fill={colorBarra} />
                  )}
                </svg>
              </div>
            );
          })}
        </div>
      </section>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="border-b border-[#E2E8F0] px-5 py-4 sm:px-6">
          <h2 className="font-display text-base font-semibold text-[#0F172A]">
            Desglose por programa y periodo
          </h2>
          <p className="mt-0.5 text-xs text-[#64748B]">
            Indicadores operativos y saldos financieros separados por moneda para cada programa de
            becas.
          </p>
        </div>

        <div className="overflow-x-auto">
          <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-sm">
            <thead className="bg-[#F8FAFC] text-xs font-semibold uppercase tracking-wider text-[#475569]">
              <tr>
                <th scope="col" className="px-5 py-3">
                  Programa de becas
                </th>
                <th scope="col" className="px-4 py-3">
                  Periodo académico
                </th>
                <th scope="col" className="px-4 py-3 text-right">
                  Postulantes (activos / recibidos)
                </th>
                <th scope="col" className="px-4 py-3 text-right">
                  Becas activadas
                </th>
                <th scope="col" className="px-4 py-3 text-right">
                  Tasa de aprobación
                </th>
                <th scope="col" className="px-4 py-3 text-center">
                  En riesgo
                </th>
                <th scope="col" className="px-5 py-3">
                  Presupuesto por moneda
                </th>
              </tr>
            </thead>
            <tbody className="divide-y divide-[#F1F5F9] bg-white">
              {filasOrdenadasTabla.map((fila) => {
                const { item } = fila;
                return (
                  <tr key={fila.id} className="align-top transition-colors hover:bg-[#F8FAFC]/80">
                    <td className="min-w-[180px] px-5 py-3.5 font-medium text-[#0F172A]">
                      {fila.nombrePrograma}
                    </td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-[#475569]">
                      {fila.nombrePeriodo}
                    </td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-right tabular-nums">
                      <span className="font-semibold text-[#0F172A]">
                        {formatearEntero(item.postulantesActivosCiclo)}
                      </span>
                      <span className="text-[#64748B]">
                        {" "}
                        / {formatearEntero(item.postulantesRecibidos)}
                      </span>
                    </td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-right font-semibold text-[#0F172A] tabular-nums">
                      {formatearEntero(item.becasActivadas)}
                    </td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-right font-medium text-[#0F172A] tabular-nums">
                      {formatearPorcentaje(item.tasaAprobacionPorcentaje)}
                    </td>
                    <td className="whitespace-nowrap px-4 py-3.5 text-center">
                      {item.becariosEnRiesgoIncumplimiento > 0 ? (
                        <Badge variant="danger" dot>
                          {formatearEntero(item.becariosEnRiesgoIncumplimiento)}
                        </Badge>
                      ) : (
                        <Badge variant="success">0</Badge>
                      )}
                    </td>
                    <td className="min-w-[240px] px-5 py-3.5 text-xs">
                      {item.presupuestosPorMoneda.length === 0 ? (
                        <span className="text-[#94A3B8]">Sin movimientos</span>
                      ) : (
                        <ul className="space-y-2">
                          {item.presupuestosPorMoneda.map((presupuesto) => (
                            <li
                              key={presupuesto.moneda}
                              className="rounded-md border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1.5"
                            >
                              <div className="flex items-center justify-between gap-2">
                                <span className="font-semibold text-[#0F172A]">
                                  {presupuesto.moneda}
                                </span>
                                <span className="font-medium text-[#475569] tabular-nums">
                                  {formatearPorcentaje(presupuesto.porcentajeEjecutado)} ejecutado
                                </span>
                              </div>
                              <div className="mt-1 flex flex-wrap gap-x-3 gap-y-0.5 text-[#475569] tabular-nums">
                                <span>
                                  Disponible:{" "}
                                  <strong className="font-semibold text-[#0F172A]">
                                    {formatearMontoConMoneda(
                                      presupuesto.presupuestoDisponible,
                                      presupuesto.moneda,
                                    )}
                                  </strong>
                                </span>
                                <span>
                                  Ejecutado:{" "}
                                  {formatearMontoConMoneda(
                                    presupuesto.presupuestoEjecutado,
                                    presupuesto.moneda,
                                  )}
                                </span>
                                {presupuesto.presupuestoComprometido > 0 && (
                                  <span>
                                    Comprometido:{" "}
                                    {formatearMontoConMoneda(
                                      presupuesto.presupuestoComprometido,
                                      presupuesto.moneda,
                                    )}
                                  </span>
                                )}
                              </div>
                            </li>
                          ))}
                        </ul>
                      )}
                    </td>
                  </tr>
                );
              })}
            </tbody>
          </table>
        </div>
      </section>
    </div>
  );
}
