"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { AlertTriangle, Scale, ShieldAlert } from "lucide-react";
import {
  badgeTipoCasoLimite,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import {
  formatearMonedaUsd,
  formatearPuntaje,
  humanizarErrorRanking,
  LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE,
  LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE,
  resolverEtiquetaPostulacion,
  validarJustificacionCasoLimite,
} from "@/components/ranking/ranking-utils";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  obtenerRankingConvocatoria,
  resolverCasoLimiteRanking,
} from "@/lib/api/ms-pos/consolidacion-ranking.service";
import type { ElementoRankingDto, RankingConvocatoriaDto } from "@/lib/api/ms-pos/types";

export interface ResolverCasoLimiteModalProps {
  open: boolean;
  convocatoriaId: string;
  ranking: RankingConvocatoriaDto | null;
  codigosPostulacion: ReadonlyMap<string, string>;
  onClose: () => void;
  onResuelto: (rankingActualizado: RankingConvocatoriaDto) => void;
}

export function ResolverCasoLimiteModal({
  open,
  convocatoriaId,
  ranking,
  codigosPostulacion,
  onClose,
  onResuelto,
}: ResolverCasoLimiteModalProps) {
  const [seleccionadasIds, setSeleccionadasIds] = useState<string[]>([]);
  const [justificacion, setJustificacion] = useState("");
  const [elementosRespaldo, setElementosRespaldo] = useState<ElementoRankingDto[]>([]);
  const [cargandoRespaldo, setCargandoRespaldo] = useState(false);
  const [errorCliente, setErrorCliente] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [enviando, setEnviando] = useState(false);

  const postulacionesAfectadas = useMemo(
    () => ranking?.postulacionesEnCasoLimiteActivo ?? [],
    [ranking?.postulacionesEnCasoLimiteActivo],
  );

  const elementosPaginaActual = useMemo(
    () => ranking?.elementos.items ?? [],
    [ranking?.elementos.items],
  );

  useEffect(() => {
    if (open) {
      setSeleccionadasIds([]);
      setJustificacion("");
      setErrorCliente(null);
      setErrorServidor(null);
    }
  }, [open, convocatoriaId]);

  // Carga puntual de respaldo solo si alguna postulación del caso límite está en otra página.
  useEffect(() => {
    if (!open || !convocatoriaId || postulacionesAfectadas.length === 0) {
      setElementosRespaldo([]);
      setCargandoRespaldo(false);
      return;
    }

    const presentesEnPagina = new Set(
      elementosPaginaActual.map((item) => item.postulacionId.trim().toLowerCase()),
    );
    const hayFaltantes = postulacionesAfectadas.some(
      (id) => !presentesEnPagina.has(id.trim().toLowerCase()),
    );

    if (!hayFaltantes) {
      setElementosRespaldo([]);
      setCargandoRespaldo(false);
      return;
    }

    const controller = new AbortController();
    setCargandoRespaldo(true);

    obtenerRankingConvocatoria(convocatoriaId, { pagina: 1, tamano: 100 }, controller.signal)
      .then((completo) => {
        if (!controller.signal.aborted) {
          setElementosRespaldo(completo.elementos.items);
        }
      })
      .catch(() => {
        if (!controller.signal.aborted) {
          setElementosRespaldo([]);
        }
      })
      .finally(() => {
        if (!controller.signal.aborted) {
          setCargandoRespaldo(false);
        }
      });

    return () => {
      controller.abort();
    };
  }, [open, convocatoriaId, postulacionesAfectadas, elementosPaginaActual]);

  const mapaElementos = useMemo(() => {
    const mapa = new Map<string, ElementoRankingDto>();
    for (const item of elementosRespaldo) {
      mapa.set(item.postulacionId.trim().toLowerCase(), item);
    }
    for (const item of elementosPaginaActual) {
      mapa.set(item.postulacionId.trim().toLowerCase(), item);
    }
    return mapa;
  }, [elementosPaginaActual, elementosRespaldo]);

  const cuposDisponibles = ranking?.cuposDisponiblesEnCasoLimite ?? 0;
  const presupuestoDisponible = ranking?.presupuestoDisponibleEnCasoLimite ?? 0;
  const tipoCasoMeta = badgeTipoCasoLimite(ranking?.tipoCasoLimiteActivo);

  const montoSeleccionado = useMemo(() => {
    let suma = 0;
    for (const id of seleccionadasIds) {
      const elemento = mapaElementos.get(id.trim().toLowerCase());
      if (elemento) {
        suma += elemento.montoEstimadoBeca;
      }
    }
    return Math.round(suma * 100) / 100;
  }, [seleccionadasIds, mapaElementos]);

  const excedeCupos = cuposDisponibles > 0 && seleccionadasIds.length > cuposDisponibles;
  const excedePresupuesto = presupuestoDisponible > 0 && montoSeleccionado > presupuestoDisponible;
  const longitudLimpia = justificacion.trim().length;

  function alternarPostulacion(postulacionId: string) {
    setSeleccionadasIds((prev) =>
      prev.includes(postulacionId)
        ? prev.filter((item) => item !== postulacionId)
        : [...prev, postulacionId],
    );
    if (errorCliente) {
      setErrorCliente(null);
    }
  }

  function manejarCierre() {
    if (enviando) return;
    onClose();
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!ranking) return;

    if (seleccionadasIds.length === 0) {
      setErrorCliente("Selecciona al menos una postulación del grupo afectado por el caso límite.");
      setErrorServidor(null);
      return;
    }

    const errorJustificacion = validarJustificacionCasoLimite(justificacion);
    if (errorJustificacion) {
      setErrorCliente(errorJustificacion);
      setErrorServidor(null);
      return;
    }

    setErrorCliente(null);
    setErrorServidor(null);
    setEnviando(true);

    try {
      const actualizado = await resolverCasoLimiteRanking(convocatoriaId, {
        postulacionesSeleccionadasIds: seleccionadasIds,
        justificacion: justificacion.trim(),
      });
      onResuelto(actualizado);
      onClose();
    } catch (err) {
      setErrorServidor(err);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={manejarCierre}
      eyebrow={EYEBROW_EVALUACION_COMITE}
      title="Resolver caso límite o empate en corte"
      subtitle="Selecciona qué postulaciones ingresan dentro de cupo y documenta la justificación auditable."
      maxWidthClass="max-w-2xl"
      footer={
        <>
          <button
            type="button"
            onClick={manejarCierre}
            disabled={enviando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-resolver-caso-limite"
            disabled={enviando || postulacionesAfectadas.length === 0}
            className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Scale className="h-3.5 w-3.5" />
            {enviando ? "Registrando decisión..." : "Registrar resolución"}
          </button>
        </>
      }
    >
      <form id="form-resolver-caso-limite" onSubmit={manejarEnvio} className="space-y-4">
        {ranking && (
          <div className="rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-4 text-xs text-[#9A3412]">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <div className="flex items-center gap-2 font-semibold">
                <Scale className="h-4 w-4 shrink-0 text-[#EA580C]" />
                <span>Caso límite detectado en la línea de corte</span>
              </div>
              <Badge variant={tipoCasoMeta.variant}>{tipoCasoMeta.label}</Badge>
            </div>

            <div className="mt-3 grid grid-cols-1 gap-2 sm:grid-cols-3">
              <div className="rounded-lg border border-[#FED7AA] bg-white/90 px-3 py-2">
                <span className="text-[11px] text-[#64748B]">Cupos disponibles</span>
                <p className="mt-0.5 font-display text-base font-bold text-[#0F172A] tabular-nums">
                  {cuposDisponibles}
                </p>
              </div>
              <div className="rounded-lg border border-[#FED7AA] bg-white/90 px-3 py-2">
                <span className="text-[11px] text-[#64748B]">Presupuesto disponible</span>
                <p className="mt-0.5 font-display text-base font-bold text-[#0F172A] tabular-nums">
                  {formatearMonedaUsd(ranking.presupuestoDisponibleEnCasoLimite)}
                </p>
              </div>
              <div className="rounded-lg border border-[#FED7AA] bg-white/90 px-3 py-2">
                <span className="text-[11px] text-[#64748B]">Puntaje de empate</span>
                <p className="mt-0.5 font-display text-base font-bold text-[#0F172A] tabular-nums">
                  {ranking.puntajeEmpateEnLineaDeCorte !== null
                    ? `${formatearPuntaje(ranking.puntajeEmpateEnLineaDeCorte)} pts`
                    : "No aplica"}
                </p>
              </div>
            </div>
          </div>
        )}

        <div className="flex items-start gap-2 rounded-lg border border-[#DBEAFE] bg-[#EFF6FF] px-3.5 py-2.5 text-[11px] leading-relaxed text-[#1E40AF]">
          <ShieldAlert className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#2563EB]" />
          <span>
            La decisión registrada queda fijada para trazabilidad y no admite sobreescritura. Si
            presentas un conflicto de interés sobre alguna postulación del grupo, el sistema
            bloqueará el registro.
          </span>
        </div>

        {errorServidor ? (
          <ProblemAlert error={humanizarErrorRanking(errorServidor, codigosPostulacion)} />
        ) : null}

        <div className="space-y-2.5">
          <div className="flex flex-wrap items-center justify-between gap-2">
            <span className="text-xs font-semibold text-[#0F172A]">
              Postulaciones en el grupo afectado <span className="text-[#EF4444]">*</span>
            </span>
            <div className="flex flex-wrap items-center gap-3 text-[11px] tabular-nums">
              <span className={excedeCupos ? "font-semibold text-[#DC2626]" : "text-[#475569]"}>
                Seleccionadas: <strong>{seleccionadasIds.length}</strong> / {cuposDisponibles}
              </span>
              <span
                className={excedePresupuesto ? "font-semibold text-[#DC2626]" : "text-[#475569]"}
              >
                Monto: <strong>{formatearMonedaUsd(montoSeleccionado)}</strong> /{" "}
                {formatearMonedaUsd(presupuestoDisponible)}
              </span>
            </div>
          </div>

          {cargandoRespaldo ? (
            <div className="space-y-2">
              <Skeleton className="h-14 w-full rounded-lg" />
              <Skeleton className="h-14 w-full rounded-lg" />
            </div>
          ) : (
            <div className="divide-y divide-[#E2E8F0] rounded-xl border border-[#E2E8F0] bg-white">
              {postulacionesAfectadas.map((postulacionId) => {
                const elemento = mapaElementos.get(postulacionId.trim().toLowerCase());
                const marcada = seleccionadasIds.includes(postulacionId);
                const etiqueta = resolverEtiquetaPostulacion(postulacionId, codigosPostulacion);

                return (
                  <label
                    key={postulacionId}
                    className={`flex cursor-pointer items-center justify-between gap-3 px-4 py-3 text-xs transition-colors ${
                      marcada ? "bg-[#FFF7ED]" : "hover:bg-[#F8FAFC]"
                    }`}
                  >
                    <div className="flex items-center gap-3">
                      <input
                        type="checkbox"
                        checked={marcada}
                        disabled={enviando}
                        onChange={() => alternarPostulacion(postulacionId)}
                        className="h-4 w-4 rounded border-[#CBD5E1] accent-[#F97316]"
                      />
                      <div>
                        <div className="flex flex-wrap items-center gap-2">
                          <span className="font-mono font-semibold text-[#0F172A]">{etiqueta}</span>
                          {elemento && (
                            <span className="text-[11px] text-[#64748B]">
                              Posición #{elemento.posicionRanking}
                            </span>
                          )}
                          {elemento?.alertaDiscrepancia && !elemento.discrepanciaRevisada && (
                            <Badge variant="warning">Discrepancia pendiente</Badge>
                          )}
                        </div>
                        {elemento && (
                          <p className="mt-0.5 text-[11px] text-[#64748B] tabular-nums">
                            Puntaje consolidado: {formatearPuntaje(elemento.puntajeConsolidado)} pts
                          </p>
                        )}
                      </div>
                    </div>

                    <div className="text-right font-semibold text-[#0F172A] tabular-nums">
                      {elemento ? formatearMonedaUsd(elemento.montoEstimadoBeca) : "—"}
                    </div>
                  </label>
                );
              })}
            </div>
          )}

          {(excedeCupos || excedePresupuesto) && (
            <div className="flex items-start gap-2 rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3 py-2 text-[11px] text-[#92400E]">
              <AlertTriangle className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#D97706]" />
              <span>
                La selección actual supera{" "}
                {excedeCupos && excedePresupuesto
                  ? "los cupos y el presupuesto disponibles"
                  : excedeCupos
                    ? "los cupos disponibles"
                    : "el presupuesto disponible"}{" "}
                para este caso límite.
              </span>
            </div>
          )}
        </div>

        <div>
          <div className="mb-1.5 flex items-center justify-between">
            <label
              htmlFor="justificacion-caso-limite"
              className="text-xs font-semibold text-[#0F172A]"
            >
              Justificación de la resolución <span className="text-[#EF4444]">*</span>
            </label>
            <span
              className={`text-[11px] tabular-nums ${
                longitudLimpia > LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE ||
                (longitudLimpia > 0 && longitudLimpia < LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE)
                  ? "font-semibold text-[#DC2626]"
                  : "text-[#64748B]"
              }`}
            >
              {longitudLimpia} / {LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE}
            </span>
          </div>
          <textarea
            id="justificacion-caso-limite"
            rows={4}
            value={justificacion}
            disabled={enviando}
            onChange={(event) => {
              setJustificacion(event.target.value);
              if (errorCliente) setErrorCliente(null);
            }}
            placeholder="Describe el criterio institucional aplicado para desempatar o resolver el caso límite presupuestario..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
          />
          <p className="mt-1 text-[11px] text-[#64748B]">
            Obligatoria: entre {LONGITUD_MIN_JUSTIFICACION_CASO_LIMITE} y{" "}
            {LONGITUD_MAX_JUSTIFICACION_CASO_LIMITE} caracteres.
          </p>
          {errorCliente && <p className="mt-1.5 text-xs font-medium text-[#DC2626]">{errorCliente}</p>}
        </div>
      </form>
    </Modal>
  );
}
