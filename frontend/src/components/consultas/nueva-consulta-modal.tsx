"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState } from "react";
import { RefreshCw, Send } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { consultarBecas } from "@/lib/api/ms-becas/becas.service";
import { crearConsulta } from "@/lib/api/ms-plt/consultas.service";
import type {
  ConsultaDetalleDto,
  TipoReferenciaConsultaCodigo,
} from "@/lib/api/ms-plt/types";
import { listarMisPostulaciones } from "@/lib/api/ms-pos/postulaciones-propias.service";
import type { PostulacionResumenDto } from "@/lib/api/ms-pos/postulante.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const LONGITUD_MAX_ASUNTO = 200;
const LONGITUD_MAX_MENSAJE = 2000;

interface OpcionExpediente {
  referenciaId: string;
  programaId: string;
  etiqueta: string;
}

interface NuevaConsultaModalProps {
  open: boolean;
  onClose: () => void;
  onCreada: (consulta: ConsultaDetalleDto) => void;
  tipoInicial?: TipoReferenciaConsultaCodigo;
  referenciaIdInicial?: string | null;
  postulacionesPrecargadas?: readonly PostulacionResumenDto[];
  mapaProgramas?: ReadonlyMap<string, string>;
  mapaConvocatorias?: ReadonlyMap<string, string>;
}

