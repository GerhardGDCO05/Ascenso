import type { LucideIcon } from "lucide-react";
import {
  ArrowLeft,
  ArrowRight,
  Filter,
  Search,
} from "lucide-react";
import Link from "next/link";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";

export interface BecaFilter {
  label: string;
  placeholder: string;
  options?: string[];
}

export interface BecaKpi {
  label: string;
  accentColor: "slate" | "orange" | "amber" | "blue" | "emerald";
  icon: LucideIcon;
  footer: string;
}

export interface BecaSectionConfig {
  label: string;
  title: string;
  description: string;
  icon: LucideIcon;
  status: string;
  statusVariant?: BadgeVariant;
  filters: BecaFilter[];
  columns: string[];
  emptyTitle: string;
  emptyDescription: string;
  kpis: BecaKpi[];
  actionLabel?: string;
}

interface BecaSectionViewProps {
  config: BecaSectionConfig;
}

export function BecaSectionView({ config }: BecaSectionViewProps) {
  return (
    <div className="space-y-6">
      <Link
        href="/becas"
        className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#EA580C] hover:underline"
      >
        <ArrowLeft className="h-3.5 w-3.5" />
        Volver al panel de becas
      </Link>

      <section className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-2 flex items-center gap-2">
            <Badge variant="primary" dot>
              {config.label}
            </Badge>
            <span className="text-xs text-[#64748B]">Gestión de becas</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            {config.title}
          </h1>
          <p className="mt-1 max-w-3xl text-sm leading-6 text-[#475569]">{config.description}</p>
        </div>

        {config.actionLabel && (
          <button
            type="button"
            disabled
            className="inline-flex h-10 shrink-0 cursor-not-allowed items-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#94A3B8]"
            title="Disponible cuando se conecten las consultas de becas"
          >
            <ArrowRight className="h-4 w-4" />
            {config.actionLabel}
          </button>
        )}
      </section>

      <section className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4" aria-label="Resumen de la sección">
        {config.kpis.map(({ label, accentColor, icon: Icon, footer }) => (
          <KpiCard
            key={label}
            label={label}
            value="—"
            accentColor={accentColor}
            icon={<Icon className="h-5 w-5" />}
            footer={<span className="text-[#64748B]">{footer}</span>}
          />
        ))}
      </section>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="border-b border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <div className="flex flex-col justify-between gap-3 lg:flex-row lg:items-center">
            <div>
              <h2 className="font-display text-lg font-semibold text-[#0F172A]">Registros</h2>
              <p className="mt-0.5 text-xs text-[#64748B]">Consulta y filtra información de becas</p>
            </div>
            <Badge variant={config.statusVariant ?? "neutral"}>{config.status}</Badge>
          </div>

          <div className="mt-4 flex flex-wrap items-end gap-2.5">
            {config.filters.map((filter) =>
              filter.options ? (
                <label key={filter.label} className="min-w-[160px] flex-1 text-xs font-semibold text-[#475569]">
                  {filter.label}
                  <select
                    aria-label={filter.label}
                    defaultValue=""
                    className="mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-normal text-[#475569] focus:border-[#F97316] focus:outline-none"
                  >
                    <option value="">{filter.placeholder}</option>
                    {filter.options.map((option) => (
                      <option key={option} value={option}>
                        {option}
                      </option>
                    ))}
                  </select>
                </label>
              ) : (
                <label key={filter.label} className="relative min-w-[220px] flex-[2] text-xs font-semibold text-[#475569]">
                  {filter.label}
                  <Search className="pointer-events-none absolute bottom-2.5 left-3 h-4 w-4 text-[#94A3B8]" />
                  <input
                    aria-label={filter.label}
                    type="search"
                    placeholder={filter.placeholder}
                    className="mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-xs font-normal text-[#475569] focus:border-[#F97316] focus:outline-none"
                  />
                </label>
              ),
            )}
            <button
              type="button"
              disabled
              className="inline-flex h-9 cursor-not-allowed items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#94A3B8]"
            >
              <Filter className="h-3.5 w-3.5" />
              Aplicar filtros
            </button>
          </div>
        </div>

        <div className="overflow-x-auto">
          <table className="min-w-full text-left text-xs">
            <thead className="border-b border-[#E2E8F0] bg-white text-[11px] uppercase tracking-wide text-[#64748B]">
              <tr>
                {config.columns.map((column) => (
                  <th key={column} className="whitespace-nowrap px-4 py-3 font-bold">
                    {column}
                  </th>
                ))}
              </tr>
            </thead>
          </table>
          <div className="p-4">
            <EmptyState
              icon={<config.icon className="h-5 w-5" />}
              title={config.emptyTitle}
              description={config.emptyDescription}
            />
          </div>
        </div>
      </section>

    </div>
  );
}
