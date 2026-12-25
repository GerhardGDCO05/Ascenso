"use client";

import { useCallback, useEffect, useRef, useState, type FormEvent } from "react";
import {
  AlertTriangle,
  Calculator,
  CheckCircle2,
  ClipboardCheck,
  Eye,
  Filter,
  RefreshCw,
  ShieldCheck,
} from "lucide-react";
import { PermissionGate } from "@/components/auth/permission-gate";
import {
  badgeEstadoRanking,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { SelectorPostulacion } from "@/components/evaluacion/selector-postulacion";
import { DetalleConsolidacionDrawer } from "@/components/ranking/detalle-consolidacion-drawer";
import {
  formatearFechaHoraCaracas,
  formatearPuntaje,
  humanizarErrorRanking,
  resolverEtiquetaPostulacion,
} from "@/components/ranking/ranking-utils";
import { RevisarDiscrepanciaModal } from "@/components/ranking/revisar-discrepancia-modal";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  consolidarPostulacion,
  listarResultadosConsolidadosConvocatoria,
} from "@/lib/api/ms-pos/consolidacion-ranking.service";
import type { ResultadoConsolidadoDto } from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";

const TAMANO_PAGINA = 10;

type FiltroBooleano = "" | "true" | "false";

function convertirFiltroBooleano(valor: FiltroBooleano): boolean | undefined {
  if (valor === "true") return true;
  if (valor === "false") return false;
  return undefined;
}

export interface ConsolidacionTabProps {
  convocatoriaId: string;
  codigosPostulacion: ReadonlyMap<string, string>;
  resolverNombreActor: (id?: string | null) => string | null;
  onNotificarExito: (mensaje: string) => void;
  versionRefrescoExterno?: number;
}

