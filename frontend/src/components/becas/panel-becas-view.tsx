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
  PauseCircle,
  ShieldAlert,
} from "lucide-react";
import Link from "next/link";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";

const ACCESOS_PENDIENTES = [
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
    titulo: "Pausas e historial",
    descripcion: "Consulta cambios de estado y pausas de una beca.",
    icono: History,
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
    descripcion: "Prepara consultas de becas, desembolsos y renovaciones.",
    icono: BarChart3,
  },
  {
    href: "/becas/configuracion",
    titulo: "Administración",
    descripcion: "Consulta parámetros, reglas y estados de MS-BECA.",
    icono: FileCog,
  },
];

export function PanelBecasView() {
  return (
    <div className="space-y-6">
      <section className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-2 flex items-center gap-2">
            <Badge variant="primary" dot>
              MS-BECA
            </Badge>
            <span className="text-xs text-[#64748B]">Gestión operativa</span>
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
          <Clock3 className="h-4 w-4 text-[#F97316]" />
          <span>Datos operativos pendientes de conexión</span>
        </div>
      </section>

      <section aria-label="Resumen de becas" className="grid gap-4 sm:grid-cols-2 xl:grid-cols-3">
        <KpiCard
          label="Becas activas"
          value="—"
          accentColor="orange"
          icon={<ClipboardCheck className="h-5 w-5 text-[#F97316]" />}
          footer={<span className="text-[#64748B]">Requiere consulta al API de MS-BECA</span>}
        />
        <KpiCard
          label="Por renovar"
          value="—"
          accentColor="blue"
          icon={<CalendarClock className="h-5 w-5 text-[#3B82F6]" />}
          footer={<span className="text-[#64748B]">Información de próximos periodos</span>}
        />
        <KpiCard
          label="Desembolsos pendientes"
          value="—"
          accentColor="amber"
          icon={<CircleDollarSign className="h-5 w-5 text-[#F59E0B]" />}
          footer={<span className="text-[#64748B]">Calendario aún no conectado</span>}
        />
        <KpiCard
          label="Becas pausadas"
          value="—"
          accentColor="slate"
          icon={<PauseCircle className="h-5 w-5 text-[#0F172A]" />}
          footer={<span className="text-[#64748B]">Historial pendiente de integración</span>}
        />
        <KpiCard
          label="Próximas a vencer"
          value="—"
          accentColor="amber"
          icon={<CalendarClock className="h-5 w-5 text-[#F59E0B]" />}
          footer={<span className="text-[#64748B]">Requiere seguimiento operativo</span>}
        />
        <KpiCard
          label="Alertas de integración"
          value="—"
          accentColor="slate"
          icon={<ShieldAlert className="h-5 w-5 text-[#0F172A]" />}
          footer={<span className="text-[#64748B]">Errores pendientes de consulta</span>}
        />
      </section>

      <section className="grid gap-6 lg:grid-cols-[minmax(0,1.4fr)_minmax(320px,0.8fr)]">
        <div className="rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
          <div className="flex items-center justify-between border-b border-[#E2E8F0] px-5 py-4">
            <div>
              <h2 className="font-display text-lg font-semibold text-[#0F172A]">Accesos operativos</h2>
              <p className="mt-0.5 text-xs text-[#64748B]">Procesos principales de MS-BECA</p>
            </div>
            <Badge variant="neutral">En preparación</Badge>
          </div>

          <div className="grid gap-3 p-4 sm:grid-cols-2 xl:grid-cols-3">
            {ACCESOS_PENDIENTES.map(({ href, titulo, descripcion, icono: Icon }) => (
              <Link
                key={titulo}
                href={href}
                className="group rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4 transition-colors hover:border-[#FED7AA] hover:bg-[#FFF7ED]"
              >
                <div className="flex items-start justify-between gap-3">
                  <span className="flex h-9 w-9 items-center justify-center rounded-lg bg-white text-[#F97316] shadow-xs">
                    <Icon className="h-4 w-4" />
                  </span>
                  <Badge variant="neutral">Próximamente</Badge>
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
            <p className="mt-0.5 text-xs text-[#64748B]">Eventos registrados por MS-BECA</p>
          </div>
          <div className="p-4">
            <EmptyState
              icon={<FileCheck2 className="h-5 w-5" />}
              title="Todavía no hay actividad para mostrar"
              description="Esta sección se poblará cuando el panel esté conectado con los eventos y consultas de MS-BECA."
            />
          </div>
        </div>
      </section>

      <section className="flex items-start gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3.5">
        <ShieldAlert className="mt-0.5 h-5 w-5 shrink-0 text-[#D97706]" />
        <div>
          <h2 className="text-sm font-semibold text-[#92400E]">Panel visual inicial</h2>
          <p className="mt-1 text-xs leading-5 text-[#A16207]">
            La vista ya respeta el diseño institucional, pero no muestra datos ficticios. Las cifras y
            acciones se habilitarán al conectar los contratos reales de MS-BECA y sus dependencias.
          </p>
          <Link
            href="/programas"
            className="mt-2 inline-flex items-center gap-1 text-xs font-semibold text-[#B45309] underline underline-offset-2"
          >
            Ir a módulos disponibles
            <ArrowRight className="h-3.5 w-3.5" />
          </Link>
        </div>
      </section>
    </div>
  );
}
