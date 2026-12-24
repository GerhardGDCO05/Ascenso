"use client";

import { useEffect, useMemo, useState } from "react";
import { AlertTriangle, CheckCircle2, FileCheck2 } from "lucide-react";
import { formatearFechaCortaCaracas } from "@/components/convocatorias/fechas-caracas";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  obtenerConvocatoriaPorId,
  publicarConvocatoria,
} from "@/lib/api/ms-prg/convocatorias.service";
import type { ConvocatoriaDetalleDto } from "@/lib/api/ms-prg/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

export interface PublicarConvocatoriaModalProps {
  convocatoriaId: string | null;
  nombrePrograma: string;
  nombrePeriodo: string;
  onClose: () => void;
  onAbrirDocumentos: () => void;
  onPublicada: (convocatoria: ConvocatoriaDetalleDto) => void;
}

function renderBadgeEstadoVivo(estado: string) {
  switch (estado.toUpperCase()) {
    case "BORRADOR":
      return <Badge variant="warning">Borrador</Badge>;
    case "PUBLICADA":
      return <Badge variant="success">Publicada</Badge>;
    case "CERRADA":
      return <Badge variant="neutral">Cerrada</Badge>;
    case "CANCELADA":
      return <Badge variant="danger">Cancelada</Badge>;
    default:
      return <Badge variant="neutral">{estado}</Badge>;
  }
}