export function ConsolidacionTab({
  convocatoriaId,
  codigosPostulacion,
  resolverNombreActor,
  onNotificarExito,
  versionRefrescoExterno = 0,
}: ConsolidacionTabProps) {
  const [filtroAlerta, setFiltroAlerta] = useState<FiltroBooleano>("");
  const [filtroRevisada, setFiltroRevisada] = useState<FiltroBooleano>("");
  const [pagina, setPagina] = useState(1);

  const [resultados, setResultados] = useState<ResultadoConsolidadoDto[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [cargando, setCargando] = useState(false);
  const [errorListado, setErrorListado] = useState<unknown>(null);

  const [modalConsolidarAbierto, setModalConsolidarAbierto] = useState(false);
  const [postulacionAConsolidarId, setPostulacionAConsolidarId] = useState("");
  const [codigoPostulacionAConsolidar, setCodigoPostulacionAConsolidar] = useState("");
  const [errorConsolidarCliente, setErrorConsolidarCliente] = useState<string | null>(null);
  const [errorConsolidarServidor, setErrorConsolidarServidor] = useState<unknown>(null);
  const [consolidando, setConsolidando] = useState(false);

  const [detallePostulacionId, setDetallePostulacionId] = useState<string | null>(null);
  const [versionDetalle, setVersionDetalle] = useState(0);
  const [resultadoARevisar, setResultadoARevisar] = useState<ResultadoConsolidadoDto | null>(null);

  const solicitudRef = useRef(0);
  const abortListadoRef = useRef<AbortController | null>(null);

  useEffect(() => {
    setPagina(1);
    setDetallePostulacionId(null);
    setResultadoARevisar(null);
  }, [convocatoriaId]);

  const cargarResultados = useCallback(async () => {
    if (!esGuidValido(convocatoriaId)) {
      setResultados([]);
      setTotalRegistros(0);
      setErrorListado(null);
      return;
    }

    abortListadoRef.current?.abort();
    const controller = new AbortController();
    abortListadoRef.current = controller;
    const solicitudId = ++solicitudRef.current;

    setCargando(true);
    setErrorListado(null);

    try {
      const respuesta = await listarResultadosConsolidadosConvocatoria(
        convocatoriaId,
        {
          alertaDiscrepancia: convertirFiltroBooleano(filtroAlerta),
          discrepanciaRevisada:
            filtroAlerta === "false" ? undefined : convertirFiltroBooleano(filtroRevisada),
          pagina,
          tamano: TAMANO_PAGINA,
        },
        controller.signal,
      );

      if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
        return;
      }

      setResultados(respuesta.items);
      setTotalRegistros(respuesta.total);
    } catch (err) {
      if (controller.signal.aborted || solicitudRef.current !== solicitudId) {
        return;
      }
      setErrorListado(err);
    } finally {
      if (!controller.signal.aborted && solicitudRef.current === solicitudId) {
        setCargando(false);
      }
    }
  }, [convocatoriaId, filtroAlerta, filtroRevisada, pagina]);

  useEffect(() => {
    void cargarResultados();
    return () => {
      abortListadoRef.current?.abort();
    };
  }, [cargarResultados, versionRefrescoExterno]);

  function abrirModalConsolidar() {
    setPostulacionAConsolidarId("");
    setCodigoPostulacionAConsolidar("");
    setErrorConsolidarCliente(null);
    setErrorConsolidarServidor(null);
    setModalConsolidarAbierto(true);
  }

  function cerrarModalConsolidar() {
    if (consolidando) return;
    setModalConsolidarAbierto(false);
  }

  async function manejarConsolidar(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const idLimpio = postulacionAConsolidarId.trim();

    if (!idLimpio) {
      setErrorConsolidarCliente("Selecciona la postulación que deseas consolidar o recalcular.");
      setErrorConsolidarServidor(null);
      return;
    }

    if (!esGuidValido(idLimpio)) {
      setErrorConsolidarCliente("La referencia de postulación ingresada no tiene un formato válido.");
      setErrorConsolidarServidor(null);
      return;
    }

    setErrorConsolidarCliente(null);
    setErrorConsolidarServidor(null);
    setConsolidando(true);

    try {
      const consolidado = await consolidarPostulacion(idLimpio);
      const etiqueta =
        codigoPostulacionAConsolidar.trim() ||
        resolverEtiquetaPostulacion(consolidado.postulacionId, codigosPostulacion);

      setModalConsolidarAbierto(false);
      onNotificarExito(
        `Resultado consolidado actualizado para ${etiqueta} (${formatearPuntaje(consolidado.puntajeConsolidado)} pts).`,
      );
      void cargarResultados();
      if (detallePostulacionId === consolidado.postulacionId) {
        setVersionDetalle((prev) => prev + 1);
      }
    } catch (err) {
      setErrorConsolidarServidor(err);
    } finally {
      setConsolidando(false);
    }
  }

  function manejarDiscrepanciaRevisada(actualizado: ResultadoConsolidadoDto) {
    const etiqueta = resolverEtiquetaPostulacion(actualizado.postulacionId, codigosPostulacion);
    onNotificarExito(`Revisión de discrepancia registrada correctamente para ${etiqueta}.`);
    setResultados((prev) =>
      prev.map((item) => (item.id === actualizado.id ? actualizado : item)),
    );
    if (detallePostulacionId === actualizado.postulacionId) {
      setVersionDetalle((prev) => prev + 1);
    }
    void cargarResultados();
  }

  const hayErrorSinResultados = Boolean(errorListado) && resultados.length === 0;
  const sinAlertaSeleccionada = filtroAlerta === "false";

  return (
    <div className="space-y-5">
      <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
        <div className="flex flex-col gap-4 lg:flex-row lg:items-end lg:justify-between">
          <div className="grid flex-1 grid-cols-1 gap-3 sm:grid-cols-2 lg:max-w-xl">
            <div>
              <label
                htmlFor="filtro-alerta-discrepancia"
                className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]"
              >
                <Filter className="h-3.5 w-3.5 text-[#64748B]" />
                Alerta de discrepancia
              </label>
              <select
                id="filtro-alerta-discrepancia"
                value={filtroAlerta}
                onChange={(event) => {
                  const nuevoValor = event.target.value as FiltroBooleano;
                  setFiltroAlerta(nuevoValor);
                  if (nuevoValor === "false") {
                    setFiltroRevisada("");
                  }
                  setPagina(1);
                }}
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
              >
                <option value="">Todas las postulaciones</option>
                <option value="true">Con alerta de discrepancia</option>
                <option value="false">Sin alerta de discrepancia</option>
              </select>
            </div>

            <div>
              <label
                htmlFor="filtro-discrepancia-revisada"
                className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
              >
                Estado de revisión
              </label>
              <select
                id="filtro-discrepancia-revisada"
                value={sinAlertaSeleccionada ? "" : filtroRevisada}
                disabled={sinAlertaSeleccionada}
                title={
                  sinAlertaSeleccionada
                    ? "No aplica cuando se filtran postulaciones sin alerta de discrepancia"
                    : undefined
                }
                onChange={(event) => {
                  setFiltroRevisada(event.target.value as FiltroBooleano);
                  setPagina(1);
                }}
                className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F1F5F9] disabled:text-[#94A3B8]"
              >
                <option value="">Todos los estados</option>
                <option value="false">Pendientes de revisión</option>
                <option value="true">Discrepancias revisadas</option>
              </select>
            </div>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <button
              type="button"
              onClick={() => void cargarResultados()}
              disabled={cargando}
              className="inline-flex items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              <RefreshCw
                className={`h-3.5 w-3.5 text-[#F97316] ${cargando ? "animate-spin" : ""}`}
              />
              Actualizar
            </button>

            <PermissionGate permission="evaluaciones:consolidar">
              <button
                type="button"
                onClick={abrirModalConsolidar}
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
              >
                <Calculator className="h-3.5 w-3.5" />
                Consolidar / Recalcular postulación
              </button>
            </PermissionGate>
          </div>
        </div>
      </section>

      {errorListado ? (
        <ProblemAlert error={humanizarErrorRanking(errorListado, codigosPostulacion)} />
      ) : null}

      {!hayErrorSinResultados && (
        <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          {cargando ? (
            <div className="space-y-3 p-5">
              <Skeleton className="h-10 w-full rounded-lg" />
              <Skeleton className="h-12 w-full rounded-lg" />
              <Skeleton className="h-12 w-full rounded-lg" />
              <Skeleton className="h-12 w-full rounded-lg" />
            </div>
          ) : resultados.length === 0 ? (
            <div className="p-6">
              <EmptyState
                icon={<ClipboardCheck className="h-5 w-5" />}
                title="Sin resultados consolidados para mostrar"
                description={
                  filtroAlerta || filtroRevisada
                    ? "No hay postulaciones consolidadas que coincidan con los filtros seleccionados."
                    : "Esta convocatoria todavía no cuenta con resultados consolidados registrados."
                }
              />
            </div>
          ) : (
            <>
              <div className="overflow-x-auto">
                <table className="w-full min-w-[780px] border-collapse text-left text-xs">
                  <thead>
                    <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                      <th className="px-4 py-3">Postulación</th>
                      <th className="px-4 py-3">Puntaje consolidado</th>
                      <th className="px-4 py-3">Evaluaciones</th>
                      <th className="px-4 py-3">Discrepancia</th>
                      <th className="px-4 py-3">Estado del ranking</th>
                      <th className="px-4 py-3 text-right">Acciones</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#F1F5F9]">
                    {resultados.map((item) => {
                      const etiquetaPostulacion = resolverEtiquetaPostulacion(
                        item.postulacionId,
                        codigosPostulacion,
                      );
                      const estadoRankingMeta = badgeEstadoRanking(item.estadoConfirmacionRanking);
                      const requiereRevisionDiscrepancia =
                        item.alertaDiscrepancia &&
                        !item.discrepanciaRevisada &&
                        item.estadoConfirmacionRanking === "PROVISIONAL";

                      return (
                        <tr key={item.id} className="transition-colors hover:bg-[#F8FAFC]/80">
                          <td className="px-4 py-3.5 align-top">
                            <div className="font-mono text-xs font-semibold text-[#0F172A]">
                              {etiquetaPostulacion}
                            </div>
                            <div className="mt-0.5 text-[11px] text-[#64748B]">
                              Consolidado el {formatearFechaHoraCaracas(item.fechaConsolidacion)}
                            </div>
                          </td>

                          <td className="px-4 py-3.5 align-top">
                            <span className="font-display text-sm font-bold text-[#0F172A] tabular-nums">
                              {formatearPuntaje(item.puntajeConsolidado)}
                            </span>
                            <span className="ml-1 text-[11px] text-[#64748B]">pts</span>
                          </td>

                          <td className="px-4 py-3.5 align-top">
                            <div className="font-semibold text-[#0F172A] tabular-nums">
                              {item.cantidadEvaluacionesValidas}{" "}
                              <span className="font-normal text-[#64748B]">
                                {item.cantidadEvaluacionesValidas === 1
                                  ? "definitiva"
                                  : "definitivas"}
                              </span>
                            </div>
                            {item.excepcionEvaluadorUnico && (
                              <div className="mt-1">
                                <Badge variant="info">
                                  <ShieldCheck className="h-3 w-3" />
                                  Excepción de evaluador único
                                </Badge>
                              </div>
                            )}
                          </td>

                          <td className="px-4 py-3.5 align-top">
                            {item.alertaDiscrepancia ? (
                              <div className="space-y-1">
                                {item.discrepanciaRevisada ? (
                                  <Badge variant="success" dot>
                                    Discrepancia revisada
                                  </Badge>
                                ) : (
                                  <Badge variant="warning" dot>
                                    Discrepancia pendiente
                                  </Badge>
                                )}
                                <div className="text-[11px] text-[#64748B] tabular-nums">
                                  Diferencia {formatearPuntaje(item.diferenciaEntreEvaluadores)} pts
                                  (umbral {formatearPuntaje(item.umbralDiscrepanciaAplicado)})
                                </div>
                              </div>
                            ) : (
                              <div className="space-y-1">
                                <Badge variant="neutral">Sin alerta</Badge>
                                <div className="text-[11px] text-[#64748B] tabular-nums">
                                  Diferencia {formatearPuntaje(item.diferenciaEntreEvaluadores)} pts
                                </div>
                              </div>
                            )}
                          </td>

                          <td className="px-4 py-3.5 align-top">
                            <Badge variant={estadoRankingMeta.variant} dot>
                              {estadoRankingMeta.label}
                            </Badge>
                          </td>

                          <td className="px-4 py-3.5 text-right align-top">
                            <div className="inline-flex flex-wrap items-center justify-end gap-1.5">
                              <button
                                type="button"
                                onClick={() => setDetallePostulacionId(item.postulacionId)}
                                className="inline-flex items-center gap-1 rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-[11px] font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                              >
                                <Eye className="h-3.5 w-3.5 text-[#475569]" />
                                Ver detalle
                              </button>

                              {requiereRevisionDiscrepancia && (
                                <PermissionGate permission="evaluaciones:consolidar">
                                  <button
                                    type="button"
                                    onClick={() => setResultadoARevisar(item)}
                                    className="inline-flex items-center gap-1 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-2.5 py-1.5 text-[11px] font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                                  >
                                    <AlertTriangle className="h-3.5 w-3.5" />
                                    Revisar discrepancia
                                  </button>
                                </PermissionGate>
                              )}
                            </div>
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>

              <Pagination
                pagina={pagina}
                tamanoPagina={TAMANO_PAGINA}
                totalRegistros={totalRegistros}
                onChangePagina={setPagina}
                etiquetaEntidad="resultados consolidados"
              />
            </>
          )}
        </section>
      )}

      <PermissionGate permission="evaluaciones:consolidar">
        <Modal
          open={modalConsolidarAbierto}
          onClose={cerrarModalConsolidar}
          eyebrow={EYEBROW_EVALUACION_COMITE}
          title="Consolidar o recalcular postulación"
          subtitle="Selecciona una postulación en evaluación de la convocatoria actual para calcular o actualizar su puntaje consolidado."
          maxWidthClass="max-w-lg"
          footer={
            <>
              <button
                type="button"
                onClick={cerrarModalConsolidar}
                disabled={consolidando}
                className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-50"
              >
                Cancelar
              </button>
              <button
                type="submit"
                form="form-consolidar-postulacion"
                disabled={consolidando}
                className="inline-flex items-center gap-1.5 rounded-lg bg-[#F97316] px-4 py-2 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
              >
                <CheckCircle2 className="h-3.5 w-3.5" />
                {consolidando ? "Consolidando..." : "Ejecutar consolidación"}
              </button>
            </>
          }
        >
          <form
            id="form-consolidar-postulacion"
            onSubmit={manejarConsolidar}
            className="space-y-4"
          >
            <div className="rounded-xl border border-[#DBEAFE] bg-[#EFF6FF] p-3.5 text-xs leading-relaxed text-[#1E40AF]">
              La consolidación promedia las evaluaciones definitivas vigentes de la postulación,
              verifica alertas de discrepancia y contempla la Excepción de Evaluador Único si está
              autorizada.
            </div>

            {errorConsolidarServidor ? (
              <ProblemAlert
                error={humanizarErrorRanking(errorConsolidarServidor, codigosPostulacion)}
              />
            ) : null}

            <SelectorPostulacion
              valorId={postulacionAConsolidarId}
              convocatoriaId={convocatoriaId}
              estado="EN_EVALUACION"
              obligatorio
              deshabilitado={consolidando}
              etiqueta="Postulación en evaluación"
              placeholder="Busca por código de postulación..."
              onCambiar={(id, postulacion) => {
                setPostulacionAConsolidarId(id);
                setCodigoPostulacionAConsolidar(postulacion?.codigoPostulacion ?? "");
                if (errorConsolidarCliente) setErrorConsolidarCliente(null);
              }}
            />

            {errorConsolidarCliente && (
              <p className="text-xs font-medium text-[#DC2626]">{errorConsolidarCliente}</p>
            )}
          </form>
        </Modal>
      </PermissionGate>

      <DetalleConsolidacionDrawer
        open={Boolean(detallePostulacionId)}
        postulacionId={detallePostulacionId}
        onClose={() => {
          if (resultadoARevisar !== null) {
            return;
          }
          setDetallePostulacionId(null);
        }}
        codigosPostulacion={codigosPostulacion}
        resolverNombreActor={resolverNombreActor}
        onSolicitarRevisarDiscrepancia={(res) => setResultadoARevisar(res)}
        versionRefresco={versionDetalle}
      />

      <PermissionGate permission="evaluaciones:consolidar">
        <RevisarDiscrepanciaModal
          open={Boolean(resultadoARevisar)}
          resultado={resultadoARevisar}
          codigosPostulacion={codigosPostulacion}
          onClose={() => setResultadoARevisar(null)}
          onRevisada={manejarDiscrepanciaRevisada}
        />
      </PermissionGate>
    </div>
  );
}
