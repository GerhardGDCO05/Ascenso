"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import type { HubConnection } from "@microsoft/signalr";
import {
  CheckCircle2,
  ChevronLeft,
  ChevronRight,
  ExternalLink,
  Lock,
  MessageSquare,
  Plus,
  RefreshCw,
  Send,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { CerrarConsultaModal } from "@/components/consultas/cerrar-consulta-modal";
import {
  construirRutaExpediente,
  esRolSolicitante,
  formatearEtiquetaRolRemitente,
  formatearFechaHoraMensaje,
  formatearFechaListaConsulta,
  obtenerEstadoConsultaMeta,
  obtenerTipoReferenciaLabel,
} from "@/components/consultas/consultas-formatters";
import { NuevaConsultaModal } from "@/components/consultas/nueva-consulta-modal";
import {
  cerrarConsultaEquipo,
  enviarMensajeConsulta,
  listarBandejaConsultasEquipo,
  listarMisConsultas,
  obtenerConsultaEquipo,
  obtenerMiConsulta,
  responderConsultaEquipo,
  sincronizarMensajesConsulta,
} from "@/lib/api/ms-plt/consultas.service";
import type {
  ConsultaBandejaEquipoDto,
  ConsultaDetalleDto,
  ConsultaDetalleEquipoDto,
  ConsultaResumenDto,
  EstadoConsultaActualizadoDto,
  EstadoConsultaCodigo,
  MensajeConsultaDto,
  TipoReferenciaConsultaCodigo,
} from "@/lib/api/ms-plt/types";
import { listarMisPostulaciones } from "@/lib/api/ms-pos/postulaciones-propias.service";
import type { PostulacionResumenDto } from "@/lib/api/ms-pos/postulante.types";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  cerrarConsultaComoEquipoHub,
  convertirErrorHubAProblemError,
  crearConexionConsultasHub,
  enviarMensajeHub,
  estaConexionActiva,
  fusionarMensajesSinDuplicados,
  responderComoEquipoHub,
  salirDeConsultaHub,
  unirseAConsultaHub,
  type EstadoConexionTiempoReal,
} from "@/lib/realtime/consultas-hub";

const LONGITUD_MAX_MENSAJE = 2000;
const TAMANO_PAGINA = 10;

type ItemBandeja = ConsultaResumenDto | ConsultaBandejaEquipoDto;
type DetalleConsulta = ConsultaDetalleDto | ConsultaDetalleEquipoDto;

function esItemEquipo(item: ItemBandeja): item is ConsultaBandejaEquipoDto {
  return "nombreSolicitante" in item;
}

function esDetalleEquipo(detalle: DetalleConsulta): detalle is ConsultaDetalleEquipoDto {
  return "urlEntidadAsociada" in detalle;
}

interface ConsultasViewProps {
  modo: "equipo" | "solicitante";
  usuarioActualId?: string;
  abrirModalNuevaInicial?: boolean;
  tipoInicial?: TipoReferenciaConsultaCodigo;
  referenciaIdInicial?: string | null;
}