export function PublicarConvocatoriaModal({
  convocatoriaId,
  nombrePrograma,
  nombrePeriodo,
  onClose,
  onAbrirDocumentos,
  onPublicada,
}: PublicarConvocatoriaModalProps) {
  const [detalle, setDetalle] = useState<ConvocatoriaDetalleDto | null>(null);
  const [cargando, setCargando] = useState(false);
  const [errorCarga, setErrorCarga] = useState<unknown>(null);
  const [errorPublicar, setErrorPublicar] = useState<unknown>(null);
  const [confirmado, setConfirmado] = useState(false);
  const [publicando, setPublicando] = useState(false);

  useEffect(() => {
    if (!convocatoriaId) {
      setDetalle(null);
      setConfirmado(false);
      setErrorCarga(null);
      setErrorPublicar(null);
      return;
    }

    let activo = true;
    setCargando(true);
    setConfirmado(false);
    setErrorCarga(null);
    setErrorPublicar(null);

    void (async () => {
      try {
        const dto = await obtenerConvocatoriaPorId(convocatoriaId);
        if (activo) setDetalle(dto);
      } catch (error) {
        if (activo) setErrorCarga(error);
      } finally {
        if (activo) setCargando(false);
      }
    })();

    return () => {
      activo = false;
    };
  }, [convocatoriaId]);

  const totalDocumentos = detalle?.documentosRequeridos.length ?? 0;
  const sinDocumentos = detalle !== null && totalDocumentos === 0;
  const noEsBorrador = detalle !== null && detalle.estado !== "BORRADOR";
  const fechaCierreVencida =
    detalle !== null && new Date(detalle.fechaCierre).getTime() <= Date.now();
  const bloqueadaParaPublicar = sinDocumentos || noEsBorrador || fechaCierreVencida;

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>();
    if (convocatoriaId && detalle) {
      mapa.set(convocatoriaId, detalle.nombre);
    }
    if (detalle && nombrePrograma) {
      mapa.set(detalle.programaBecaId, nombrePrograma);
    }
    if (detalle && nombrePeriodo) {
      mapa.set(detalle.periodoAcademicoId, nombrePeriodo);
    }
    return mapa;
  }, [convocatoriaId, detalle, nombrePrograma, nombrePeriodo]);

  async function manejarPublicar() {
    if (!detalle || bloqueadaParaPublicar || !confirmado) return;
    setPublicando(true);
    setErrorPublicar(null);
    try {
      const resultado = await publicarConvocatoria(detalle.id, {
        versionEsperada: detalle.version ?? null,
      });
      onPublicada(resultado);
    } catch (error) {
      setErrorPublicar(error);
    } finally {
      setPublicando(false);
    }
  }

  return (
    <Modal
      open={convocatoriaId !== null}
      onClose={publicando ? () => undefined : onClose}
      title="Publicar convocatoria oficialmente"
      subtitle="Verifica el resumen antes de abrir el ciclo a los postulantes."
      eyebrow="Confirmación de publicación"
      maxWidthClass="max-w-lg"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={publicando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="button"
            onClick={() => void manejarPublicar()}
            disabled={publicando || cargando || !detalle || bloqueadaParaPublicar || !confirmado}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-50"
          >
            {publicando ? "Publicando..." : "Confirmar publicación"}
          </button>
        </>
      }
    >
      {cargando ? (
        <div className="space-y-3">
          <Skeleton className="h-24 w-full" />
          <Skeleton className="h-16 w-full" />
        </div>
      ) : errorCarga !== null ? (
        <ProblemAlert
          error={humanizarErrorServidor(errorCarga, mapaNombresErrores)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorCarga(null)}
        />
      ) : detalle ? (
        <div className="space-y-4">
          <ProblemAlert
            error={humanizarErrorServidor(errorPublicar, mapaNombresErrores)}
            ocultarMetadatosTecnicos
            onDismiss={() => setErrorPublicar(null)}
          />

          <div className="space-y-2.5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-sm">
            <div className="flex items-start justify-between gap-2">
              <div>
                <p className="text-xs font-medium text-[#64748B]">{detalle.codigo}</p>
                <p className="font-semibold text-[#0F172A]">{detalle.nombre}</p>
              </div>
              {renderBadgeEstadoVivo(detalle.estado)}
            </div>

            <div className="grid grid-cols-2 gap-3 border-t border-[#E2E8F0] pt-3 text-xs">
              <div>
                <p className="text-[#64748B]">Programa de Beca</p>
                <p className="font-medium text-[#0F172A]">{nombrePrograma}</p>
              </div>
              <div>
                <p className="text-[#64748B]">Periodo Académico</p>
                <p className="font-medium text-[#0F172A]">{nombrePeriodo}</p>
              </div>
              <div>
                <p className="text-[#64748B]">Ventana de postulación</p>
                <p className="font-medium text-[#0F172A] tabular-nums">
                  {formatearFechaCortaCaracas(detalle.fechaApertura)} —{" "}
                  {formatearFechaCortaCaracas(detalle.fechaCierre)}
                </p>
              </div>
              <div>
                <p className="text-[#64748B]">Cupos asignados</p>
                <p className="font-medium text-[#0F172A] tabular-nums">
                  {detalle.cuposAsignados} {detalle.cuposAsignados === 1 ? "cupo" : "cupos"}
                </p>
              </div>
            </div>
          </div>

          {noEsBorrador ? (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#CBD5E1] bg-[#F8FAFC] p-4 text-xs text-[#334155]">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#64748B]" />
              <p>
                Esta convocatoria ya no está en estado <strong>Borrador</strong>. No puede volver a
                publicarse.
              </p>
            </div>
          ) : fechaCierreVencida ? (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-4 text-xs text-[#991B1B]">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
              <p>
                La fecha de cierre de postulación ya venció. Edita el cronograma de la convocatoria
                antes de publicarla.
              </p>
            </div>
          ) : sinDocumentos ? (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-xs text-[#92400E]">
              <AlertTriangle className="mt-0.5 h-4 w-4 shrink-0 text-[#D97706]" />
              <div className="space-y-2">
                <p className="font-semibold">Faltan documentos requeridos</p>
                <p>
                  No es posible publicar una convocatoria sin al menos un documento requerido
                  configurado.
                </p>
                <button
                  type="button"
                  onClick={() => {
                    onClose();
                    onAbrirDocumentos();
                  }}
                  className="inline-flex items-center rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 font-semibold text-[#92400E] hover:bg-[#FFFBEB]"
                >
                  Configurar documentos ahora
                </button>
              </div>
            </div>
          ) : (
            <>
              <div className="flex items-center gap-2.5 rounded-xl border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-xs text-[#166534]">
                <FileCheck2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
                <span>
                  <strong>{totalDocumentos}</strong>{" "}
                  {totalDocumentos === 1
                    ? "documento requerido configurado"
                    : "documentos requeridos configurados"}{" "}
                  y listos para el ciclo.
                </span>
              </div>

              <label className="flex cursor-pointer items-start gap-2.5 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-3.5 text-xs text-[#9A3412]">
                <input
                  type="checkbox"
                  checked={confirmado}
                  onChange={(e) => setConfirmado(e.target.checked)}
                  disabled={publicando}
                  className="mt-0.5 h-4 w-4 shrink-0 rounded border-[#FDBA74] accent-[#F97316]"
                />
                <span>
                  Confirmo que deseo publicar esta convocatoria. Una vez en estado{" "}
                  <strong>Publicada</strong>, quedará visible para los postulantes y sus fechas,
                  criterios de elegibilidad y documentos requeridos serán de solo lectura.
                </span>
              </label>

              {confirmado && (
                <div className="flex items-center gap-1.5 text-xs text-[#166534]">
                  <CheckCircle2 className="h-3.5 w-3.5" />
                  <span>Lista para publicación oficial.</span>
                </div>
              )}
            </>
          )}
        </div>
      ) : null}
    </Modal>
  );
}