export function NuevaConsultaModal({
  open,
  onClose,
  onCreada,
  tipoInicial = "POSTULACION",
  referenciaIdInicial = null,
  postulacionesPrecargadas,
  mapaProgramas,
  mapaConvocatorias,
}: NuevaConsultaModalProps) {
  const [tipo, setTipo] = useState<TipoReferenciaConsultaCodigo>(tipoInicial);
  const [referenciaId, setReferenciaId] = useState<string>("");
  const [asunto, setAsunto] = useState<string>("");
  const [mensajeInicial, setMensajeInicial] = useState<string>("");

  const [cargandoExpedientes, setCargandoExpedientes] = useState(false);
  const [opcionesPostulacion, setOpcionesPostulacion] = useState<OpcionExpediente[]>([]);
  const [opcionesBeca, setOpcionesBeca] = useState<OpcionExpediente[]>([]);
  const [errorPostulaciones, setErrorPostulaciones] = useState<string | null>(null);
  const [errorBecas, setErrorBecas] = useState<string | null>(null);

  const [enviando, setEnviando] = useState(false);
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);

  const cargarOpcionesPostulacion = useCallback(async () => {
    setErrorPostulaciones(null);
    setCargandoExpedientes(true);
    try {
      const [postulaciones, programasRes] = await Promise.all([
        postulacionesPrecargadas && postulacionesPrecargadas.length > 0
          ? Promise.resolve([...postulacionesPrecargadas])
          : listarMisPostulaciones(),
        mapaProgramas && mapaProgramas.size > 0
          ? Promise.resolve(null)
          : consultarProgramas({ pagina: 1, tamanoPagina: 100 }).catch(() => null),
      ]);

      const nombresProgramas = new Map<string, string>(mapaProgramas);
      if (programasRes?.items) {
        programasRes.items.forEach((p) => nombresProgramas.set(p.id, p.nombre));
      }

      const mapeadas: OpcionExpediente[] = postulaciones.map((post) => {
        const nombreConv = mapaConvocatorias?.get(post.convocatoriaId);
        const nombreProg = nombresProgramas.get(post.programaBecaId);
        const descripcion = nombreConv ?? nombreProg ?? "Postulación registrada";
        return {
          referenciaId: post.id,
          programaId: post.programaBecaId,
          etiqueta: `${textoVisible(post.codigoPostulacion) || referenciaVisible(post.id, "Postulación")} — ${textoVisible(descripcion, "Postulación registrada")}`,
        };
      });

      setOpcionesPostulacion(mapeadas);
    } catch {
      setErrorPostulaciones("No pudimos cargar tus postulaciones en este momento.");
    } finally {
      setCargandoExpedientes(false);
    }
  }, [mapaConvocatorias, mapaProgramas, postulacionesPrecargadas]);

  const cargarOpcionesBeca = useCallback(async () => {
    setErrorBecas(null);
    setCargandoExpedientes(true);
    try {
      const pagina = await consultarBecas({ pagina: 1, tamanoPagina: 50 });
      const items = pagina.items ?? [];
      const mapeadas: OpcionExpediente[] = items.map((beca) => ({
        referenciaId: beca.becaId,
        programaId: beca.programaBecaId,
        etiqueta: [
          textoVisible(beca.codigoBeca) || referenciaVisible(beca.becaId, "Beca"),
          textoVisible(beca.nombrePrograma),
        ].filter(Boolean).join(" — "),
      }));
      setOpcionesBeca(mapeadas);
    } catch {
      setErrorBecas(
        "No tienes becas disponibles para consulta o el catálogo de becas no está disponible en este momento.",
      );
      setOpcionesBeca([]);
    } finally {
      setCargandoExpedientes(false);
    }
  }, []);

  useEffect(() => {
    if (!open) return;
    setTipo(tipoInicial);
    setAsunto("");
    setMensajeInicial("");
    setErrorValidacion(null);
    setErrorServidor(null);
    void cargarOpcionesPostulacion();
    void cargarOpcionesBeca();
  }, [open, tipoInicial, cargarOpcionesPostulacion, cargarOpcionesBeca]);

  const opcionesActivas = tipo === "POSTULACION" ? opcionesPostulacion : opcionesBeca;

  useEffect(() => {
    if (!open) return;
    if (
      referenciaIdInicial &&
      tipo === tipoInicial &&
      opcionesActivas.some((o) => o.referenciaId === referenciaIdInicial)
    ) {
      setReferenciaId(referenciaIdInicial);
      return;
    }

    if (!opcionesActivas.some((o) => o.referenciaId === referenciaId)) {
      setReferenciaId(opcionesActivas[0]?.referenciaId ?? "");
    }
  }, [open, opcionesActivas, referenciaId, referenciaIdInicial, tipo, tipoInicial]);

  const mapaNombresErrores = useMemo(() => {
    const mapa = new Map<string, string>(mapaProgramas);
    opcionesPostulacion.forEach((o) => mapa.set(o.referenciaId, o.etiqueta));
    opcionesBeca.forEach((o) => mapa.set(o.referenciaId, o.etiqueta));
    return mapa;
  }, [mapaProgramas, opcionesBeca, opcionesPostulacion]);

  async function manejarEnvio(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);

    const seleccionada = opcionesActivas.find((o) => o.referenciaId === referenciaId);
    if (!seleccionada) {
      setErrorValidacion(
        tipo === "POSTULACION"
          ? "Selecciona la postulación sobre la que deseas consultar."
          : "Selecciona la beca sobre la que deseas consultar.",
      );
      return;
    }

    const asuntoLimpio = asunto.trim();
    if (!asuntoLimpio) {
      setErrorValidacion("Escribe un asunto breve para que el equipo identifique tu consulta.");
      return;
    }
    if (asuntoLimpio.length > LONGITUD_MAX_ASUNTO) {
      setErrorValidacion(`El asunto no puede superar los ${LONGITUD_MAX_ASUNTO} caracteres.`);
      return;
    }

    const mensajeLimpio = mensajeInicial.trim();
    if (!mensajeLimpio) {
      setErrorValidacion("Escribe tu mensaje inicial detallando tu duda.");
      return;
    }
    if (mensajeLimpio.length > LONGITUD_MAX_MENSAJE) {
      setErrorValidacion(`El mensaje no puede superar los ${LONGITUD_MAX_MENSAJE} caracteres.`);
      return;
    }

    setEnviando(true);
    try {
      const creada = await crearConsulta({
        tipoReferencia: tipo,
        referenciaId: seleccionada.referenciaId,
        programaId: seleccionada.programaId,
        asunto: asuntoLimpio,
        mensajeInicial: mensajeLimpio,
      });
      onCreada(creada);
      onClose();
    } catch (error) {
      setErrorServidor(error);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={enviando ? () => undefined : onClose}
      eyebrow="MENSAJERÍA CONTEXTUAL"
      title="Nueva consulta"
      subtitle="Vincula tu mensaje a una postulación o beca para que el equipo tenga todo el contexto."
      maxWidthClass="max-w-2xl"
      footer={
        <div className="flex w-full items-center justify-end gap-2.5">
          <button
            type="button"
            onClick={onClose}
            disabled={enviando}
            className="inline-flex h-10 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#334155] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-nueva-consulta"
            disabled={enviando || opcionesActivas.length === 0}
            className="inline-flex h-10 items-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Send className="h-4 w-4" />
            <span>{enviando ? "Enviando..." : "Enviar consulta"}</span>
          </button>
        </div>
      }
    >
      <form id="form-nueva-consulta" onSubmit={manejarEnvio} noValidate className="space-y-5">
        {errorValidacion && (
          <div className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-sm text-[#B91C1C]">
            {errorValidacion}
          </div>
        )}

        {Boolean(errorServidor) && (
          <ProblemAlert
            error={humanizarErrorServidor(errorServidor, mapaNombresErrores)}
            ocultarMetadatosTecnicos
          />
        )}

        <div className="space-y-2">
          <span className="block text-xs font-semibold text-[#334155]">Tipo de expediente</span>
          <div className="grid grid-cols-2 gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-1">
            {(
              [
                { value: "POSTULACION", label: "Postulación" },
                { value: "BECA", label: "Beca" },
              ] as const
            ).map((opcion) => {
              const activo = tipo === opcion.value;
              return (
                <button
                  key={opcion.value}
                  type="button"
                  onClick={() => {
                    setTipo(opcion.value);
                    setErrorValidacion(null);
                  }}
                  className={`h-9 rounded-lg text-sm font-semibold transition-all ${
                    activo
                      ? "bg-white text-[#EA580C] shadow-xs ring-1 ring-[#FED7AA]"
                      : "text-[#64748B] hover:text-[#0F172A]"
                  }`}
                >
                  {opcion.label}
                </button>
              );
            })}
          </div>
        </div>

        <div className="space-y-1.5">
          <label
            htmlFor="nueva-consulta-expediente"
            className="block text-xs font-semibold text-[#334155]"
          >
            Expediente relacionado
          </label>
          {cargandoExpedientes ? (
            <div className="h-10 animate-pulse rounded-lg border border-[#E2E8F0] bg-[#F1F5F9]" />
          ) : opcionesActivas.length > 0 ? (
            <select
              id="nueva-consulta-expediente"
              value={referenciaId}
              onChange={(event) => setReferenciaId(event.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
            >
              {opcionesActivas.map((opcion) => (
                <option key={opcion.referenciaId} value={opcion.referenciaId}>
                  {opcion.etiqueta}
                </option>
              ))}
            </select>
          ) : (
            <div className="flex flex-col gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-sm text-[#475569] sm:flex-row sm:items-center sm:justify-between">
              <span>
                {tipo === "POSTULACION"
                  ? (errorPostulaciones ??
                    "Aún no tienes postulaciones enviadas para vincular a una consulta.")
                  : (errorBecas ??
                    "Aún no tienes becas asignadas para vincular a una consulta.")}
              </span>
              <button
                type="button"
                onClick={() =>
                  void (tipo === "POSTULACION"
                    ? cargarOpcionesPostulacion()
                    : cargarOpcionesBeca())
                }
                className="inline-flex h-8 shrink-0 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#334155] hover:bg-[#F1F5F9]"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                <span>Reintentar</span>
              </button>
            </div>
          )}
        </div>

        <div className="space-y-1.5">
          <div className="flex items-center justify-between">
            <label
              htmlFor="nueva-consulta-asunto"
              className="block text-xs font-semibold text-[#334155]"
            >
              Asunto
            </label>
            <span className="text-[11px] font-medium text-[#94A3B8]">
              {asunto.length} / {LONGITUD_MAX_ASUNTO}
            </span>
          </div>
          <input
            id="nueva-consulta-asunto"
            type="text"
            value={asunto}
            maxLength={LONGITUD_MAX_ASUNTO}
            onChange={(event) => setAsunto(event.target.value)}
            placeholder="Ej. Duda sobre constancia de notas actualizada"
            className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
          />
        </div>

        <div className="space-y-1.5">
          <div className="flex items-center justify-between">
            <label
              htmlFor="nueva-consulta-mensaje"
              className="block text-xs font-semibold text-[#334155]"
            >
              Mensaje inicial
            </label>
            <span className="text-[11px] font-medium text-[#94A3B8]">
              {mensajeInicial.length} / {LONGITUD_MAX_MENSAJE}
            </span>
          </div>
          <textarea
            id="nueva-consulta-mensaje"
            rows={4}
            value={mensajeInicial}
            maxLength={LONGITUD_MAX_MENSAJE}
            onChange={(event) => setMensajeInicial(event.target.value)}
            placeholder="Describe tu consulta con claridad para que podamos ayudarte más rápido..."
            className="w-full resize-y rounded-lg border border-[#E2E8F0] bg-white px-3 py-2.5 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
          />
        </div>
      </form>
    </Modal>
  );
}
