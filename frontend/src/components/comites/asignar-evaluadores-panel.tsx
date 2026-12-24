"use client";

import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import {
  CalendarClock,
  Check,
  CheckCircle2,
  ClipboardList,
  Copy,
  History,
  Search,
  ShieldCheck,
  UserCheck,
  Users,
} from "lucide-react";
import {
  etiquetaTipoMiembro,
  EYEBROW_EVALUACION_COMITE,
} from "@/components/evaluacion/etiquetas-dominio";
import { SelectorPostulacion } from "@/components/evaluacion/selector-postulacion";
import { useDirectorioUsuarios } from "@/components/evaluacion/use-directorio-usuarios";
import {
  badgeEstadoAsignacion,
  guardarPostulacionEnHistorialSupervision,
  leerHistorialSupervision,
  type HistorialSupervisionItem,
} from "@/components/evaluaciones/evaluaciones-utils";
import { Badge } from "@/components/ui/badge";
import { ComboboxBuscable, type OpcionCombobox } from "@/components/ui/combobox-buscable";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  asignarEvaluadoresPostulacion,
  obtenerAsignacionesPorPostulacion,
  obtenerExcepcionEvaluadorUnico,
} from "@/lib/api/ms-pos/asignaciones.service";
import type {
  AsignacionesPostulacionDto,
  CargaEvaluadorDto,
  ComiteEvaluadorDto,
  ExcepcionEvaluadorUnicoDto,
} from "@/lib/api/ms-pos/types";
import { esGuidValido, formatearFechaHora, truncarGuid } from "@/lib/api/ms-prg/formatters";
import { ApiProblemError } from "@/lib/api/problem-details";

export interface AsignarEvaluadoresPanelProps {
  comite: ComiteEvaluadorDto;
  carga: readonly CargaEvaluadorDto[];
  usuarioActualId?: string;
  excepcionRecienAutorizada?: ExcepcionEvaluadorUnicoDto | null;
  onPostulacionSeleccionada?: (postulacionId: string, codigoPostulacion?: string) => void;
  onAsignacionExitosa: () => void;
}

interface PostulacionRecienteItem {
  postulacionId: string;
  codigoPostulacion?: string;
  cantidadAsignaciones: number;
  tieneExcepcion: boolean;
}

function sugerirFechaLimiteLocal(): string {
  const fecha = new Date(Date.now() + 7 * 24 * 60 * 60 * 1000);
  const pad = (n: number) => String(n).padStart(2, "0");
  return `${fecha.getFullYear()}-${pad(fecha.getMonth() + 1)}-${pad(fecha.getDate())}T23:59`;
}

