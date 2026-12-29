"use client";

import { recordarBeca } from "@/lib/api/ms-becas/presentacion-beca";

import { enlaceCartaOferta } from "@/lib/api/ms-becas/ofertas.service";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import {
  ArrowRight,
  CheckCircle2,
  ClipboardList,
  ExternalLink,
  GraduationCap,
  Loader2,
  Search,
  XCircle,
} from "lucide-react";
import { useSession } from "next-auth/react";
import {
  CLASE_AREA_BECA,
  CLASE_BOTON_PELIGRO,
  CLASE_BOTON_PRIMARIO,
  CLASE_BOTON_SECUNDARIO,
  CLASE_CAMPO_BECA,
  CLASE_ETIQUETA_BECA,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import {
  esGuidValido,
  formatearFecha,
  formatearFechaHora,
  formatearMonedaUsd,
  truncarGuid,
} from "@/lib/api/ms-becas/formatters";
import { errorVisibleBeca, textoVisibleBeca } from "@/lib/api/ms-becas/http";
import {
  aceptarOferta,
  obtenerOferta,
  rechazarOferta,
} from "@/lib/api/ms-becas/ofertas.service";
import type { OfertaBecaDto } from "@/lib/api/ms-becas/types";
import { esPostulanteEnRoles } from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";

type AccionOfertaPropia = "aceptar" | "rechazar" | null;

export function MisOfertasView() {
  const { data: session } = useSession();
  const rolesFuncionales = useMemo(
    () => obtenerRolesFuncionales(session?.user?.roles ?? []),
    [session?.user?.roles],
  );
  const esPostulante = useMemo(
    () => esPostulanteEnRoles(rolesFuncionales),
    [rolesFuncionales],
  );

  const [ofertaIdInput, setOfertaIdInput] = useState("");
  const [oferta, setOferta] = useState<OfertaBecaDto | null>(null);
  const [buscando, setBuscando] = useState(false);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorConsulta, setErrorConsulta] = useState<unknown>(null);

  const [accionModal, setAccionModal] = useState<AccionOfertaPropia>(null);
  const [motivoRechazo, setMotivoRechazo] = useState("");
  const [procesando, setProcesando] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [becaActivadaId, setBecaActivadaId] = useState<string | null>(null);

  const cargarOferta = useCallback(async (id: string) => {
    const limpio = id.trim();
    if (!esGuidValido(limpio)) {
      setErrorValidacion("Ingresa un identificador de oferta válido (UUID).");
      return;
    }

    setBuscando(true);
    setErrorValidacion(null);
    setErrorConsulta(null);
    try {
      const data = await obtenerOferta(limpio);
      setOferta(data);
      setOfertaIdInput(data.ofertaId);
    } catch (err) {
      setOferta(null);
      setErrorConsulta(errorVisibleBeca(err));
    } finally {
      setBuscando(false);
    }
  }, []);

  useEffect(() => {
    if (typeof window === "undefined") return;
    const param = new URLSearchParams(window.location.search).get("ofertaId")?.trim();
    if (param && esGuidValido(param)) {
      setOfertaIdInput(param);
      void cargarOferta(param);
    }
  }, [cargarOferta]);

  async function manejarRespuesta(event: FormEvent) {
    event.preventDefault();
    if (!oferta || !accionModal) return;

    setErrorAccion(null);
    setProcesando(true);
    try {
      if (accionModal === "aceptar") {
        const res = await aceptarOferta(oferta.ofertaId);
        setBecaActivadaId(res.becaId);
        setMensajeExito(
          "Oferta aceptada correctamente. Tu beca ya está disponible en Mis Becas.",
        );
      } else {
        const motivo = motivoRechazo.trim();
        if (motivo.length > 1000) {
          throw new Error("El motivo del rechazo no puede superar 1000 caracteres.");
        }
        await rechazarOferta(oferta.ofertaId, { motivo: motivo || null });
        setMensajeExito("Oferta rechazada correctamente.");
      }

      setAccionModal(null);
      setMotivoRechazo("");
      await cargarOferta(oferta.ofertaId);
    } catch (err) {
      setErrorAccion(errorVisibleBeca(err));
    } finally {
      setProcesando(false);
    }
  }

  const puedeResponder =
    Boolean(oferta) && esPostulante && oferta?.estado === "PENDIENTE_RESPUESTA";

  return (
    <div className="mx-auto max-w-[1140px] space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mis Ofertas
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            Consulta las ofertas de beca emitidas a tu favor, revisa sus condiciones y responde
            dentro del plazo establecido.
          </p>
        </div>

        <Link
          href="/mis-becas"
          className="inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC]"
        >
          <GraduationCap className="h-4 w-4 text-[#F97316]" />
          <span>Ir a Mis Becas</span>
        </Link>
      </div>

      {mensajeExito && (
        <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <span className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            <span>{mensajeExito}</span>
          </span>
          {becaActivadaId && (
            <Link
              href="/mis-becas"
              onClick={() => recordarBeca(becaActivadaId!)}
              className="inline-flex items-center gap-1 text-xs font-bold text-[#166534] underline"
            >
              <span>Ver mi beca</span>
              <ArrowRight className="h-3.5 w-3.5" />
            </Link>
          )}
        </div>
      )}

      <form
        onSubmit={(event) => {
          event.preventDefault();
          void cargarOferta(ofertaIdInput);
        }}
        className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-[0_1px_3px_rgba(15,23,42,0.03)]"
      >
        <div className="flex flex-col gap-2 sm:flex-row sm:items-end">
          <div className="flex-1">
            <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-oferta-id">
              Identificador de la oferta (UUID)
            </label>
            <div className="relative mt-1">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
              <input
                id="mi-oferta-id"
                type="text"
                value={ofertaIdInput}
                onChange={(e) => {
                  setOfertaIdInput(e.target.value);
                  setErrorValidacion(null);
                }}
                placeholder="Ingresa el UUID de la oferta recibida en tu notificación"
                className={`${CLASE_CAMPO_BECA} mt-0 pl-9 font-mono`}
              />
            </div>
            {errorValidacion && (
              <p className="mt-1 text-xs font-medium text-[#DC2626]">{errorValidacion}</p>
            )}
          </div>
          <button type="submit" disabled={buscando} className={CLASE_BOTON_PRIMARIO}>
            {buscando && <Loader2 className="h-4 w-4 animate-spin" />}
            <span>Consultar oferta</span>
          </button>
        </div>
      </form>

      {Boolean(errorConsulta) && (
        <ProblemAlert
          error={errorConsulta}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorConsulta(null)}
        />
      )}

      {!oferta && !buscando ? (
        <EmptyState
          icon={<ClipboardList className="h-5 w-5" />}
          title="Sin oferta seleccionada"
          description="Cuando recibas una oferta de beca, ingresa el identificador enviado en tu correo o abre el enlace directo para revisar sus condiciones y responder."
          action={
            <Link
              href="/mis-postulaciones"
              className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-xs font-semibold text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              <span>Ver mis postulaciones</span>
              <ArrowRight className="h-3.5 w-3.5" />
            </Link>
          }
        />
      ) : null}

      {oferta && !buscando && (
        <article className="space-y-5 rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
          <div className="flex flex-wrap items-start justify-between gap-3">
            <div>
              <div className="flex flex-wrap items-center gap-2">
                <h2 className="text-lg font-bold text-[#0F172A]">
                  {oferta.nombrePrograma ?? `Oferta ${truncarGuid(oferta.ofertaId)}`}
                </h2>
                <Badge variant={varianteEstado(oferta.estado)} dot>
                  {etiquetaCodigo(oferta.estado)}
                </Badge>
              </div>
              <p className="mt-1 text-xs text-[#64748B]">
                Emitida el {formatearFechaHora(oferta.fechaEmision)} · Vence el{" "}
                {formatearFecha(oferta.fechaVencimientoAceptacion)}
              </p>
            </div>

            {oferta.urlCartaPdf && (
              <a
                href={enlaceCartaOferta(oferta.urlCartaPdf)}
                target="_blank"
                rel="noopener noreferrer"
                className="inline-flex items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3 py-2 text-xs font-semibold text-[#EA580C] hover:bg-[#FFEDD5]"
              >
                <ExternalLink className="h-3.5 w-3.5" />
                <span>Ver carta de oferta (PDF)</span>
              </a>
            )}
          </div>

          <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
            <DatoResumenBeca label="Monto por período">
              {formatearMonedaUsd(oferta.montoOfertaPorPeriodo)}
            </DatoResumenBeca>
            <DatoResumenBeca label="Monto total estimado">
              {formatearMonedaUsd(oferta.montoTotalEstimadoDuracion)}
            </DatoResumenBeca>
            <DatoResumenBeca label="Duración">
              {oferta.duracionPeriodos} períodos
            </DatoResumenBeca>
            <DatoResumenBeca label="Fecha de respuesta">
              {formatearFechaHora(oferta.fechaRespuesta)}
            </DatoResumenBeca>
          </div>

          <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 text-xs">
            <p className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
              Condiciones de permanencia
            </p>
            <div className="mt-2 grid gap-2 sm:grid-cols-2 lg:grid-cols-4">
              <span>
                Promedio mínimo:{" "}
                <strong className="text-[#0F172A]">
                  {oferta.condicionesSnapshot.promedioMinimoRenovacion}
                </strong>
              </span>
              <span>
                Materias mínimas:{" "}
                <strong className="text-[#0F172A]">
                  {oferta.condicionesSnapshot.materiasMinimasAprobadas}
                </strong>
              </span>
              <span>
                Máximo reprobadas:{" "}
                <strong className="text-[#0F172A]">
                  {oferta.condicionesSnapshot.maximoMateriasReprobadas}
                </strong>
              </span>
              <span>
                Horas de servicio:{" "}
                <strong className="text-[#0F172A]">
                  {oferta.condicionesSnapshot.horasServicioPorPeriodo}
                </strong>
              </span>
            </div>
            {oferta.motivoRechazoOAnulacion && (
              <p className="mt-2 text-[#64748B]">
                Motivo registrado: {textoVisibleBeca(oferta.motivoRechazoOAnulacion)}
              </p>
            )}
          </div>

          <div className="flex flex-wrap items-center justify-between gap-3 border-t border-[#F1F5F9] pt-4">
            {oferta.estado === "ACEPTADA" && oferta.becaId ? (
              <Link
                href="/mis-becas"
                onClick={() => recordarBeca(oferta.becaId)}
                className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white shadow-xs hover:bg-[#EA580C]"
              >
                <span>Ver mi beca otorgada</span>
                <ArrowRight className="h-3.5 w-3.5" />
              </Link>
            ) : (
              <span className="text-xs text-[#64748B]">
                {puedeResponder
                  ? "Puedes aceptar o rechazar esta oferta antes de la fecha de vencimiento."
                  : "Esta oferta ya no admite respuesta."}
              </span>
            )}

            {puedeResponder && (
              <div className="flex flex-wrap items-center gap-2">
                <button
                  type="button"
                  onClick={() => {
                    setErrorAccion(null);
                    setMotivoRechazo("");
                    setAccionModal("rechazar");
                  }}
                  className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#FECACA] bg-white px-4 text-xs font-semibold text-[#B91C1C] hover:bg-[#FEF2F2]"
                >
                  <XCircle className="h-4 w-4" />
                  <span>Rechazar oferta</span>
                </button>
                <button
                  type="button"
                  onClick={() => {
                    setErrorAccion(null);
                    setAccionModal("aceptar");
                  }}
                  className={CLASE_BOTON_PRIMARIO}
                >
                  <CheckCircle2 className="h-4 w-4" />
                  <span>Aceptar oferta</span>
                </button>
              </div>
            )}
          </div>
        </article>
      )}

      <Modal
        open={accionModal !== null}
        onClose={() => !procesando && setAccionModal(null)}
        eyebrow="Respuesta a oferta"
        title={
          accionModal === "aceptar"
            ? "¿Confirmar aceptación de la oferta?"
            : "¿Confirmar rechazo de la oferta?"
        }
        subtitle={oferta?.nombrePrograma ?? undefined}
        maxWidthClass="max-w-lg"
        footer={
          <>
            <button
              type="button"
              disabled={procesando}
              onClick={() => setAccionModal(null)}
              className={CLASE_BOTON_SECUNDARIO}
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-respuesta-oferta"
              disabled={procesando}
              className={
                accionModal === "rechazar"
                  ? `${CLASE_BOTON_PELIGRO} h-10 px-4 text-sm`
                  : CLASE_BOTON_PRIMARIO
              }
            >
              {procesando && <Loader2 className="h-4 w-4 animate-spin" />}
              <span>{accionModal === "aceptar" ? "Sí, aceptar oferta" : "Sí, rechazar"}</span>
            </button>
          </>
        }
      >
        <form id="form-respuesta-oferta" onSubmit={manejarRespuesta} className="space-y-4">
          {Boolean(errorAccion) && (
            <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />
          )}
          {accionModal === "aceptar" ? (
            <p className="text-sm text-[#475569]">
              Al aceptar esta oferta se activará tu beca bajo las condiciones indicadas y podrás
              continuar el proceso desde <strong>Mis Becas</strong>.
            </p>
          ) : (
            <div>
              <label className={CLASE_ETIQUETA_BECA} htmlFor="mi-oferta-motivo-rechazo">
                Motivo del rechazo (opcional)
              </label>
              <textarea
                id="mi-oferta-motivo-rechazo"
                rows={3}
                maxLength={1000}
                value={motivoRechazo}
                onChange={(e) => setMotivoRechazo(e.target.value)}
                placeholder="Puedes indicar brevemente el motivo de tu decisión..."
                className={CLASE_AREA_BECA}
              />
            </div>
          )}
        </form>
      </Modal>
    </div>
  );
}
