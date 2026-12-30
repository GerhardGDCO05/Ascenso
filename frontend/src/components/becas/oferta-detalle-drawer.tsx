"use client";

import { codigoVisible } from "@/lib/api/ms-becas/presentacion-beca";
import { referenciaRuta } from "@/lib/referencia-ruta";
import { enlaceCartaOferta } from "@/lib/api/ms-becas/ofertas.service";
import Link from "next/link";
import {
  Ban,
  CalendarClock,
  CheckCircle2,
  Download,
  Flag,
  Loader2,
  UserRound,
} from "lucide-react";
import { CLASE_BOTON_PELIGRO, CLASE_BOTON_SECUNDARIO } from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  estaOfertaVencida,
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
  obtenerDiasRestantes,
} from "@/lib/api/ms-becas/formatters";
import { textoVisibleBeca } from "@/lib/api/ms-becas/http";
import type { OfertaBecaDto, OfertaResumenDto } from "@/lib/api/ms-becas/types";

export interface OfertaDetalleDrawerProps {
  open: boolean;
  onClose: () => void;
  oferta: OfertaBecaDto | null;
  resumen?: OfertaResumenDto | null;
  cargando?: boolean;
  error?: unknown;
  onDismissError?: () => void;
  nombrePrograma?: string;
  nombrePeriodo?: string;
  nombrePostulante?: string;
  documentoEstudiante?: string;
  puedeAnular?: boolean;
  onSolicitarAnular?: () => void;
  mostrarEnlaceBeca?: boolean;
}

function resumenVencimiento(estado: string, fechaVencimiento: string): {
  texto: string;
  clase: string;
} {
  if (estado !== "PENDIENTE_RESPUESTA") {
    return {
      texto: formatearFecha(fechaVencimiento),
      clase: "text-[#0F172A]",
    };
  }
  if (estaOfertaVencida(fechaVencimiento)) {
    return {
      texto: `${formatearFecha(fechaVencimiento)} · Plazo vencido`,
      clase: "text-[#B91C1C]",
    };
  }
  const dias = obtenerDiasRestantes(fechaVencimiento);
  if (dias === null) {
    return { texto: formatearFecha(fechaVencimiento), clase: "text-[#0F172A]" };
  }
  if (dias < 0) {
    return {
      texto: `${formatearFecha(fechaVencimiento)} · Plazo vencido`,
      clase: "text-[#B91C1C]",
    };
  }
  if (dias === 0) {
    return {
      texto: `${formatearFecha(fechaVencimiento)} · Vence hoy`,
      clase: "text-[#B91C1C]",
    };
  }
  return {
    texto: `${formatearFecha(fechaVencimiento)} · en ${dias} ${dias === 1 ? "día" : "días"}`,
    clase: dias <= 5 ? "text-[#B91C1C]" : "text-[#C2410C]",
  };
}