export function AsignarEvaluadoresPanel({
  comite,
  carga,
  usuarioActualId,
  excepcionRecienAutorizada,
  onPostulacionSeleccionada,
  onAsignacionExitosa,
}: AsignarEvaluadoresPanelProps) {
  const { obtenerNombrePorSubjectId } = useDirectorioUsuarios({ habilitado: false });

  const [postulacionIdInput, setPostulacionIdInput] = useState("");
  const [postulacionConsultadaId, setPostulacionConsultadaId] = useState<string | null>(null);
  const [codigosPorPostulacion, setCodigosPorPostulacion] = useState<Record<string, string>>({});
  const [historialCompartido, setHistorialCompartido] = useState<HistorialSupervisionItem[]>([]);
  const [asignaciones, setAsignaciones] = useState<AsignacionesPostulacionDto | null>(null);
  const [excepcion, setExcepcion] = useState<ExcepcionEvaluadorUnicoDto | null>(null);
  const [consultandoPostulacion, setConsultandoPostulacion] = useState(false);
  const [errorConsulta, setErrorConsulta] = useState<unknown>(null);
  const [errorValidacionConsulta, setErrorValidacionConsulta] = useState<string | null>(null);
  const [historialPostulaciones, setHistorialPostulaciones] = useState<PostulacionRecienteItem[]>(
    [],
  );

  const [modoAsignacion, setModoAsignacion] = useState<"manual" | "automatico">("manual");
  const [evaluadoresSeleccionados, setEvaluadoresSeleccionados] = useState<string[]>([]);
  const [busquedaMiembroValor, setBusquedaMiembroValor] = useState("");
  const [cantidadEvaluadores, setCantidadEvaluadores] = useState("2");
  const [fechaLimiteLocal, setFechaLimiteLocal] = useState(() => sugerirFechaLimiteLocal());
  const [errorValidacionAsignar, setErrorValidacionAsignar] = useState<string | null>(null);
  const [errorAsignar, setErrorAsignar] = useState<unknown>(null);
  const [asignando, setAsignando] = useState(false);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);
  const [copiadoId, setCopiadoId] = useState<string | null>(null);

  useEffect(() => {
    const inicial = leerHistorialSupervision();
    setHistorialCompartido(inicial);
    const mapa: Record<string, string> = {};
    for (const item of inicial) {
      if (item.codigoPostulacion) {
        mapa[item.postulacionId.toLowerCase()] = item.codigoPostulacion;
      }
    }
    setCodigosPorPostulacion((prev) => ({ ...mapa, ...prev }));
  }, []);

  const cargaPorUsuario = useMemo(
    () => new Map(carga.map((c) => [c.usuarioEvaluadorId, c.asignacionesAbiertas])),
    [carga],
  );

  const miembrosActivos = useMemo(
    () => comite.miembros.filter((m) => m.activo),
    [comite.miembros],
  );

  useEffect(() => {
    setEvaluadoresSeleccionados((prev) =>
      prev.filter((id) => miembrosActivos.some((m) => m.usuarioEvaluadorId === id)),
    );
  }, [miembrosActivos]);

  const resolverEtiquetaPersona = useCallback(
    (subjectId: string): { texto: string; esNombre: boolean } => {
      const nombre = obtenerNombrePorSubjectId(subjectId);
      if (nombre) {
        return { texto: nombre, esNombre: true };
      }
      return { texto: `Referencia ${truncarGuid(subjectId)}`, esNombre: false };
    },
    [obtenerNombrePorSubjectId],
  );

  const resolverEtiquetaPostulacion = useCallback(
    (postulacionId: string): string => {
      const codigo = codigosPorPostulacion[postulacionId.trim().toLowerCase()];
      return codigo || `Referencia ${truncarGuid(postulacionId)}`;
    },
    [codigosPorPostulacion],
  );

  const opcionesMiembrosActivos = useMemo<OpcionCombobox<string>[]>(
    () =>
      miembrosActivos.map((miembro) => {
        const persona = resolverEtiquetaPersona(miembro.usuarioEvaluadorId);
        const abierta = cargaPorUsuario.get(miembro.usuarioEvaluadorId) ?? 0;
        const rolEtiqueta = miembro.rol === "JEFATURA" ? "Jefatura" : "Evaluador";
        const tipoEtiqueta = etiquetaTipoMiembro(miembro.tipo);
        const yaSeleccionado = evaluadoresSeleccionados.includes(miembro.usuarioEvaluadorId);
        return {
          valor: miembro.usuarioEvaluadorId,
          etiqueta: `${persona.texto}${usuarioActualId === miembro.usuarioEvaluadorId ? " (Tú)" : ""}`,
          detalle: `${rolEtiqueta} · ${tipoEtiqueta} · ${abierta} abiertas${yaSeleccionado ? " · Seleccionado" : ""}`,
          textoBusqueda: `${persona.texto} ${rolEtiqueta} ${tipoEtiqueta} ${miembro.usuarioEvaluadorId}`,
          meta: miembro.usuarioEvaluadorId,
        };
      }),
    [miembrosActivos, resolverEtiquetaPersona, cargaPorUsuario, evaluadoresSeleccionados, usuarioActualId],
  );

  const registrarPostulacionReciente = useCallback(
    (
      postulacionId: string,
      cantidadAsignaciones: number,
      tieneExcepcion: boolean,
      codigoPostulacion?: string,
    ) => {
      const codigoResuelto =
        codigoPostulacion?.trim() || codigosPorPostulacion[postulacionId.toLowerCase()];

      if (codigoResuelto) {
        setCodigosPorPostulacion((prev) => ({
          ...prev,
          [postulacionId.toLowerCase()]: codigoResuelto,
        }));
      }

      setHistorialPostulaciones((prev) => {
        const previo = prev.find((item) => item.postulacionId === postulacionId);
        const restantes = prev.filter((item) => item.postulacionId !== postulacionId);
        return [
          {
            postulacionId,
            codigoPostulacion: codigoResuelto || previo?.codigoPostulacion,
            cantidadAsignaciones,
            tieneExcepcion,
          },
          ...restantes,
        ].slice(0, 10);
      });
    },
    [codigosPorPostulacion],
  );

  const consultarPostulacion = useCallback(
    async (id: string, limpiarMensaje = true, codigoExplicito?: string) => {
      const limpio = id.trim();
      if (!esGuidValido(limpio)) {
        setErrorValidacionConsulta(
          "Elige una postulación de la lista o ingresa una referencia válida para consultar.",
        );
        return;
      }

      const codigoConocido =
        codigoExplicito?.trim() || codigosPorPostulacion[limpio.toLowerCase()] || undefined;

      if (codigoConocido) {
        setCodigosPorPostulacion((prev) => ({
          ...prev,
          [limpio.toLowerCase()]: codigoConocido,
        }));
      }

      setConsultandoPostulacion(true);
      setErrorValidacionConsulta(null);
      setErrorConsulta(null);
      if (limpiarMensaje) setMensajeExito(null);

      try {
        const [asigRes, excRes] = await Promise.allSettled([
          obtenerAsignacionesPorPostulacion(limpio),
          obtenerExcepcionEvaluadorUnico(limpio),
        ]);

        let asignacionesCargadas: AsignacionesPostulacionDto = {
          postulacionId: limpio,
          asignaciones: [],
        };
        if (asigRes.status === "fulfilled") {
          asignacionesCargadas = asigRes.value;
          setAsignaciones(asigRes.value);
        } else {
          setErrorConsulta(asigRes.reason);
          setAsignaciones(null);
        }

        let excepcionCargada: ExcepcionEvaluadorUnicoDto | null = null;
        if (excRes.status === "fulfilled") {
          excepcionCargada = excRes.value;
          setExcepcion(excRes.value);
          setCantidadEvaluadores("1");
        } else {
          const razon = excRes.reason;
          // 404 EXCEPCION_NO_ENCONTRADA es estado normal ("Sin excepción — mínimo 2 evaluadores")
          if (razon instanceof ApiProblemError && razon.status === 404) {
            setExcepcion(null);
            setCantidadEvaluadores((prev) => (prev === "1" ? "2" : prev));
          } else if (asigRes.status === "fulfilled") {
            setExcepcion(null);
            setErrorConsulta(razon);
          }
        }

        setPostulacionConsultadaId(limpio);
        setPostulacionIdInput(limpio);
        onPostulacionSeleccionada?.(limpio, codigoConocido);

        if (asigRes.status === "fulfilled") {
          const actualizado = guardarPostulacionEnHistorialSupervision(limpio, codigoConocido);
          setHistorialCompartido(actualizado);
          registrarPostulacionReciente(
            limpio,
            asignacionesCargadas.asignaciones.length,
            excepcionCargada !== null,
            codigoConocido,
          );
        }
      } finally {
        setConsultandoPostulacion(false);
      }
    },
    [codigosPorPostulacion, onPostulacionSeleccionada, registrarPostulacionReciente],
  );

  // Sincroniza si se acaba de autorizar la excepción para esta misma postulación
  useEffect(() => {
    if (
      excepcionRecienAutorizada &&
      postulacionConsultadaId &&
      excepcionRecienAutorizada.postulacionId === postulacionConsultadaId
    ) {
      setExcepcion(excepcionRecienAutorizada);
      setCantidadEvaluadores("1");
      registrarPostulacionReciente(
        postulacionConsultadaId,
        asignaciones?.asignaciones.length ?? 0,
        true,
      );
    }
  }, [
    excepcionRecienAutorizada,
    postulacionConsultadaId,
    asignaciones?.asignaciones.length,
    registrarPostulacionReciente,
  ]);

  function alternarEvaluador(usuarioEvaluadorId: string) {
    setEvaluadoresSeleccionados((prev) =>
      prev.includes(usuarioEvaluadorId)
        ? prev.filter((id) => id !== usuarioEvaluadorId)
        : [...prev, usuarioEvaluadorId],
    );
  }

  function copiar(valor: string) {
    if (typeof navigator !== "undefined" && navigator.clipboard) {
      void navigator.clipboard.writeText(valor);
      setCopiadoId(valor);
      setTimeout(() => setCopiadoId((actual) => (actual === valor ? null : actual)), 1600);
    }
  }

  async function manejarAsignar(event: FormEvent) {
    event.preventDefault();
    setErrorValidacionAsignar(null);
    setErrorAsignar(null);
    setMensajeExito(null);

    const postTrim = postulacionIdInput.trim();
    if (!esGuidValido(postTrim)) {
      setErrorValidacionAsignar(
        "Elige una postulación en estado En evaluación o ingresa una referencia válida.",
      );
      return;
    }

    const fechaLimiteDate = new Date(fechaLimiteLocal);
    if (!fechaLimiteLocal || Number.isNaN(fechaLimiteDate.getTime())) {
      setErrorValidacionAsignar("Selecciona una fecha y hora límite de evaluación válida.");
      return;
    }
    const fechaLimiteIso = fechaLimiteDate.toISOString();

    if (modoAsignacion === "manual") {
      if (evaluadoresSeleccionados.length === 0) {
        setErrorValidacionAsignar("Selecciona al menos un miembro activo del comité.");
        return;
      }
    } else {
      const cantidadNum = Number(cantidadEvaluadores);
      if (!Number.isInteger(cantidadNum) || cantidadNum < 1) {
        setErrorValidacionAsignar(
          "La cantidad de evaluadores debe ser un número entero mayor o igual a 1.",
        );
        return;
      }
    }

    setAsignando(true);
    try {
      const payload =
        modoAsignacion === "manual"
          ? {
              comiteId: comite.id,
              postulacionId: postTrim,
              fechaLimiteEvaluacion: fechaLimiteIso,
              usuariosEvaluadoresIds: [...evaluadoresSeleccionados],
            }
          : {
              comiteId: comite.id,
              postulacionId: postTrim,
              fechaLimiteEvaluacion: fechaLimiteIso,
              cantidadEvaluadores: Number(cantidadEvaluadores),
            };

      const resultado = await asignarEvaluadoresPostulacion(payload);
      const etiquetaPost = resolverEtiquetaPostulacion(postTrim);
      const codigoConocido = codigosPorPostulacion[postTrim.toLowerCase()];
      setHistorialCompartido(guardarPostulacionEnHistorialSupervision(postTrim, codigoConocido));
      setMensajeExito(
        `Se asignaron ${resultado.asignaciones.length} evaluador(es) correctamente a la postulación ${etiquetaPost}.`,
      );
      setEvaluadoresSeleccionados([]);
      onAsignacionExitosa();
      await consultarPostulacion(postTrim, false, codigoConocido);
    } catch (err) {
      setErrorAsignar(err);
    } finally {
      setAsignando(false);
    }
  }

  const minimoEsperado = excepcion ? 1 : 2;

  return (
    <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
      <div className="flex flex-col gap-2 border-b border-[#F1F5F9] pb-4 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <h3 className="font-display text-lg font-bold text-[#0F172A]">
            Asignación de Evaluadores a Postulaciones
          </h3>
          <p className="text-xs text-[#64748B]">
            Consulta una postulación en estado <strong>En evaluación</strong> por su código y asigna
            evaluadores en modo manual o automático balanceado por carga.
          </p>
        </div>

        <Badge variant={excepcion ? "info" : "neutral"} dot>
          {excepcion
            ? "Excepción activa · Mínimo 1 evaluador"
            : "Regla estándar · Mínimo 2 evaluadores"}
        </Badge>
      </div>

      {/* Buscador de Postulación */}
      <div className="mt-4 space-y-3">
        <div className="flex flex-col gap-2.5 sm:flex-row sm:items-end">
          <div className="flex-1">
            <SelectorPostulacion
              id="asignacion-postulacion-id"
              valorId={postulacionIdInput}
              convocatoriaId={comite.convocatoriaId}
              obligatorio
              deshabilitado={consultandoPostulacion || asignando}
              historialReciente={historialCompartido}
              etiqueta="Postulación"
              placeholder="Busca por código de postulación en evaluación..."
              onCambiar={(nuevoId, postulacion) => {
                setPostulacionIdInput(nuevoId);
                setErrorValidacionConsulta(null);
                setErrorValidacionAsignar(null);
                if (postulacion) {
                  setCodigosPorPostulacion((prev) => ({
                    ...prev,
                    [postulacion.id.toLowerCase()]: postulacion.codigoPostulacion,
                  }));
                  void consultarPostulacion(postulacion.id, true, postulacion.codigoPostulacion);
                }
              }}
            />
          </div>

          <button
            type="button"
            onClick={() => void consultarPostulacion(postulacionIdInput)}
            disabled={consultandoPostulacion}
            className="inline-flex h-9.5 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#0F172A] px-4 text-xs font-semibold text-white transition-colors hover:bg-[#1E293B] disabled:opacity-60"
          >
            <Search className="h-3.5 w-3.5" />
            {consultandoPostulacion ? "Consultando..." : "Consultar Estado"}
          </button>
        </div>

        {errorValidacionConsulta && (
          <p className="text-xs font-medium text-[#D97706]">{errorValidacionConsulta}</p>
        )}

        {historialPostulaciones.length > 0 && (
          <div className="flex flex-wrap items-center gap-2 pt-1">
            <span className="inline-flex items-center gap-1 text-[11px] font-semibold text-[#64748B]">
              <History className="h-3.5 w-3.5 text-[#F97316]" />
              Consultadas en esta sesión:
            </span>
            {historialPostulaciones.map((item) => (
              <button
                key={item.postulacionId}
                type="button"
                onClick={() =>
                  void consultarPostulacion(item.postulacionId, true, item.codigoPostulacion)
                }
                className={`inline-flex items-center gap-1.5 rounded-lg border px-2.5 py-1 text-[11px] transition-colors ${
                  postulacionConsultadaId === item.postulacionId
                    ? "border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C]"
                    : "border-[#E2E8F0] bg-[#F8FAFC] text-[#475569] hover:bg-white"
                }`}
              >
                <span className="font-mono">
                  {item.codigoPostulacion || truncarGuid(item.postulacionId)}
                </span>
                <span className="font-sans text-[10px] text-[#64748B]">
                  ({item.cantidadAsignaciones} asig.{item.tieneExcepcion ? " · Exc. 1" : ""})
                </span>
              </button>
            ))}
          </div>
        )}
      </div>

      <ProblemAlert
        error={errorConsulta}
        onDismiss={() => setErrorConsulta(null)}
        className="mt-4"
      />

      {/* Estado de Excepción y Asignaciones Vigentes de la postulación consultada */}
      {consultandoPostulacion && (
        <div className="mt-4 space-y-2.5">
          <Skeleton className="h-14 w-full rounded-lg" />
          <Skeleton className="h-24 w-full rounded-lg" />
        </div>
      )}

      {!consultandoPostulacion && postulacionConsultadaId && (
        <div className="mt-4 space-y-4">
          {excepcion ? (
            <div className="rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] p-3.5 text-xs text-[#1E3A8A]">
              <div className="flex flex-wrap items-center gap-2">
                <ShieldCheck className="h-4 w-4 shrink-0 text-[#2563EB]" />
                <strong className="font-semibold">
                  Excepción de Evaluador Único autorizada — asignación habilitada desde 1 evaluador
                </strong>
              </div>
              <p className="mt-1.5 leading-relaxed text-[#1E40AF]">
                <strong>Justificación:</strong> {excepcion.justificacion}
              </p>
              <p className="mt-1 text-[11px] text-[#3B82F6]">
                Autorizada por{" "}
                <span className="font-semibold">
                  {resolverEtiquetaPersona(excepcion.usuarioAutorizadorId).texto}
                </span>{" "}
                el {formatearFechaHora(excepcion.fechaAutorizacion)}
              </p>
            </div>
          ) : (
            <div className="flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3.5 py-2.5 text-xs text-[#475569]">
              <Users className="h-4 w-4 shrink-0 text-[#64748B]" />
              <span>
                Sin Excepción de Evaluador Único registrada para{" "}
                <strong className="text-[#0F172A]">
                  {resolverEtiquetaPostulacion(postulacionConsultadaId)}
                </strong>{" "}
                — se requieren al menos <strong>2 evaluadores</strong> vigentes.
              </span>
            </div>
          )}

          {/* Asignaciones actuales */}
          <div className="rounded-xl border border-[#E2E8F0]">
            <div className="flex items-center justify-between border-b border-[#E2E8F0] bg-[#F8FAFC] px-4 py-2.5">
              <span className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]">
                <ClipboardList className="h-3.5 w-3.5 text-[#F97316]" />
                Asignaciones de la Postulación ({asignaciones?.asignaciones.length ?? 0})
              </span>
              <span className="font-mono text-[11px] text-[#64748B]">
                {resolverEtiquetaPostulacion(postulacionConsultadaId)}
              </span>
            </div>

            {!asignaciones || asignaciones.asignaciones.length === 0 ? (
              <div className="p-4">
                <EmptyState
                  title="Sin evaluadores asignados todavía"
                  description="Utiliza el formulario inferior para asignar evaluadores del comité a esta postulación."
                />
              </div>
            ) : (
              <div className="overflow-x-auto">
                <table className="min-w-full divide-y divide-[#E2E8F0] text-left text-xs">
                  <thead className="bg-[#F8FAFC] text-[10px] font-bold uppercase tracking-wider text-[#64748B]">
                    <tr>
                      <th className="px-4 py-2.5">Evaluador</th>
                      <th className="px-4 py-2.5">Estado</th>
                      <th className="px-4 py-2.5">Asignada</th>
                      <th className="px-4 py-2.5">Plazo Límite</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-[#F1F5F9]">
                    {asignaciones.asignaciones.map((asig) => {
                      const est = badgeEstadoAsignacion(asig.estado);
                      const persona = resolverEtiquetaPersona(asig.usuarioEvaluadorId);
                      return (
                        <tr key={asig.id}>
                          <td className="px-4 py-2.5 text-[#0F172A]">
                            <span className="inline-flex items-center gap-1.5">
                              <span
                                className={
                                  persona.esNombre ? "font-semibold" : "font-mono text-xs"
                                }
                              >
                                {persona.texto}
                              </span>
                              {usuarioActualId === asig.usuarioEvaluadorId && (
                                <Badge variant="primary">Tú</Badge>
                              )}
                              <button
                                type="button"
                                onClick={() => copiar(asig.usuarioEvaluadorId)}
                                className="text-[#94A3B8] hover:text-[#EA580C]"
                                title="Copiar referencia completa"
                                aria-label="Copiar referencia completa"
                              >
                                {copiadoId === asig.usuarioEvaluadorId ? (
                                  <Check className="h-3.5 w-3.5 text-[#10B981]" />
                                ) : (
                                  <Copy className="h-3.5 w-3.5" />
                                )}
                              </button>
                            </span>
                          </td>
                          <td className="px-4 py-2.5">
                            <Badge variant={est.variant}>{est.label}</Badge>
                          </td>
                          <td className="px-4 py-2.5 text-[#475569]">
                            {formatearFechaHora(asig.fechaAsignacion)}
                          </td>
                          <td className="px-4 py-2.5 font-medium text-[#0F172A]">
                            {formatearFechaHora(asig.fechaLimiteEvaluacion)}
                          </td>
                        </tr>
                      );
                    })}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </div>
      )}

      {/* Formulario de Asignación */}
      <form
        onSubmit={manejarAsignar}
        className="mt-5 space-y-4 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4"
      >
        <div className="flex flex-wrap items-center justify-between gap-2">
          <h4 className="font-display text-sm font-bold text-[#0F172A]">
            Nueva Asignación de Evaluación
          </h4>
          <div className="inline-flex rounded-lg border border-[#E2E8F0] bg-white p-0.5 text-xs">
            <button
              type="button"
              onClick={() => setModoAsignacion("manual")}
              className={`rounded-md px-3 py-1 font-semibold transition-colors ${
                modoAsignacion === "manual"
                  ? "bg-[#FFF7ED] text-[#EA580C]"
                  : "text-[#475569] hover:text-[#0F172A]"
              }`}
            >
              Selección Manual
            </button>
            <button
              type="button"
              onClick={() => setModoAsignacion("automatico")}
              className={`rounded-md px-3 py-1 font-semibold transition-colors ${
                modoAsignacion === "automatico"
                  ? "bg-[#FFF7ED] text-[#EA580C]"
                  : "text-[#475569] hover:text-[#0F172A]"
              }`}
            >
              Automática Balanceada
            </button>
          </div>
        </div>

        {mensajeExito && (
          <div className="flex items-center gap-2 rounded-lg border border-[#BBF7D0] bg-[#F0FDF4] px-3.5 py-2.5 text-xs font-medium text-[#166534]">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
            {mensajeExito}
          </div>
        )}

        {errorValidacionAsignar && (
          <div
            role="alert"
            className="rounded-lg border border-[#FDE68A] bg-[#FEF3C7] px-3.5 py-2.5 text-xs font-medium text-[#92400E]"
          >
            {errorValidacionAsignar}
          </div>
        )}

        <ProblemAlert error={errorAsignar} onDismiss={() => setErrorAsignar(null)} />

        {modoAsignacion === "manual" ? (
          <div className="space-y-3">
            <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
              <p className="text-xs font-semibold text-[#0F172A]">
                Miembros activos del comité ({evaluadoresSeleccionados.length} seleccionados ·
                mínimo recomendado: {minimoEsperado})
              </p>
              {miembrosActivos.length > 0 && (
                <ComboboxBuscable
                  opciones={opcionesMiembrosActivos}
                  valor={busquedaMiembroValor}
                  onSeleccionar={(nuevoId) => {
                    if (nuevoId) {
                      alternarEvaluador(nuevoId);
                    }
                    setBusquedaMiembroValor("");
                  }}
                  placeholder="Buscar miembro activo por nombre..."
                  ariaLabel="Buscar miembro activo del comité para seleccionar"
                  textoSinResultados="Sin miembros activos coincidentes"
                  tamano="sm"
                  className="w-full sm:w-72"
                />
              )}
            </div>

            {miembrosActivos.length === 0 ? (
              <p className="rounded-lg border border-dashed border-[#CBD5E1] bg-white p-3 text-xs text-[#64748B]">
                No hay miembros activos en el comité. Agrega evaluadores antes de asignar.
              </p>
            ) : (
              <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
                {miembrosActivos.map((miembro) => {
                  const marcado = evaluadoresSeleccionados.includes(miembro.usuarioEvaluadorId);
                  const abierta = cargaPorUsuario.get(miembro.usuarioEvaluadorId) ?? 0;
                  const persona = resolverEtiquetaPersona(miembro.usuarioEvaluadorId);
                  return (
                    <label
                      key={miembro.id}
                      className={`flex cursor-pointer items-center justify-between gap-2 rounded-lg border p-2.5 text-xs transition-colors ${
                        marcado
                          ? "border-[#F97316] bg-[#FFF7ED]"
                          : "border-[#E2E8F0] bg-white hover:bg-[#F8FAFC]"
                      }`}
                    >
                      <div className="flex min-w-0 items-center gap-2">
                        <input
                          type="checkbox"
                          checked={marcado}
                          onChange={() => alternarEvaluador(miembro.usuarioEvaluadorId)}
                          className="accent-[#F97316]"
                        />
                        <div className="min-w-0">
                          <p
                            className={`truncate font-semibold text-[#0F172A] ${
                              persona.esNombre ? "" : "font-mono"
                            }`}
                          >
                            {persona.texto}
                            {usuarioActualId === miembro.usuarioEvaluadorId && " (Tú)"}
                          </p>
                          <p className="text-[11px] text-[#64748B]">
                            {miembro.rol === "JEFATURA" ? "Jefatura" : "Evaluador"} ·{" "}
                            {etiquetaTipoMiembro(miembro.tipo)}
                          </p>
                        </div>
                      </div>
                      <Badge variant={abierta > 5 ? "warning" : "neutral"}>
                        {abierta} abiertas
                      </Badge>
                    </label>
                  );
                })}
              </div>
            )}
          </div>
        ) : (
          <div className="max-w-xs">
            <label
              htmlFor="cantidad-evaluadores"
              className="mb-1.5 block text-xs font-semibold text-[#0F172A]"
            >
              Cantidad de Evaluadores a asignar automáticamente{" "}
              <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="cantidad-evaluadores"
              type="number"
              min={1}
              max={Math.max(1, miembrosActivos.length)}
              value={cantidadEvaluadores}
              onChange={(e) => setCantidadEvaluadores(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none"
            />
            <p className="mt-1 text-[11px] text-[#64748B]">
              El servidor seleccionará automáticamente a los miembros activos con menor carga
              abierta (mínimo actual: {minimoEsperado}).
            </p>
          </div>
        )}

        <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
          <div className="max-w-xs flex-1">
            <label
              htmlFor="fecha-limite-evaluacion"
              className="mb-1.5 flex items-center gap-1.5 text-xs font-semibold text-[#0F172A]"
            >
              <CalendarClock className="h-3.5 w-3.5 text-[#F97316]" />
              Plazo de Evaluación (Fecha y Hora Límite) <span className="text-[#EF4444]">*</span>
            </label>
            <input
              id="fecha-limite-evaluacion"
              type="datetime-local"
              value={fechaLimiteLocal}
              onChange={(e) => setFechaLimiteLocal(e.target.value)}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <button
            type="submit"
            disabled={asignando}
            className="inline-flex h-9.5 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <UserCheck className="h-4 w-4" />
            {asignando ? "Asignando..." : "Asignar Evaluadores"}
          </button>
        </div>
      </form>
    </section>
  );
}
