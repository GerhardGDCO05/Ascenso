"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import {
  ArrowRight,
  Archive,
  BarChart3,
  CalendarClock,
  CircleDollarSign,
  ClipboardCheck,
  Clock3,
  FileCog,
  FileCheck2,
  History,
  Loader2,
  PauseCircle,
  RefreshCw,
  ShieldAlert,
} from "lucide-react";
import Link from "next/link";
import {
  AvisoPendienteContrato,
  AvisoRolBeca,
} from "@/components/becas/campos-beca";
import { usePermisosBeca } from "@/components/becas/beca-session";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { formatearFechaHora } from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
} from "@/lib/api/ms-becas/http";
import { obtenerPanelBecas } from "@/lib/api/ms-becas/panel.service";
import type { PanelBecasDto } from "@/lib/api/ms-becas/types";

const ACCESOS_OPERATIVOS = [
  {
    href: "/becas/ofertas",
    titulo: "Ofertas de beca",
    descripcion: "Consulta ofertas, cupos, condiciones y estados de emisión.",
    icono: Archive,
  },
  {
    href: "/becas/otorgamiento",
    titulo: "Otorgamiento",
    descripcion: "Revisa postulaciones adjudicables y emite ofertas de beca.",
    icono: ClipboardCheck,
  },
  {
    href: "/becas/otorgadas",
    titulo: "Becas otorgadas",
    descripcion: "Consulta la cartera, sus condiciones y el estado de cada beca.",
    icono: FileCheck2,
  },
  {
    href: "/becas/desembolsos",
    titulo: "Desembolsos",
    descripcion: "Consulta el calendario y el estado de los desembolsos.",
    icono: CircleDollarSign,
  },
  {
    href: "/becas/renovaciones",
    titulo: "Renovaciones",
    descripcion: "Da seguimiento a becas que requieren un nuevo periodo.",
    icono: CalendarClock,
  },
  {
    href: "/becas/pausas",
    titulo: "Pausas y reactivaciones",
    descripcion: "Gestiona solicitudes de pausa, evidencias y reactivación.",
    icono: PauseCircle,
  },
  {
    href: "/becas/historial",
    titulo: "Historial de beca",
    descripcion: "Revisa la línea de tiempo de eventos y decisiones.",
    icono: History,
  },
  {
    href: "/becas/reportes",
    titulo: "Reportes",
    descripcion: "Consulta reportes operativos y seguimiento académico.",
    icono: BarChart3,
  },
  {
    href: "/becas/configuracion",
    titulo: "Administración",
    descripcion: "Consulta parámetros, reglas y estados de las becas.",
    icono: FileCog,
  },
];

