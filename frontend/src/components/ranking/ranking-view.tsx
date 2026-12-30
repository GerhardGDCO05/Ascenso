"use client";

import { referenciaRuta } from "@/lib/referencia-ruta";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import {
  CheckCircle2,
  ClipboardCheck,
  Eye,
  ListOrdered,
  ShieldAlert,
  Trophy,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { EYEBROW_EVALUACION_COMITE } from "@/components/evaluacion/etiquetas-dominio";
import { EvaluacionSubnav } from "@/components/evaluacion/evaluacion-subnav";
import { SelectorConvocatoria } from "@/components/evaluacion/selector-convocatoria";
import { SelectorPrograma } from "@/components/evaluacion/selector-programa";
import {
  formatearNombreUsuarioInterno,
  registrarNombreEnDirectorioMemoria,
  useDirectorioUsuarios,
} from "@/components/evaluacion/use-directorio-usuarios";
import { ConsolidacionTab } from "@/components/ranking/consolidacion-tab";
import { ListaEsperaTab } from "@/components/ranking/lista-espera-tab";
import { RankingCorteTab } from "@/components/ranking/ranking-corte-tab";
import { normalizarTabRanking, type TabRanking } from "@/components/ranking/ranking-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Skeleton } from "@/components/ui/skeleton";
import {
  cargarConvocatoriasAuxiliares,
  cargarProgramasAuxiliares,
} from "@/lib/api/ms-pos/catalogos-auxiliares.service";
import { listarPostulacionesEquipo } from "@/lib/api/ms-pos/revision-postulaciones.service";
import type {
  ConvocatoriaAuxiliarOption,
  ProgramaAuxiliarOption,
} from "@/lib/api/ms-pos/types";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { tieneAlgunPermiso, tienePermiso } from "@/lib/auth/permissions";

const PERMISOS_ACCESO_RANKING = [
  "evaluaciones:leer_resultados",
  "evaluaciones:consolidar",
] as const;
const PERMISO_CONSOLIDAR = "evaluaciones:consolidar";
const PERMISOS_ACCESO_RUBRICAS = ["rubricas:gestionar", "evaluaciones:calificar"] as const;
const PERMISOS_ACCESO_COMITES = ["comites:gestionar", "asignaciones:autorizar_excepcion"] as const;
const PERMISOS_ACCESO_EVALUACIONES = ["evaluaciones:calificar", "comites:gestionar"] as const;
const PERMISOS_ACCESO_CONFLICTOS = ["conflictos_interes:gestionar", "comites:gestionar"] as const;

export interface RankingViewProps {
  initialProgramaId?: string;
  initialConvocatoriaId?: string;
  initialTab?: string;
}

interface SubtabDefinicion {
  id: TabRanking;
  label: string;
  icon: typeof ClipboardCheck;
}

const SUBTABS_RANKING: readonly SubtabDefinicion[] = [
  {
    id: "consolidacion",
    label: "1. Consolidación y Discrepancias",
    icon: ClipboardCheck,
  },
  {
    id: "ranking",
    label: "2. Ranking, Corte y Empates",
    icon: Trophy,
  },
  {
    id: "lista-espera",
    label: "3. Lista de Espera",
    icon: ListOrdered,
  },
];

export function RankingView({
  initialProgramaId,
  initialConvocatoriaId,
  initialTab,
}: RankingViewProps) {
  const { data: session, status } = useSession();
  const permissions = session?.user?.permissions ?? [];
  const usuarioActualId = session?.user?.id ?? null;
  const usuarioActualNombre = session?.user?.name ?? null;

  const puedeAcceder = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_RANKING);
  const puedeConsolidar = tienePermiso(permissions, PERMISO_CONSOLIDAR);
  const esSoloLectura = status !== "loading" && puedeAcceder && !puedeConsolidar;

  const puedeAccederRubricas = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_RUBRICAS);
  const puedeAccederComites = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_COMITES);
  const puedeAccederEvaluaciones = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_EVALUACIONES);
  const puedeAccederConflictos = tieneAlgunPermiso(permissions, PERMISOS_ACCESO_CONFLICTOS);

  const [programaId, setProgramaId] = useState(() => initialProgramaId?.trim() ?? "");
  const [convocatoriaId, setConvocatoriaId] = useState(() => initialConvocatoriaId?.trim() ?? "");
  const [tabActiva, setTabActiva] = useState<TabRanking>(() => normalizarTabRanking(initialTab));

  const [programas, setProgramas] = useState<ProgramaAuxiliarOption[]>([]);
  const [convocatorias, setConvocatorias] = useState<ConvocatoriaAuxiliarOption[]>([]);
  const [cargandoCatalogos, setCargandoCatalogos] = useState(true);
  const [codigosPostulacion, setCodigosPostulacion] = useState<ReadonlyMap<string, string>>(
    () => new Map(),
  );
  const [avisoGlobal, setAvisoGlobal] = useState<string | null>(null);
  const [versionPostConfirmacion, setVersionPostConfirmacion] = useState(0);

  const solicitudCodigosRef = useRef(0);

  const { usuarios, obtenerNombrePorSubjectId } = useDirectorioUsuarios({
    habilitado: status !== "loading" && puedeAcceder,
  });

  useEffect(() => {
    registrarNombreEnDirectorioMemoria(usuarioActualId, usuarioActualNombre);
  }, [usuarioActualId, usuarioActualNombre]);

  const nombresPorUsuarioId = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const usuario of usuarios) {
      mapa.set(usuario.id.trim().toLowerCase(), formatearNombreUsuarioInterno(usuario));
    }
    return mapa;
  }, [usuarios]);

  const resolverNombreActor = useCallback(
    (usuarioId?: string | null): string | null => {
      if (!usuarioId || !usuarioId.trim()) {
        return null;
      }
      const porSubject = obtenerNombrePorSubjectId(usuarioId);
      if (porSubject) {
        return porSubject;
      }
      return nombresPorUsuarioId.get(usuarioId.trim().toLowerCase()) ?? null;
    },
    [obtenerNombrePorSubjectId, nombresPorUsuarioId],
  );

  // Sincronización bidireccional de query params (?programaId&convocatoriaId&tab)
  // sin alterar convocatoriaId en el montaje inicial.
  useEffect(() => {
    if (typeof window === "undefined") {
      return;
    }

    const params = new URLSearchParams();
    if (programaId.trim()) {
      params.set("programaId", referenciaRuta(programaId.trim()));
    }
    if (convocatoriaId.trim()) {
      params.set("convocatoriaId", referenciaRuta(convocatoriaId.trim()));
    }
    params.set("tab", tabActiva);

    const queryString = params.toString();
    const nuevaUrl = queryString ? `/ranking?${queryString}` : "/ranking";
    const actual = `${window.location.pathname}${window.location.search}`;
    if (actual !== nuevaUrl) {
      window.history.replaceState(null, "", nuevaUrl);
    }
  }, [programaId, convocatoriaId, tabActiva]);

  useEffect(() => {
    if (status === "loading") {
      return;
    }

    if (!puedeAcceder) {
      setCargandoCatalogos(false);
      return;
    }

    let cancelado = false;
    setCargandoCatalogos(true);
    Promise.all([cargarProgramasAuxiliares(), cargarConvocatoriasAuxiliares()])
      .then(([listaProgramas, listaConvocatorias]) => {
        if (!cancelado) {
          setProgramas(listaProgramas);
          setConvocatorias(listaConvocatorias);
        }
      })
      .catch(() => {
        // Los selectores informan si no se pudo cargar el catálogo.
      })
      .finally(() => {
        if (!cancelado) {
          setCargandoCatalogos(false);
        }
      });

    return () => {
      cancelado = true;
    };
  }, [status, puedeAcceder]);

  // Hidratación best-effort del diccionario postulacionId -> codigoPostulacion descartando toda PII.
  useEffect(() => {
    if (status === "loading" || !puedeAcceder || !esGuidValido(convocatoriaId)) {
      setCodigosPostulacion(new Map());
      return;
    }

    const controller = new AbortController();
    const solicitudId = ++solicitudCodigosRef.current;

    listarPostulacionesEquipo(
      {
        convocatoriaId: convocatoriaId.trim(),
        pagina: 1,
        tamanioPagina: 100,
      },
      controller.signal,
    )
      .then((respuesta) => {
        if (controller.signal.aborted || solicitudCodigosRef.current !== solicitudId) {
          return;
        }
        const diccionario = new Map<string, string>();
        for (const elemento of respuesta.elementos) {
          if (elemento.id && elemento.codigoPostulacion) {
            diccionario.set(elemento.id.trim().toLowerCase(), elemento.codigoPostulacion);
          }
        }
        setCodigosPostulacion(diccionario);
      })
      .catch(() => {
        if (!controller.signal.aborted && solicitudCodigosRef.current === solicitudId) {
          setCodigosPostulacion(new Map());
        }
      });

    return () => {
      controller.abort();
    };
  }, [status, puedeAcceder, convocatoriaId]);

  function manejarCambioPrograma(nuevoProgramaId: string) {
    const limpio = nuevoProgramaId.trim();
    setProgramaId(limpio);
    if (limpio !== programaId.trim()) {
      setConvocatoriaId("");
    }
  }

  function manejarCambioConvocatoria(
    nuevaConvocatoriaId: string,
    convocatoria: ConvocatoriaAuxiliarOption | null,
  ) {
    setConvocatoriaId(nuevaConvocatoriaId.trim());
    if (convocatoria?.programaBecaId && !programaId.trim()) {
      setProgramaId(convocatoria.programaBecaId);
    }
  }

  const convocatoriaValida = esGuidValido(convocatoriaId);

  return (
    <div className="space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-end sm:justify-between">
        <div>
          <span className="text-[11px] font-bold uppercase tracking-wider text-[#EA580C]">
            {EYEBROW_EVALUACION_COMITE}
          </span>
          <div className="mt-1 flex flex-wrap items-center gap-2.5">
            <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
              Ranking y Selección
            </h1>
            {esSoloLectura && (
              <Badge variant="info">
                <Eye className="h-3 w-3" />
                Solo consulta
              </Badge>
            )}
          </div>
          <p className="mt-1 text-sm text-[#475569]">
            Consolida puntuaciones definitivas, revisa discrepancias, evalúa el corte por cupo y
            presupuesto y gestiona la lista de espera de cada convocatoria.
          </p>
        </div>
      </div>

      <EvaluacionSubnav />

      {status !== "loading" && !puedeAcceder && (
        <div
          role="alert"
          className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-sm text-[#92400E]"
        >
          <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
          <div className="space-y-2">
            <p className="font-semibold">Acceso restringido a Ranking y Selección</p>
            <p className="text-xs leading-relaxed">
              Tu cuenta no cuenta actualmente con permisos habilitados para consultar resultados
              consolidados, el ranking de postulantes ni la lista de espera.
            </p>
            <div className="flex flex-wrap gap-2 pt-1">
              {puedeAccederRubricas && (
                <Link
                  href="/rubricas"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Rúbricas de Evaluación
                </Link>
              )}
              {puedeAccederComites && (
                <Link
                  href="/comites"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Comités y Asignaciones
                </Link>
              )}
              {puedeAccederEvaluaciones && (
                <Link
                  href="/evaluaciones"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Evaluaciones
                </Link>
              )}
              {puedeAccederConflictos && (
                <Link
                  href="/conflictos-interes"
                  className="inline-flex items-center gap-1.5 rounded-lg border border-[#F59E0B] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] transition-colors hover:bg-[#FFFBEB]"
                >
                  Ir a Conflictos de Interés
                </Link>
              )}
            </div>
          </div>
        </div>
      )}

      {avisoGlobal && (
        <div className="flex items-center justify-between gap-3 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534]">
          <span className="flex items-center gap-2 font-medium">
            <CheckCircle2 className="h-4 w-4 shrink-0 text-[#10B981]" />
            {avisoGlobal}
          </span>
          <button
            type="button"
            onClick={() => setAvisoGlobal(null)}
            className="text-xs font-semibold text-[#166534] hover:underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <PermissionGate anyOf={PERMISOS_ACCESO_RANKING}>
        <div className="space-y-6">
          {esSoloLectura && (
            <div className="flex items-start gap-2.5 rounded-xl border border-[#DBEAFE] bg-[#EFF6FF] px-4 py-3 text-xs text-[#1E40AF]">
              <Eye className="mt-0.5 h-4 w-4 shrink-0 text-[#2563EB]" />
              <span>
                Visualizas este módulo en <strong>modo de solo consulta</strong>. Puedes revisar
                resultados consolidados, evaluaciones definitivas, el corte del ranking y la lista
                de espera, sin acciones de modificación habilitadas.
              </span>
            </div>
          )}

          <section className="rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
            {cargandoCatalogos ? (
              <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                <div className="space-y-2">
                  <Skeleton className="h-4 w-40" />
                  <Skeleton className="h-10 w-full rounded-lg" />
                </div>
                <div className="space-y-2">
                  <Skeleton className="h-4 w-44" />
                  <Skeleton className="h-10 w-full rounded-lg" />
                </div>
              </div>
            ) : (
              <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                <SelectorPrograma
                  programas={programas}
                  valorId={programaId}
                  textoOpcional="Opcional para filtrar convocatorias"
                  onCambiar={(nuevoId) => manejarCambioPrograma(nuevoId)}
                />
                <SelectorConvocatoria
                  convocatorias={convocatorias}
                  programaBecaId={programaId || undefined}
                  valorId={convocatoriaId}
                  obligatorio
                  onCambiar={manejarCambioConvocatoria}
                />
              </div>
            )}
          </section>

          {!convocatoriaValida ? (
            <EmptyState
              icon={<Trophy className="h-5 w-5" />}
              title="Selecciona una Convocatoria para comenzar"
              description="Elige un Programa de Beca y una Convocatoria en el selector superior para consultar la consolidación, el ranking y la lista de espera."
            />
          ) : (
            <>
              <div
                role="tablist"
                aria-label="Secciones de Ranking y Selección"
                className="flex flex-wrap items-center gap-2 rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xs"
              >
                {SUBTABS_RANKING.map(({ id, label, icon: Icon }) => {
                  const activa = tabActiva === id;
                  return (
                    <button
                      key={id}
                      type="button"
                      role="tab"
                      aria-selected={activa}
                      onClick={() => setTabActiva(id)}
                      className={`inline-flex items-center gap-2 rounded-lg px-3.5 py-2 text-xs transition-colors sm:text-sm ${
                        activa
                          ? "border border-[#FED7AA] bg-[#FFF7ED] font-semibold text-[#EA580C] shadow-2xs"
                          : "border border-transparent font-medium text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                      }`}
                    >
                      <Icon className="h-4 w-4 shrink-0" />
                      <span>{label}</span>
                    </button>
                  );
                })}
              </div>

              {tabActiva === "consolidacion" ? (
                <ConsolidacionTab
                  key={convocatoriaId}
                  convocatoriaId={convocatoriaId}
                  codigosPostulacion={codigosPostulacion}
                  resolverNombreActor={resolverNombreActor}
                  onNotificarExito={(mensaje) => setAvisoGlobal(mensaje)}
                  versionRefrescoExterno={versionPostConfirmacion}
                />
              ) : tabActiva === "ranking" ? (
                <RankingCorteTab
                  key={convocatoriaId}
                  convocatoriaId={convocatoriaId}
                  codigosPostulacion={codigosPostulacion}
                  resolverNombreActor={resolverNombreActor}
                  onNotificarExito={(mensaje) => setAvisoGlobal(mensaje)}
                  onRankingConfirmado={() => setVersionPostConfirmacion((prev) => prev + 1)}
                  onIrAConsolidacion={() => setTabActiva("consolidacion")}
                />
              ) : (
                <ListaEsperaTab
                  key={convocatoriaId}
                  convocatoriaId={convocatoriaId}
                  puedeConsolidar={puedeConsolidar}
                  codigosPostulacion={codigosPostulacion}
                  resolverNombreActor={resolverNombreActor}
                  onNotificarExito={(mensaje) => setAvisoGlobal(mensaje)}
                  onLimpiarAvisoGlobal={() => setAvisoGlobal(null)}
                  versionRefrescoExterno={versionPostConfirmacion}
                />
              )}
            </>
          )}
        </div>
      </PermissionGate>
    </div>
  );
}