export function OfertaDetalleDrawer({
  open,
  onClose,
  oferta,
  resumen,
  cargando = false,
  error = null,
  onDismissError,
  nombrePrograma,
  nombrePeriodo,
  nombrePostulante,
  documentoEstudiante,
  puedeAnular = false,
  onSolicitarAnular,
  mostrarEnlaceBeca = false,
}: OfertaDetalleDrawerProps) {
  const codigoBeca = codigoVisible(resumen?.codigoBeca);
  const estado = oferta?.estado ?? resumen?.estado ?? "";
  const condiciones = oferta?.condicionesSnapshot ?? resumen?.condicionesSnapshot;
  const montoPeriodo = oferta?.montoOfertaPorPeriodo ?? resumen?.montoOfertaPorPeriodo;
  const montoTotal = oferta?.montoTotalEstimadoDuracion ?? resumen?.montoTotalEstimadoDuracion;
  const duracion = oferta?.duracionPeriodos ?? resumen?.duracionPeriodos;
  const fechaEmision = oferta?.fechaEmision ?? resumen?.fechaEmision;
  const fechaVencimiento =
    oferta?.fechaVencimientoAceptacion ?? resumen?.fechaVencimientoAceptacion;
  const fechaRespuesta = oferta?.fechaRespuesta ?? resumen?.fechaRespuesta;
  const motivoCierre = oferta?.motivoRechazoOAnulacion ?? resumen?.motivoRechazoOAnulacion;
  const urlCartaPdf = oferta?.urlCartaPdf || resumen?.urlCartaPdf || "";
  const documento = documentoEstudiante ?? resumen?.numeroDocumentoEstudiante;
  const becaId = oferta?.becaId ?? resumen?.becaId;
  const programaTexto =
    nombrePrograma ?? oferta?.nombrePrograma ?? resumen?.nombrePrograma ?? "Programa de beca";

  const subtítulo = nombrePeriodo ? `${programaTexto} · ${nombrePeriodo}` : programaTexto;
  const vencimiento =
    estado && fechaVencimiento ? resumenVencimiento(estado, fechaVencimiento) : null;

  return (
    <Drawer
      open={open}
      onClose={onClose}
      title="Detalle de Oferta de Beca"
      subtitle={subtítulo}
      eyebrow={codigoBeca ? codigoBeca : "Oferta de beca"}
      footer={
        <div className="flex w-full flex-wrap items-center justify-between gap-2">
          <div className="flex flex-wrap items-center gap-2">
            {urlCartaPdf && (
              <a
                href={enlaceCartaOferta(urlCartaPdf)}
                target="_blank"
                rel="noopener noreferrer"
                className={CLASE_BOTON_SECUNDARIO}
              >
                <Download className="h-3.5 w-3.5" />
                Descargar carta PDF
              </a>
            )}
            {mostrarEnlaceBeca && becaId && (
              <Link
                href={`/becas/otorgadas?becaId=${referenciaRuta(becaId)}`}
                className={CLASE_BOTON_SECUNDARIO}
              >
                Ver beca
              </Link>
            )}
          </div>

          {puedeAnular && estado === "PENDIENTE_RESPUESTA" && onSolicitarAnular && (
            <button
              type="button"
              onClick={onSolicitarAnular}
              className={CLASE_BOTON_PELIGRO}
            >
              <Ban className="h-3.5 w-3.5" />
              Anular oferta
            </button>
          )}
        </div>
      }
    >
      <div className="space-y-5">
        {Boolean(error) && (
          <ProblemAlert
            error={error}
            onDismiss={onDismissError}
            ocultarMetadatosTecnicos
          />
        )}

        {cargando && !resumen && !oferta ? (
          <div className="space-y-3">
            <Skeleton className="h-24 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
            <Skeleton className="h-28 w-full rounded-xl" />
          </div>
        ) : (
          <>
            {estado && (
              <div className="flex items-center justify-between gap-2">
                <span className="text-xs font-semibold text-[#64748B]">Estado actual</span>
                <div className="flex items-center gap-2">
                  {cargando && <Loader2 className="h-3.5 w-3.5 animate-spin text-[#F97316]" />}
                  <Badge variant={varianteEstado(estado)} dot>
                    {etiquetaCodigo(estado)}
                  </Badge>
                </div>
              </div>
            )}

            <section className="space-y-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
              <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                Resumen del estudiante y condiciones
              </p>

              {(nombrePostulante || documento) && (
                <div className="flex items-center gap-2.5">
                  <span className="flex h-8 w-8 shrink-0 items-center justify-center rounded-full bg-[#FFF7ED] text-[#EA580C]">
                    <UserRound className="h-4 w-4" />
                  </span>
                  <div className="min-w-0">
                    {nombrePostulante && (
                      <p className="truncate text-sm font-semibold text-[#0F172A]">
                        {nombrePostulante}
                      </p>
                    )}
                    {documento && (
                      <p className="text-xs text-[#64748B]">
                        Documento: <strong className="text-[#334155]">{documento}</strong>
                      </p>
                    )}
                  </div>
                </div>
              )}

              <div className="grid gap-3 border-t border-[#E2E8F0] pt-3 sm:grid-cols-2">
                <div>
                  <p className="text-[10px] font-bold uppercase text-[#64748B]">
                    Monto por periodo
                  </p>
                  <p className="mt-0.5 text-sm font-bold text-[#0F172A] tabular-nums">
                    {montoPeriodo !== undefined ? formatearMonedaUsd(montoPeriodo) : "—"}
                  </p>
                </div>
                <div>
                  <p className="text-[10px] font-bold uppercase text-[#64748B]">Total estimado</p>
                  <p className="mt-0.5 text-sm font-bold text-[#EA580C] tabular-nums">
                    {montoTotal !== undefined ? formatearMonedaUsd(montoTotal) : "—"}
                  </p>
                </div>
                <div>
                  <p className="text-[10px] font-bold uppercase text-[#64748B]">Duración</p>
                  <p className="mt-0.5 text-xs font-semibold text-[#0F172A]">
                    {duracion !== undefined
                      ? `${duracion} ${duracion === 1 ? "periodo" : "periodos"}`
                      : "—"}
                  </p>
                </div>
                <div>
                  <p className="text-[10px] font-bold uppercase text-[#64748B]">Vencimiento</p>
                  <p className={`mt-0.5 text-xs font-semibold ${vencimiento?.clase ?? "text-[#0F172A]"}`}>
                    {vencimiento?.texto ?? "—"}
                  </p>
                </div>
              </div>
            </section>

            {condiciones && (
              <section className="space-y-2.5 rounded-xl border border-[#E2E8F0] bg-white p-4">
                <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                  Condiciones de permanencia
                </p>
                <ul className="space-y-2 text-xs text-[#334155]">
                  <li className="flex items-start gap-2">
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                    <span>
                      Mantener un promedio académico mínimo de{" "}
                      <strong className="text-[#0F172A]">
                        {condiciones.promedioMinimoRenovacion.toFixed(2)} / 20
                      </strong>
                      .
                    </span>
                  </li>
                  <li className="flex items-start gap-2">
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                    <span>
                      Aprobar al menos{" "}
                      <strong className="text-[#0F172A]">
                        {condiciones.materiasMinimasAprobadas} materias
                      </strong>{" "}
                      por periodo académico.
                    </span>
                  </li>
                  <li className="flex items-start gap-2">
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                    <span>
                      No superar{" "}
                      <strong className="text-[#0F172A]">
                        {condiciones.maximoMateriasReprobadas}{" "}
                        {condiciones.maximoMateriasReprobadas === 1
                          ? "materia reprobada"
                          : "materias reprobadas"}
                      </strong>
                      .
                    </span>
                  </li>
                  <li className="flex items-start gap-2">
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                    <span>
                      Cumplir{" "}
                      <strong className="text-[#0F172A]">
                        {condiciones.horasServicioPorPeriodo} horas
                      </strong>{" "}
                      de servicio comunitario por periodo.
                    </span>
                  </li>
                </ul>
                <p className="border-t border-[#F1F5F9] pt-2 text-[11px] text-[#64748B]">
                  Consecuencia ante incumplimiento:{" "}
                  <strong className="text-[#334155]">
                    {etiquetaCodigo(condiciones.consecuenciaIncumplimiento)}
                  </strong>
                  .
                </p>
              </section>
            )}

            <section className="space-y-2.5 rounded-xl border border-[#E2E8F0] bg-white p-4">
              <p className="text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                Historial de fechas
              </p>
              <ul className="space-y-2.5 text-xs">
                {fechaEmision && (
                  <li className="flex items-start gap-2.5">
                    <Flag className="mt-0.5 h-4 w-4 shrink-0 text-[#EA580C]" />
                    <div>
                      <p className="font-semibold text-[#0F172A]">Oferta emitida</p>
                      <p className="text-[11px] text-[#64748B]">
                        {formatearFechaHora(fechaEmision)}
                      </p>
                    </div>
                  </li>
                )}
                {fechaVencimiento && (
                  <li className="flex items-start gap-2.5">
                    <CalendarClock className="mt-0.5 h-4 w-4 shrink-0 text-[#B45309]" />
                    <div>
                      <p className="font-semibold text-[#0F172A]">Fecha límite de respuesta</p>
                      <p className="text-[11px] text-[#64748B]">
                        {formatearFechaHora(fechaVencimiento)}
                      </p>
                    </div>
                  </li>
                )}
                {fechaRespuesta && (
                  <li className="flex items-start gap-2.5">
                    <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
                    <div>
                      <p className="font-semibold text-[#0F172A]">
                        {estado === "ACEPTADA"
                          ? "Oferta aceptada"
                          : estado === "RECHAZADA_POR_POSTULANTE"
                            ? "Oferta rechazada por el postulante"
                            : estado === "ANULADA_POR_COORDINACION"
                              ? "Oferta anulada por coordinación"
                              : "Fecha de respuesta"}
                      </p>
                      <p className="text-[11px] text-[#64748B]">
                        {formatearFechaHora(fechaRespuesta)}
                      </p>
                    </div>
                  </li>
                )}
              </ul>

              {motivoCierre && (
                <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs text-[#991B1B]">
                  <span className="font-semibold">Motivo: </span>
                  {textoVisibleBeca(motivoCierre)}
                </div>
              )}
            </section>
          </>
        )}
      </div>
    </Drawer>
  );
}