export function PanelBecasView() {
  const router = useRouter();
  const { cargandoSesion, esUsuarioExternoPortal, puedeAccederPanelBecas } = usePermisosBeca();
  const [panel, setPanel] = useState<PanelBecasDto | null>(null);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      router.replace("/mis-becas");
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

  const cargarPanel = useCallback(async () => {
    if (cargandoSesion || esUsuarioExternoPortal || !puedeAccederPanelBecas) {
      setCargando(false);
      return;
    }
    setCargando(true);
    setError(null);
    try {
      const data = await obtenerPanelBecas();
      setPanel(data);
    } catch (err) {
      setPanel(null);
      setError(errorVisibleBeca(err));
    } finally {
      setCargando(false);
    }
  }, [cargandoSesion, esUsuarioExternoPortal, puedeAccederPanelBecas]);

  useEffect(() => {
    void cargarPanel();
  }, [cargarPanel]);

  const consultaPendiente = esErrorConsultaPendiente(error);
  const servicioNoDisponible = esErrorServicioNoDisponible(error);
  const kpis = panel?.kpis;

  const valorKpi = useCallback(
    (valor: number | undefined) => {
      if (cargando || consultaPendiente || typeof valor !== "number") return "—";
      return String(valor);
    },
    [cargando, consultaPendiente],
  );

  const actividad = useMemo(
    () => (Array.isArray(panel?.actividadReciente) ? panel.actividadReciente : []),
    [panel],
  );

  const textoEstadoCabecera = useMemo(() => {
    if (cargando) return "Consultando resumen de becas...";
    if (panel) return "Resumen actualizado con información del servicio";
    if (consultaPendiente) return "Datos operativos pendientes de conexión";
    return "No fue posible actualizar el resumen";
  }, [cargando, panel, consultaPendiente]);

  if (!cargandoSesion && !puedeAccederPanelBecas) {
    return (
      <div className="mx-auto max-w-2xl py-8">
        <AvisoRolBeca mensaje="No cuentas con permisos para acceder al Panel de Becas administrativo." />
      </div>
    );
  }

  return (
    <div className="space-y-6">
      <section className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-2 flex items-center gap-2">
            <Badge variant="primary" dot>
              Gestión de becas
            </Badge>
            <span className="text-xs text-[#64748B]">Otorgamiento y seguimiento</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Panel de Becas
          </h1>
          <p className="mt-1 max-w-2xl text-sm text-[#475569]">
            Consulta el estado general de las becas y accede a los procesos de otorgamiento,
            desembolso, renovación y seguimiento.
          </p>
        </div>

        <div className="flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-xs text-[#64748B] shadow-xs">
          {cargando ? (
            <Loader2 className="h-4 w-4 animate-spin text-[#F97316]" />
          ) : panel ? (
            <RefreshCw className="h-4 w-4 text-[#16A34A]" />
          ) : (
            <Clock3 className="h-4 w-4 text-[#F97316]" />
          )}
          <span>{textoEstadoCabecera}</span>
        </div>
      </section>

      {Boolean(error) && consultaPendiente && (
        <AvisoPendienteContrato
          titulo={
            servicioNoDisponible
              ? "El resumen operativo no está disponible en este momento"
              : "Resumen operativo pendiente de contrato"
          }
          descripcion={
            servicioNoDisponible
              ? "No se pudo conectar con el servicio de becas. Las consultas de detalle y las operaciones seguirán disponibles cuando el servicio responda; no se muestran cifras estimadas."
              : "El servicio de becas aún no publica el resumen consolidado del panel. Las vistas de detalle y las operaciones por identificador ya están conectadas; mientras tanto no se muestran cifras ficticias."
          }
          onReintentar={() => void cargarPanel()}
          reintentando={cargando}
        />
      )}

      {Boolean(error) && !consultaPendiente && (
        <ProblemAlert error={error} onDismiss={() => setError(null)} />
      )}

      {!error && panel && (
        <AvisoRolBeca
          mensaje={
            panel.kpis.actualizadoEn
              ? `Información actualizada al ${formatearFechaHora(panel.kpis.actualizadoEn)}.`
              : "Información consolidada obtenida del servicio de becas."
          }
        />
      )}

      <section aria-label="Resumen de becas" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        <KpiCard
          label="Becas activas"
          value={valorKpi(kpis?.becasActivas)}
          accentColor="orange"
          icon={<ClipboardCheck className="h-5 w-5 text-[#F97316]" />}
          footer={
            <span className="text-[#64748B]">
              {panel ? "Becas vigentes en el servicio" : "Se habilitará con las consultas de becas"}
            </span>
          }
        />
        <KpiCard
          label="Por renovar"
          value={valorKpi(kpis?.porRenovar)}
          accentColor="blue"
          icon={<CalendarClock className="h-5 w-5 text-[#3B82F6]" />}
          footer={
            <span className="text-[#64748B]">
              {panel ? "Renovaciones próximas" : "Información de próximos periodos"}
            </span>
          }
        />
        <KpiCard
          label="Desembolsos pendientes"
          value={valorKpi(kpis?.desembolsosPendientes)}
          accentColor="amber"
          icon={<CircleDollarSign className="h-5 w-5 text-[#F59E0B]" />}
          footer={
            <span className="text-[#64748B]">
              {panel ? "Cuotas pendientes de confirmación" : "Calendario aún no conectado"}
            </span>
          }
        />
        <KpiCard
          label="Becas pausadas"
          value={valorKpi(kpis?.becasPausadas)}
          accentColor="slate"
          icon={<PauseCircle className="h-5 w-5 text-[#0F172A]" />}
          footer={
            <span className="text-[#64748B]">
              {panel ? "Pausas y aplazamientos vigentes" : "Historial pendiente de integración"}
            </span>
          }
        />
        <KpiCard
          label="Próximas a vencer"
          value={valorKpi(kpis?.proximasAVencer)}
          accentColor="amber"
          icon={<CalendarClock className="h-5 w-5 text-[#F59E0B]" />}
          footer={
            <span className="text-[#64748B]">
              {panel ? "Requieren seguimiento operativo" : "Requiere seguimiento operativo"}
            </span>
          }
        />
        <KpiCard
          label="Alertas de integración"
          value={valorKpi(kpis?.alertasIntegracion)}
          accentColor="slate"
          icon={<ShieldAlert className="h-5 w-5 text-[#0F172A]" />}
          footer={
            <span className="text-[#64748B]">
              {panel ? "Eventos que requieren atención" : "Errores pendientes de consulta"}
            </span>
          }
        />
      </section>

      <section className="grid gap-6 lg:grid-cols-[minmax(0,1.4fr)_minmax(320px,0.8fr)]">
        <div className="rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          <div className="flex items-center justify-between border-b border-[#E2E8F0] px-5 py-4">
            <div>
              <h2 className="font-display text-lg font-semibold text-[#0F172A]">Accesos operativos</h2>
              <p className="mt-0.5 text-xs text-[#64748B]">Procesos principales de becas</p>
            </div>
            <Badge variant="info">Módulos integrados</Badge>
          </div>

          <div className="grid gap-3 p-4 sm:grid-cols-2 xl:grid-cols-3">
            {ACCESOS_OPERATIVOS.map(({ href, titulo, descripcion, icono: Icon }) => (
              <Link
                key={href}
                href={href}
                className="group rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 transition-colors hover:border-[#FED7AA] hover:bg-[#FFF7ED]"
              >
                <div className="flex items-start justify-between gap-3">
                  <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-white text-[#F97316] shadow-xs">
                    <Icon className="h-4 w-4" />
                  </span>
                  <Badge variant="success">Disponible</Badge>
                </div>
                <h3 className="mt-4 text-sm font-semibold text-[#0F172A]">{titulo}</h3>
                <p className="mt-1 text-xs leading-5 text-[#64748B]">{descripcion}</p>
                <span className="mt-3 inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] opacity-70">
                  Ver módulo
                  <ArrowRight className="h-3.5 w-3.5 transition-transform group-hover:translate-x-0.5" />
                </span>
              </Link>
            ))}
          </div>
        </div>

        <div className="rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          <div className="border-b border-[#E2E8F0] px-5 py-4">
            <h2 className="font-display text-lg font-semibold text-[#0F172A]">Actividad reciente</h2>
            <p className="mt-0.5 text-xs text-[#64748B]">Eventos registrados en las becas</p>
          </div>
          <div className="p-4">
            {cargando ? (
              <div className="space-y-2">
                <div className="h-14 animate-pulse rounded-lg bg-[#F1F5F9]" />
                <div className="h-14 animate-pulse rounded-lg bg-[#F1F5F9]" />
              </div>
            ) : actividad.length > 0 ? (
              <ul className="space-y-2">
                {actividad.slice(0, 6).map((evento) => (
                  <li
                    key={evento.historialId}
                    className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs"
                  >
                    <div className="flex items-center justify-between gap-2">
                      <span className="font-semibold text-[#0F172A]">
                        {textoVisibleBeca(evento.tipoEvento)}
                      </span>
                      <span className="shrink-0 text-[11px] text-[#64748B]">
                        {formatearFechaHora(evento.fecha)}
                      </span>
                    </div>
                    <p className="mt-1 leading-5 text-[#475569]">
                      {textoVisibleBeca(evento.descripcion)}
                    </p>
                    {(evento.codigoBeca || evento.actor) && (
                      <p className="mt-1 text-[11px] text-[#64748B]">
                        {[evento.codigoBeca, textoVisibleBeca(evento.actor)]
                          .filter(Boolean)
                          .join(" · ")}
                      </p>
                    )}
                  </li>
                ))}
              </ul>
            ) : (
              <EmptyState
                icon={<FileCheck2 className="h-5 w-5" />}
                title="Todavía no hay actividad para mostrar"
                description={
                  panel
                    ? "El servicio no reportó eventos recientes de becas."
                    : "Esta sección se poblará cuando el panel esté conectado con los eventos y consultas de becas."
                }
              />
            )}
          </div>
        </div>
      </section>

      {!panel && (
        <section className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3.5">
          <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
          <div>
            <h2 className="text-sm font-semibold text-[#92400E]">Panel visual sin datos ficticios</h2>
            <p className="mt-1 text-xs leading-5 text-[#A16207]">
              Las vistas de otorgamiento, desembolsos, renovaciones, pausas, historial y seguimiento
              académico ya consultan el servicio de becas por identificador. Las cifras consolidadas
              se habilitarán cuando el servicio publique el resumen del panel.
            </p>
            <Link
              href="/becas/otorgadas"
              className="mt-2 inline-flex items-center gap-1 text-xs font-semibold text-[#B45309] underline underline-offset-2"
            >
              Consultar una beca por identificador
              <ArrowRight className="h-3.5 w-3.5" />
            </Link>
          </div>
        </section>
      )}
    </div>
  );
}