export function ConsultasView({
  modo,
  usuarioActualId,
  abrirModalNuevaInicial = false,
  tipoInicial = "POSTULACION",
  referenciaIdInicial = null,
}: ConsultasViewProps) {
  const esEquipo = modo === "equipo";

  // Filtros y paginación
  const [filtroEstado, setFiltroEstado] = useState<EstadoConsultaCodigo | "">("");
  const [filtroTipo, setFiltroTipo] = useState<TipoReferenciaConsultaCodigo | "">("");
  const [filtroProgramaId, setFiltroProgramaId] = useState<string>("");
  const [pagina, setPagina] = useState(1);

  // Datos de bandeja y catálogos legibles
  const [cargandoBandeja, setCargandoBandeja] = useState(true);
  const [refrescandoBandeja, setRefrescandoBandeja] = useState(false);
  const [bandeja, setBandeja] = useState<ItemBandeja[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [totalPaginas, setTotalPaginas] = useState(1);
  const [errorBandeja, setErrorBandeja] = useState<unknown>(null);

  const [programas, setProgramas] = useState<Array<{ id: string; nombre: string }>>([]);
  const [postulacionesSolicitante, setPostulacionesSolicitante] = useState<
    PostulacionResumenDto[]
  >([]);

  // Hilo seleccionado y detalle
  const [consultaSeleccionadaId, setConsultaSeleccionadaId] = useState<string | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [detalle, setDetalle] = useState<DetalleConsulta | null>(null);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  // Envío de mensajes y errores de acción
  const [borradorMensaje, setBorradorMensaje] = useState("");
  const [enviandoMensaje, setEnviandoMensaje] = useState(false);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [esConflictoVersion, setEsConflictoVersion] = useState(false);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  // Modales
  const [modalNuevaAbierto, setModalNuevaAbierto] = useState(
    !esEquipo && abrirModalNuevaInicial,
  );
  const [modalCerrarAbierto, setModalCerrarAbierto] = useState(false);
  const [errorCierre, setErrorCierre] = useState<unknown>(null);

  // Estado de conexión en tiempo real
  const [estadoConexion, setEstadoConexion] =
    useState<EstadoConexionTiempoReal>("conectando");

  const conexionRef = useRef<HubConnection | null>(null);
  const consultaActivaRef = useRef<string | null>(null);
  const ultimoMensajeRef = useRef<{ fechaEnvioUtc?: string; id?: string }>({});
  const finMensajesRef = useRef<HTMLDivElement | null>(null);

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    programas.forEach((p) => mapa.set(p.id, textoVisible(p.nombre, "Programa de beca")));
    return mapa;
  }, [programas]);

  const mapaPostulacionesCodigo = useMemo(() => {
    const mapa = new Map<string, string>();
    postulacionesSolicitante.forEach((p) => mapa.set(p.id, textoVisible(p.codigoPostulacion) || referenciaVisible(p.id, "Postulación")));
    return mapa;
  }, [postulacionesSolicitante]);

  const mapaNombresErrores = useMemo(
    () => new Map([...mapaProgramas, ...mapaPostulacionesCodigo]),
    [mapaProgramas, mapaPostulacionesCodigo],
  );

  useEffect(() => {
    consultaActivaRef.current = consultaSeleccionadaId;
  }, [consultaSeleccionadaId]);

  useEffect(() => {
    if (!detalle || detalle.mensajes.length === 0) {
      ultimoMensajeRef.current = {};
      return;
    }
    const ultimo = detalle.mensajes[detalle.mensajes.length - 1];
    if (!ultimo) {
      ultimoMensajeRef.current = {};
      return;
    }
    ultimoMensajeRef.current = {
      fechaEnvioUtc: ultimo.fechaEnvioUtc,
      id: ultimo.id,
    };
  }, [detalle]);

  useEffect(() => {
    finMensajesRef.current?.scrollIntoView({ behavior: "smooth", block: "end" });
  }, [detalle?.id, detalle?.mensajes.length]);

  // Cargar catálogos auxiliares (programas y postulaciones propias en modo solicitante)
  useEffect(() => {
    let cancelado = false;

    async function cargarCatalogos() {
      const [progRes, postRes] = await Promise.allSettled([
        consultarProgramas({ pagina: 1, tamanoPagina: 100 }),
        esEquipo ? Promise.resolve(null) : listarMisPostulaciones(),
      ]);

      if (cancelado) return;

      if (progRes.status === "fulfilled") {
        setProgramas(
          (progRes.value.items ?? []).map((p) => ({
            id: p.id,
            nombre: p.nombre,
          })),
        );
      }

      if (postRes.status === "fulfilled" && postRes.value) {
        setPostulacionesSolicitante(postRes.value);
      }
    }

    void cargarCatalogos();
    return () => {
      cancelado = true;
    };
  }, [esEquipo]);

  // Cargar bandeja paginada
  const cargarBandeja = useCallback(
    async (opciones?: { silencioso?: boolean }) => {
      if (!opciones?.silencioso) {
        setCargandoBandeja(true);
      }
      setErrorBandeja(null);

      try {
        const respuesta = esEquipo
          ? await listarBandejaConsultasEquipo({
              estado: filtroEstado,
              tipoReferencia: filtroTipo,
              programaId: filtroProgramaId,
              pagina,
              tamanoPagina: TAMANO_PAGINA,
            })
          : await listarMisConsultas({
              estado: filtroEstado,
              tipoReferencia: filtroTipo,
              pagina,
              tamanoPagina: TAMANO_PAGINA,
            });

        const elementos = respuesta.elementos ?? [];
        setBandeja(elementos);
        setTotalRegistros(respuesta.totalRegistros ?? elementos.length);
        setTotalPaginas(Math.max(1, respuesta.totalPaginas ?? 1));

        setConsultaSeleccionadaId((prev) => {
          if (prev && elementos.some((e) => e.id === prev)) {
            return prev;
          }
          if (!prev && elementos[0]) {
            return elementos[0].id;
          }
          return prev;
        });
      } catch (error) {
        setErrorBandeja(error);
      } finally {
        if (!opciones?.silencioso) {
          setCargandoBandeja(false);
        }
      }
    },
    [esEquipo, filtroEstado, filtroProgramaId, filtroTipo, pagina],
  );

  useEffect(() => {
    void cargarBandeja();
  }, [cargarBandeja]);

  // Cargar detalle de consulta seleccionada
  const cargarDetalle = useCallback(
    async (consultaId: string, opciones?: { silencioso?: boolean }) => {
      if (!opciones?.silencioso) {
        setCargandoDetalle(true);
      }
      setErrorDetalle(null);

      try {
        const data = esEquipo
          ? await obtenerConsultaEquipo(consultaId)
          : await obtenerMiConsulta(consultaId);

        setDetalle((prev) => {
          if (prev && prev.id === data.id && data.mensajes.length === 0 && prev.mensajes.length > 0) {
            return { ...data, mensajes: prev.mensajes };
          }
          return {
            ...data,
            mensajes: fusionarMensajesSinDuplicados([], data.mensajes),
          };
        });
      } catch (error) {
        setErrorDetalle(error);
      } finally {
        if (!opciones?.silencioso) {
          setCargandoDetalle(false);
        }
      }
    },
    [esEquipo],
  );

  useEffect(() => {
    if (!consultaSeleccionadaId) {
      setDetalle(null);
      return;
    }
    setErrorAccion(null);
    setEsConflictoVersion(false);
    setMensajeExito(null);
    void cargarDetalle(consultaSeleccionadaId);
  }, [cargarDetalle, consultaSeleccionadaId]);

  // Sincronización REST al reconectar (equipo recarga su endpoint autorizado para evitar 403)
  const sincronizarDespuesDeReconexion = useCallback(
    async (consultaId: string) => {
      if (esEquipo) {
        await cargarDetalle(consultaId, { silencioso: true });
        return;
      }

      try {
        const res = await sincronizarMensajesConsulta(consultaId, {
          despuesDeFechaUtc: ultimoMensajeRef.current.fechaEnvioUtc,
          despuesDeMensajeId: ultimoMensajeRef.current.id,
        });

        setDetalle((prev) => {
          if (!prev || prev.id !== res.consultaId) {
            return prev;
          }
          return {
            ...prev,
            estado: res.estadoActual,
            version: Math.max(prev.version, res.version),
            mensajes: fusionarMensajesSinDuplicados(prev.mensajes, res.mensajes),
          };
        });

        setBandeja((prev) =>
          prev.map((item) =>
            item.id === res.consultaId
              ? {
                  ...item,
                  estado: res.estadoActual,
                  version: Math.max(item.version, res.version),
                }
              : item,
          ),
        );
      } catch {
        // Si falla la sincronización incremental, recargar detalle completo silenciosamente
        void cargarDetalle(consultaId, { silencioso: true });
      }
    },
    [cargarDetalle, esEquipo],
  );

  // Aplicación de eventos recibidos en tiempo real
  const aplicarMensajeRecibido = useCallback((mensaje: MensajeConsultaDto) => {
    setDetalle((prev) => {
      if (!prev || prev.id !== mensaje.consultaId) {
        return prev;
      }
      return {
        ...prev,
        fechaUltimoMensajeUtc: mensaje.fechaEnvioUtc,
        mensajes: fusionarMensajesSinDuplicados(prev.mensajes, [mensaje]),
      };
    });

    setBandeja((prev) =>
      prev.map((item) =>
        item.id === mensaje.consultaId
          ? { ...item, fechaUltimoMensajeUtc: mensaje.fechaEnvioUtc }
          : item,
      ),
    );
  }, []);

  const aplicarEstadoActualizado = useCallback(
    (evento: EstadoConsultaActualizadoDto) => {
      setDetalle((prev) => {
        if (!prev || prev.id !== evento.consultaId) {
          return prev;
        }
        return {
          ...prev,
          estado: evento.estadoActual,
          version: Math.max(prev.version, evento.version),
          fechaUltimoMensajeUtc: evento.fechaActualizacionUtc,
        };
      });

      setBandeja((prev) =>
        prev.map((item) =>
          item.id === evento.consultaId
            ? {
                ...item,
                estado: evento.estadoActual,
                version: Math.max(item.version, evento.version),
                fechaUltimoMensajeUtc: evento.fechaActualizacionUtc,
              }
            : item,
        ),
      );

      // Si otro operador cerró el hilo, recargar detalle para mostrar la nota interna de cierre
      if (esEquipo && evento.estadoActual === "CERRADA") {
        void cargarDetalle(evento.consultaId, { silencioso: true });
      }
    },
    [cargarDetalle, esEquipo],
  );

  // Ciclo de vida de la conexión en tiempo real (diferido para evitar abortar negociación en Strict Mode)
  useEffect(() => {
    let montado = true;
    let conexionLocal: HubConnection | null = null;
    let promesaInicio: Promise<void> | null = null;

    const timerId = window.setTimeout(() => {
      if (!montado) {
        return;
      }

      const connection = crearConexionConsultasHub({
        onMensajeRecibido: aplicarMensajeRecibido,
        onEstadoConsultaActualizado: aplicarEstadoActualizado,
        onCambioEstadoConexion: (nuevoEstado) => {
          if (montado) {
            setEstadoConexion(nuevoEstado);
          }
        },
        onReconnected: () => {
          const activaId = consultaActivaRef.current;
          const conn = conexionRef.current;
          if (activaId && conn && estaConexionActiva(conn)) {
            void unirseAConsultaHub(conn, activaId)
              .catch(() => undefined)
              .finally(() => {
                void sincronizarDespuesDeReconexion(activaId);
              });
          }
        },
      });

      conexionLocal = connection;
      conexionRef.current = connection;
      if (!connection) {
        return;
      }

      setEstadoConexion("conectando");
      promesaInicio = connection
        .start()
        .then(async () => {
          if (!montado) return;
          setEstadoConexion("en_vivo");
          const activaId = consultaActivaRef.current;
          if (activaId) {
            await unirseAConsultaHub(connection, activaId).catch(() => undefined);
          }
        })
        .catch(() => {
          if (montado) {
            setEstadoConexion("respaldo");
          }
        });
    }, 0);

    return () => {
      montado = false;
      window.clearTimeout(timerId);
      conexionRef.current = null;
      if (conexionLocal) {
        const aDetener = conexionLocal;
        void (promesaInicio ?? Promise.resolve()).finally(() => {
          void aDetener.stop().catch(() => undefined);
        });
      }
    };
  }, [aplicarEstadoActualizado, aplicarMensajeRecibido, sincronizarDespuesDeReconexion]);

  // Refresco silencioso periódico de la bandeja para detectar hilos nuevos sin recargar la página
  useEffect(() => {
    const intervaloId = window.setInterval(() => {
      if (document.visibilityState === "visible") {
        void cargarBandeja({ silencioso: true });
      }
    }, 20000);

    const manejarFocus = () => {
      void cargarBandeja({ silencioso: true });
    };
    window.addEventListener("focus", manejarFocus);

    return () => {
      window.clearInterval(intervaloId);
      window.removeEventListener("focus", manejarFocus);
    };
  }, [cargarBandeja]);

  // Suscripción al grupo de la consulta activa
  useEffect(() => {
    const conn = conexionRef.current;
    if (!conn || !estaConexionActiva(conn) || !consultaSeleccionadaId) {
      return undefined;
    }

    let cancelado = false;
    void unirseAConsultaHub(conn, consultaSeleccionadaId).catch(() => undefined);

    return () => {
      if (!cancelado && estaConexionActiva(conn)) {
        void salirDeConsultaHub(conn, consultaSeleccionadaId).catch(() => undefined);
      }
      cancelado = true;
    };
  }, [consultaSeleccionadaId, estadoConexion]);

  function detectarConflictoVersion(error: unknown): boolean {
    if (!(error instanceof ApiProblemError)) {
      return false;
    }
    const codigo = error.codigo?.toUpperCase() ?? "";
    return (
      error.status === 409 &&
      (codigo.includes("CONCURR") ||
        codigo.includes("VERSION") ||
        error.message.toLowerCase().includes("modificad"))
    );
  }

  async function manejarEnviarMensaje(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!detalle || detalle.estado === "CERRADA") return;

    setErrorAccion(null);
    setEsConflictoVersion(false);
    setMensajeExito(null);

    const contenido = borradorMensaje.trim();
    if (!contenido) {
      setErrorAccion(new Error("Escribe un mensaje antes de enviarlo."));
      return;
    }
    if (contenido.length > LONGITUD_MAX_MENSAJE) {
      setErrorAccion(
        new Error(`El mensaje no puede superar los ${LONGITUD_MAX_MENSAJE} caracteres.`),
      );
      return;
    }

    setEnviandoMensaje(true);
    try {
      let mensajeCreado: MensajeConsultaDto | null = null;
      const conn = conexionRef.current;

      if (conn && estaConexionActiva(conn)) {
        try {
          mensajeCreado = esEquipo
            ? await responderComoEquipoHub(conn, detalle.id, contenido, detalle.version)
            : await enviarMensajeHub(conn, detalle.id, contenido);
        } catch (hubError) {
          const problemaDominio = convertirErrorHubAProblemError(hubError);
          if (problemaDominio) {
            throw problemaDominio;
          }
          // Fallo de transporte: respaldo transparente vía REST
        }
      }

      if (!mensajeCreado) {
        mensajeCreado = esEquipo
          ? await responderConsultaEquipo(detalle.id, {
              contenido,
              versionEsperada: detalle.version,
            })
          : await enviarMensajeConsulta(detalle.id, { contenido });
      }

      setBorradorMensaje("");
      aplicarMensajeRecibido(mensajeCreado);

      // Refrescar versión y estado real para mantener sincronía exacta con backend
      void cargarDetalle(detalle.id, { silencioso: true });
      void cargarBandeja({ silencioso: true });
    } catch (error) {
      setErrorAccion(error);
      setEsConflictoVersion(detectarConflictoVersion(error));
    } finally {
      setEnviandoMensaje(false);
    }
  }

  async function manejarConfirmarCierre(notaInterna: string | null) {
    if (!detalle || !esEquipo) return;
    setErrorCierre(null);
    setErrorAccion(null);
    setEsConflictoVersion(false);

    try {
      let actualizada: ConsultaDetalleEquipoDto | null = null;
      const conn = conexionRef.current;

      if (conn && estaConexionActiva(conn)) {
        try {
          actualizada = await cerrarConsultaComoEquipoHub(
            conn,
            detalle.id,
            detalle.version,
            notaInterna,
          );
        } catch (hubError) {
          const problemaDominio = convertirErrorHubAProblemError(hubError);
          if (problemaDominio) {
            throw problemaDominio;
          }
        }
      }

      if (!actualizada) {
        actualizada = await cerrarConsultaEquipo(detalle.id, {
          versionEsperada: detalle.version,
          notaInterna,
        });
      }

      setDetalle({
        ...actualizada,
        mensajes: fusionarMensajesSinDuplicados(detalle.mensajes, actualizada.mensajes),
      });
      setModalCerrarAbierto(false);
      setMensajeExito("La consulta fue cerrada definitivamente en modo solo lectura.");
      void cargarBandeja({ silencioso: true });
    } catch (error) {
      setErrorCierre(error);
      if (detectarConflictoVersion(error)) {
        setEsConflictoVersion(true);
      }
    }
  }

  async function manejarActualizarBandeja() {
    setRefrescandoBandeja(true);
    try {
      await Promise.all([
        cargarBandeja({ silencioso: true }),
        consultaSeleccionadaId
          ? cargarDetalle(consultaSeleccionadaId, { silencioso: true })
          : Promise.resolve(),
      ]);
    } finally {
      setRefrescandoBandeja(false);
    }
  }

  function manejarConsultaCreada(nueva: ConsultaDetalleDto) {
    setConsultaSeleccionadaId(nueva.id);
    setDetalle(nueva);
    setPagina(1);
    setFiltroEstado("");
    setFiltroTipo("");
    setMensajeExito("Tu consulta fue enviada correctamente. El equipo te responderá pronto.");
    void cargarBandeja({ silencioso: true });
  }

  function obtenerNombreProgramaLegible(programaId: string): string {
    return mapaProgramas.get(programaId) ?? "Programa de beca";
  }

  function renderIndicadorConexion() {
    switch (estadoConexion) {
      case "en_vivo":
        return (
          <span
            className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[#A7F3D0] bg-[#ECFDF5] px-2.5 py-0.5 text-[11px] font-semibold text-[#047857]"
            title="Los nuevos mensajes aparecerán automáticamente"
          >
            <span className="h-1.5 w-1.5 rounded-full bg-[#10B981]" />
            En vivo
          </span>
        );
      case "reconectando":
        return (
          <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[#FDE68A] bg-[#FFFBEB] px-2.5 py-0.5 text-[11px] font-semibold text-[#B45309]">
            <span className="h-1.5 w-1.5 animate-pulse rounded-full bg-[#F59E0B]" />
            Reconectando...
          </span>
        );
      case "conectando":
        return (
          <span className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-0.5 text-[11px] font-semibold text-[#64748B]">
            <span className="h-1.5 w-1.5 animate-pulse rounded-full bg-[#94A3B8]" />
            Conectando...
          </span>
        );
      default:
        return (
          <span
            className="inline-flex shrink-0 items-center gap-1.5 rounded-full border border-[#E2E8F0] bg-[#F1F5F9] px-2.5 py-0.5 text-[11px] font-semibold text-[#475569]"
            title="Los mensajes se envían y consultan de forma segura aunque no haya conexión en vivo"
          >
            <span className="h-1.5 w-1.5 rounded-full bg-[#64748B]" />
            Modo respaldo
          </span>
        );
    }
  }

  return (
    <div className="mx-auto max-w-[1380px] space-y-5">
      {/* Encabezado */}
      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            {esEquipo ? "Consultas y seguimiento" : "Mis consultas"}
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            {esEquipo
              ? "Atiende dudas contextuales de postulantes y becarios sobre sus expedientes."
              : "Envía preguntas al equipo sobre tus postulaciones o becas activas."}
          </p>
        </div>

        <div className="flex items-center gap-2.5">
          {!esEquipo && (
            <button
              type="button"
              onClick={() => setModalNuevaAbierto(true)}
              className="inline-flex h-10 items-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
            >
              <Plus className="h-4 w-4" />
              <span>Nueva consulta</span>
            </button>
          )}
        </div>
      </div>

      {Boolean(errorBandeja) && (
        <ProblemAlert
          error={humanizarErrorServidor(errorBandeja, mapaNombresErrores)}
          ocultarMetadatosTecnicos
        />
      )}

      {mensajeExito && (
        <div className="flex items-center justify-between gap-3 rounded-xl border border-[#A7F3D0] bg-[#ECFDF5] px-4 py-2.5 text-sm font-medium text-[#065F46]">
          <span className="inline-flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
            <span>{mensajeExito}</span>
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="text-xs font-semibold text-[#047857] hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      {/* Contenedor dividido 2 columnas */}
      <div className="grid min-h-[640px] grid-cols-1 overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs lg:h-[calc(100vh-230px)] lg:min-h-[600px] lg:grid-cols-[380px_1fr]">
        {/* Columna izquierda: Bandeja */}
        <aside className="flex flex-col border-b border-[#E2E8F0] bg-white lg:border-b-0 lg:border-r">
          <div className="space-y-3 border-b border-[#E2E8F0] p-4">
            <div className="flex items-center justify-between gap-2">
              <div className="flex min-w-0 items-center gap-2">
                <h2 className="truncate text-sm font-semibold text-[#0F172A]">
                  {esEquipo ? "Bandeja de consultas" : "Tus conversaciones"}
                </h2>
                <span className="shrink-0 text-xs font-medium text-[#64748B]">
                  {totalRegistros} {totalRegistros === 1 ? "hilo" : "hilos"}
                </span>
              </div>
              <button
                type="button"
                onClick={() => void manejarActualizarBandeja()}
                disabled={refrescandoBandeja || cargandoBandeja}
                title="Actualizar lista de consultas"
                aria-label="Actualizar lista de consultas"
                className="inline-flex h-7 shrink-0 items-center gap-1 rounded-md border border-[#E2E8F0] bg-white px-2 text-[11px] font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A] disabled:cursor-not-allowed disabled:opacity-60"
              >
                <RefreshCw
                  className={`h-3 w-3 ${
                    refrescandoBandeja || cargandoBandeja ? "animate-spin" : ""
                  }`}
                />
                <span>Actualizar</span>
              </button>
            </div>

            <div className="grid grid-cols-2 gap-2.5">
              <label className="block space-y-1">
                <span className="text-[11px] font-medium text-[#64748B]">Estado</span>
                <select
                  value={filtroEstado}
                  onChange={(event) => {
                    setFiltroEstado(event.target.value as EstadoConsultaCodigo | "");
                    setPagina(1);
                  }}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
                >
                  <option value="">Todos</option>
                  <option value="ABIERTA">Abierta</option>
                  <option value="RESPONDIDA">Respondida</option>
                  <option value="CERRADA">Cerrada</option>
                </select>
              </label>

              <label className="block space-y-1">
                <span className="text-[11px] font-medium text-[#64748B]">Tipo</span>
                <select
                  value={filtroTipo}
                  onChange={(event) => {
                    setFiltroTipo(event.target.value as TipoReferenciaConsultaCodigo | "");
                    setPagina(1);
                  }}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
                >
                  <option value="">Todos</option>
                  <option value="POSTULACION">Postulación</option>
                  <option value="BECA">Beca</option>
                </select>
              </label>
            </div>

            {esEquipo && (
              <label className="block space-y-1">
                <span className="text-[11px] font-medium text-[#64748B]">Programa</span>
                <select
                  value={filtroProgramaId}
                  onChange={(event) => {
                    setFiltroProgramaId(event.target.value);
                    setPagina(1);
                  }}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
                >
                  <option value="">Todos los programas</option>
                  {programas.map((prog) => (
                    <option key={prog.id} value={prog.id}>
                      {prog.nombre}
                    </option>
                  ))}
                </select>
              </label>
            )}
          </div>

          <div className="flex-1 divide-y divide-[#F1F5F9] overflow-y-auto">
            {cargandoBandeja ? (
              <div className="space-y-3 p-4">
                <Skeleton className="h-20 rounded-lg" />
                <Skeleton className="h-20 rounded-lg" />
                <Skeleton className="h-20 rounded-lg" />
              </div>
            ) : bandeja.length === 0 && Boolean(errorBandeja) ? null : bandeja.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<MessageSquare className="h-5 w-5" />}
                  title="Sin consultas para mostrar"
                  description={
                    esEquipo
                      ? "No hay hilos que coincidan con los filtros seleccionados."
                      : "Crea una consulta vinculada a tu postulación o beca cuando necesites ayuda del equipo."
                  }
                  action={
                    !esEquipo ? (
                      <button
                        type="button"
                        onClick={() => setModalNuevaAbierto(true)}
                        className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 text-xs font-semibold text-white hover:bg-[#EA580C]"
                      >
                        <Plus className="h-3.5 w-3.5" />
                        <span>Nueva consulta</span>
                      </button>
                    ) : undefined
                  }
                />
              </div>
            ) : (
              bandeja.map((item) => {
                const activa = item.id === consultaSeleccionadaId;
                const estadoMeta = obtenerEstadoConsultaMeta(item.estado);
                const tipoLabel = obtenerTipoReferenciaLabel(item.tipoReferencia);
                const programaNombre = obtenerNombreProgramaLegible(item.programaId);
                const subtituloPersona = esItemEquipo(item)
                  ? textoVisible(item.nombreSolicitante, "Solicitante")
                  : null;

                return (
                  <button
                    key={item.id}
                    type="button"
                    onClick={() => setConsultaSeleccionadaId(item.id)}
                    className={`w-full border-l-4 px-4 py-3.5 text-left transition-colors ${
                      activa
                        ? "border-l-[#F97316] bg-[#FFF7ED]"
                        : "border-l-transparent bg-white hover:bg-[#F8FAFC]"
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <p className="line-clamp-2 text-sm font-semibold text-[#0F172A]">
                        {textoVisible(item.asunto, "Consulta sobre el expediente")}
                      </p>
                      <Badge variant={estadoMeta.variant} className="shrink-0 text-[11px]">
                        {estadoMeta.label}
                      </Badge>
                    </div>

                    <div className="mt-1.5 flex items-center justify-between gap-2 text-xs text-[#64748B]">
                      <span className="truncate font-medium text-[#475569]">
                        {subtituloPersona ?? tipoLabel}
                      </span>
                      <span className="shrink-0 text-[11px] text-[#94A3B8]">
                        {formatearFechaListaConsulta(item.fechaUltimoMensajeUtc)}
                      </span>
                    </div>

                    <div className="mt-2 flex items-center gap-1.5 text-[11px]">
                      {subtituloPersona && (
                        <span className="inline-flex shrink-0 items-center rounded bg-[#F1F5F9] px-1.5 py-0.5 font-medium text-[#475569]">
                          {tipoLabel}
                        </span>
                      )}
                      <span
                        className={`truncate font-medium ${
                          activa ? "text-[#C2410C]" : "text-[#64748B]"
                        }`}
                      >
                        {programaNombre}
                      </span>
                    </div>
                  </button>
                );
              })
            )}
          </div>

          <div className="flex items-center justify-between border-t border-[#E2E8F0] bg-[#F8FAFC] px-4 py-2.5">
            <span className="text-xs font-medium text-[#64748B]">
              Página {pagina} de {totalPaginas}
            </span>
            <div className="flex items-center gap-1.5">
              <button
                type="button"
                onClick={() => setPagina((prev) => Math.max(1, prev - 1))}
                disabled={pagina <= 1 || cargandoBandeja}
                aria-label="Página anterior"
                className="inline-flex h-7 w-7 items-center justify-center rounded-md border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9] disabled:cursor-not-allowed disabled:opacity-40"
              >
                <ChevronLeft className="h-4 w-4" />
              </button>
              <button
                type="button"
                onClick={() => setPagina((prev) => Math.min(totalPaginas, prev + 1))}
                disabled={pagina >= totalPaginas || cargandoBandeja}
                aria-label="Página siguiente"
                className="inline-flex h-7 w-7 items-center justify-center rounded-md border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9] disabled:cursor-not-allowed disabled:opacity-40"
              >
                <ChevronRight className="h-4 w-4" />
              </button>
            </div>
          </div>
        </aside>

        {/* Columna derecha: Conversación */}
        <section className="flex min-w-0 flex-col bg-white">
          {!consultaSeleccionadaId ? (
            <div className="flex flex-1 items-center justify-center p-8">
              <EmptyState
                icon={<MessageSquare className="h-5 w-5" />}
                title="Selecciona una consulta"
                description="Elige una conversación de la lista para revisar el historial completo y responder en tiempo real."
              />
            </div>
          ) : cargandoDetalle ? (
            <div className="flex-1 space-y-4 p-6">
              <Skeleton className="h-14 w-3/4 rounded-lg" />
              <Skeleton className="h-20 w-2/3 rounded-xl" />
              <Skeleton className="ml-auto h-20 w-2/3 rounded-xl" />
              <Skeleton className="h-20 w-1/2 rounded-xl" />
            </div>
          ) : !detalle ? (
            <div className="space-y-4 p-6">
              <ProblemAlert
                error={humanizarErrorServidor(
                  errorDetalle ?? new Error("No se pudo cargar la conversación seleccionada."),
                  mapaNombresErrores,
                )}
                ocultarMetadatosTecnicos
              />
              <button
                type="button"
                onClick={() => void cargarDetalle(consultaSeleccionadaId)}
                className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-xs font-semibold text-[#334155] hover:bg-[#F8FAFC]"
              >
                <RefreshCw className="h-3.5 w-3.5" />
                <span>Reintentar</span>
              </button>
            </div>
          ) : (
            <>
              {/* Cabecera del hilo — estado y conexión agrupados a la derecha sin superposición */}
              <header className="flex flex-col gap-3 border-b border-[#E2E8F0] px-5 py-4 sm:flex-row sm:items-start sm:justify-between">
                <div className="min-w-0 flex-1 space-y-1.5">
                  <div className="flex flex-wrap items-center gap-2">
                    <h2 className="truncate font-display text-lg font-semibold text-[#0F172A]">
                      {textoVisible(detalle.asunto, "Consulta sobre el expediente")}
                    </h2>
                    <Badge variant={obtenerEstadoConsultaMeta(detalle.estado).variant}>
                      {obtenerEstadoConsultaMeta(detalle.estado).label}
                    </Badge>
                  </div>
                  <div className="flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-[#64748B]">
                    {esDetalleEquipo(detalle) && (
                      <>
                        <span className="font-medium text-[#334155]">
                          {textoVisible(detalle.nombreSolicitante, "Solicitante")}
                        </span>
                        <span aria-hidden="true">·</span>
                      </>
                    )}
                    <span className="inline-flex items-center rounded bg-[#F1F5F9] px-1.5 py-0.5 text-[11px] font-medium text-[#475569]">
                      {obtenerTipoReferenciaLabel(detalle.tipoReferencia)}
                    </span>
                    <span className="truncate font-medium text-[#475569]">
                      {obtenerNombreProgramaLegible(detalle.programaId)}
                    </span>
                    {!esEquipo &&
                      detalle.tipoReferencia === "POSTULACION" &&
                      mapaPostulacionesCodigo.get(detalle.referenciaId) && (
                        <>
                          <span aria-hidden="true">·</span>
                          <span className="font-medium text-[#64748B]">
                            {mapaPostulacionesCodigo.get(detalle.referenciaId)}
                          </span>
                        </>
                      )}
                  </div>
                </div>

                <div className="flex shrink-0 flex-wrap items-center gap-2">
                  {renderIndicadorConexion()}
                  <Link
                    href={construirRutaExpediente(
                      detalle.tipoReferencia,
                      detalle.referenciaId,
                      esEquipo,
                    )}
                    className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#334155] transition-colors hover:bg-[#F8FAFC]"
                  >
                    <span>Ver expediente</span>
                    <ExternalLink className="h-3.5 w-3.5 text-[#64748B]" />
                  </Link>
                  {esEquipo && detalle.estado !== "CERRADA" && (
                    <button
                      type="button"
                      onClick={() => {
                        setErrorCierre(null);
                        setModalCerrarAbierto(true);
                      }}
                      className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#334155] transition-colors hover:border-[#CBD5E1] hover:bg-[#F8FAFC]"
                    >
                      <Lock className="h-3.5 w-3.5 text-[#64748B]" />
                      <span>Cerrar consulta</span>
                    </button>
                  )}
                </div>
              </header>

              {/* Banner superior de modo solo lectura en consultas cerradas */}
              {detalle.estado === "CERRADA" && (
                <div className="border-b border-[#E2E8F0] bg-[#F8FAFC] px-5 py-3">
                  <div className="flex items-start gap-2.5 text-sm text-[#334155]">
                    <Lock className="mt-0.5 h-4 w-4 shrink-0 text-[#64748B]" />
                    <div className="space-y-1">
                      <p className="font-medium text-[#0F172A]">
                        Esta consulta está cerrada y se muestra en modo solo lectura.
                        {!esEquipo && " Si tienes una nueva inquietud, crea otra consulta."}
                      </p>
                      {esDetalleEquipo(detalle) && detalle.notaInternaCierre && (
                        <div className="rounded-lg border border-[#FDE68A] bg-[#FFFBEB] px-3 py-2 text-xs text-[#92400E]">
                          <span className="font-semibold">Nota interna de cierre (solo equipo): </span>
                          <span>{detalle.notaInternaCierre}</span>
                        </div>
                      )}
                    </div>
                  </div>
                </div>
              )}

              {/* Área de mensajes */}
              <div className="flex-1 space-y-4 overflow-y-auto px-5 py-5">
                {detalle.mensajes.length === 0 ? (
                  <p className="py-10 text-center text-sm text-[#94A3B8]">
                    Aún no hay mensajes en esta conversación.
                  </p>
                ) : (
                  detalle.mensajes.map((mensaje) => {
                    const esPropioExacto = Boolean(
                      usuarioActualId &&
                        mensaje.usuarioRemitenteId.toLowerCase() === usuarioActualId.toLowerCase(),
                    );
                    const esLadoDerecho =
                      esPropioExacto ||
                      (esEquipo
                        ? !esRolSolicitante(mensaje.rolRemitente)
                        : esRolSolicitante(mensaje.rolRemitente));

                    const nombreAutor = esPropioExacto
                      ? "Tú"
                      : esEquipo
                        ? esRolSolicitante(mensaje.rolRemitente)
                          ? esDetalleEquipo(detalle)
                            ? textoVisible(detalle.nombreSolicitante, "Solicitante")
                            : "Solicitante"
                          : "Equipo"
                        : esRolSolicitante(mensaje.rolRemitente)
                          ? "Tú"
                          : "ASCENSO";

                    const rolLegible = formatearEtiquetaRolRemitente(mensaje.rolRemitente);
                    const horaTexto = formatearFechaHoraMensaje(mensaje.fechaEnvioUtc);

                    return (
                      <div
                        key={mensaje.id}
                        className={`flex flex-col ${esLadoDerecho ? "items-end" : "items-start"}`}
                      >
                        <div
                          className={`mb-1 flex items-center gap-1.5 text-[11px] ${
                            esLadoDerecho ? "text-[#C2410C]" : "text-[#64748B]"
                          }`}
                        >
                          <span className="font-semibold">
                            {nombreAutor} · {rolLegible}
                          </span>
                          <span className="text-[#94A3B8]">{horaTexto}</span>
                        </div>
                        <div
                          className={`max-w-[82%] whitespace-pre-wrap break-words rounded-2xl px-4 py-2.5 text-sm leading-relaxed ${
                            esLadoDerecho
                              ? "rounded-tr-sm border border-[#FED7AA] bg-[#FFF7ED] text-[#0F172A]"
                              : "rounded-tl-sm bg-[#F1F5F9] text-[#0F172A]"
                          }`}
                        >
                          {textoVisible(mensaje.contenido, "Referencia del expediente")}
                        </div>
                      </div>
                    );
                  })
                )}
                <div ref={finMensajesRef} />
              </div>

              {/* Pie: compositor o aviso de conversación cerrada */}
              {detalle.estado === "CERRADA" ? (
                <footer className="flex flex-col gap-3 border-t border-[#E2E8F0] bg-[#F8FAFC] px-5 py-4 sm:flex-row sm:items-center sm:justify-between">
                  <span className="inline-flex items-center gap-2 text-xs font-medium text-[#64748B]">
                    <CheckCircle2 className="h-4 w-4 text-[#94A3B8]" />
                    <span>Esta conversación ha finalizado.</span>
                  </span>
                  {!esEquipo && (
                    <button
                      type="button"
                      onClick={() => setModalNuevaAbierto(true)}
                      className="inline-flex h-9 items-center justify-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3.5 text-xs font-semibold text-[#EA580C] transition-colors hover:bg-[#FFEDD5]"
                    >
                      <Plus className="h-3.5 w-3.5" />
                      <span>Crear nueva consulta</span>
                    </button>
                  )}
                </footer>
              ) : (
                <footer className="border-t border-[#E2E8F0] bg-white px-5 py-4">
                  {Boolean(errorAccion) && (
                    <div className="mb-3 space-y-2">
                      <ProblemAlert
                        error={humanizarErrorServidor(errorAccion, mapaNombresErrores)}
                        ocultarMetadatosTecnicos
                      />
                      {esConflictoVersion && (
                        <button
                          type="button"
                          onClick={() => {
                            setErrorAccion(null);
                            setEsConflictoVersion(false);
                            void cargarDetalle(detalle.id);
                            void cargarBandeja({ silencioso: true });
                          }}
                          className="inline-flex h-8 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#334155] hover:bg-[#F8FAFC]"
                        >
                          <RefreshCw className="h-3.5 w-3.5" />
                          <span>Actualizar conversación</span>
                        </button>
                      )}
                    </div>
                  )}

                  <form onSubmit={manejarEnviarMensaje} noValidate className="space-y-3">
                    <textarea
                      rows={3}
                      value={borradorMensaje}
                      maxLength={LONGITUD_MAX_MENSAJE}
                      onChange={(event) => setBorradorMensaje(event.target.value)}
                      onKeyDown={(event) => {
                        if (event.key === "Enter" && (event.ctrlKey || event.metaKey)) {
                          event.preventDefault();
                          event.currentTarget.form?.requestSubmit();
                        }
                      }}
                      placeholder={
                        esEquipo
                          ? "Escribe tu respuesta para el solicitante..."
                          : "Escribe tu mensaje para el equipo..."
                      }
                      className="w-full resize-none rounded-xl border border-[#E2E8F0] bg-[#FFFFFF] px-3.5 py-2.5 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none focus:ring-2 focus:ring-[#F97316]/20"
                    />
                    <div className="flex flex-col gap-2 sm:flex-row sm:items-center sm:justify-between">
                      <div className="space-y-0.5 text-[11px] text-[#64748B]">
                        <p className="font-medium text-[#94A3B8]">
                          {borradorMensaje.length} / {LONGITUD_MAX_MENSAJE}
                        </p>
                        <p>
                          {esEquipo
                            ? "Al responder, la consulta pasará a estado Respondida."
                            : detalle.estado === "RESPONDIDA"
                              ? "Al enviar este mensaje, la consulta volverá a estado Abierta."
                              : "Tu mensaje se enviará directamente al equipo asignado."}
                        </p>
                      </div>
                      <button
                        type="submit"
                        disabled={enviandoMensaje || borradorMensaje.trim().length === 0}
                        className="inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-55"
                      >
                        <Send className="h-4 w-4" />
                        <span>
                          {enviandoMensaje
                            ? "Enviando..."
                            : esEquipo
                              ? "Enviar respuesta"
                              : "Enviar mensaje"}
                        </span>
                      </button>
                    </div>
                  </form>
                </footer>
              )}
            </>
          )}
        </section>
      </div>

      {/* Modales */}
      {!esEquipo && (
        <NuevaConsultaModal
          open={modalNuevaAbierto}
          onClose={() => setModalNuevaAbierto(false)}
          onCreada={manejarConsultaCreada}
          tipoInicial={tipoInicial}
          referenciaIdInicial={referenciaIdInicial}
          postulacionesPrecargadas={postulacionesSolicitante}
          mapaProgramas={mapaProgramas}
        />
      )}

      {esEquipo && detalle && (
        <CerrarConsultaModal
          open={modalCerrarAbierto}
          onClose={() => {
            setModalCerrarAbierto(false);
            setErrorCierre(null);
          }}
          asunto={textoVisible(detalle.asunto, "Consulta sobre el expediente")}
          onConfirmar={manejarConfirmarCierre}
          errorExterno={errorCierre}
          esConflictoVersion={esConflictoVersion}
          onActualizarConversacion={() => {
            setModalCerrarAbierto(false);
            setErrorCierre(null);
            setErrorAccion(null);
            setEsConflictoVersion(false);
            void cargarDetalle(detalle.id);
            void cargarBandeja({ silencioso: true });
          }}
          mapaNombresErrores={mapaNombresErrores}
        />
      )}
    </div>
  );
}
