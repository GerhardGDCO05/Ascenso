"use client";

import type { ReactNode } from "react";
import { ArrowLeft, Filter, Loader2, Search } from "lucide-react";
import Link from "next/link";
import { Badge, type BadgeVariant } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { Skeleton } from "@/components/ui/skeleton";
import type { BecaSectionConfig } from "@/components/becas/beca-section-view";
import { etiquetaCodigo } from "@/lib/api/ms-becas/catalogo";

export interface OpcionFiltroBeca {
  value: string;
  label: string;
}

export interface BecaFiltroControl {
  label: string;
  placeholder: string;
  options?: Array<string | OpcionFiltroBeca>;
  value: string;
  onChange: (value: string) => void;
  disabled?: boolean;
}

export interface BecaKpiValor {
  value?: string;
  unit?: string;
  footer?: ReactNode;
}

export interface BecaPaginacion {
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
  onChangePagina: (pagina: number) => void;
  etiquetaEntidad?: string;
}

export interface BecaAccionSecundaria {
  label: string;
  onClick: () => void;
  disabled?: boolean;
  title?: string;
}

export interface BecaSectionShellProps {
  config: BecaSectionConfig;
  kpis?: BecaKpiValor[];
  estado?: { label: string; variant?: BadgeVariant };
  filtros?: BecaFiltroControl[];
  onAplicarFiltros?: () => void;
  aplicandoFiltros?: boolean;
  accionesExtra?: BecaAccionSecundaria[];
  onAccionPrimaria?: () => void;
  accionPrimariaLabel?: string;
  accionPrimariaDeshabilitada?: boolean;
  accionPrimariaTitulo?: string;
  avisoSuperior?: ReactNode;
  avisoLista?: ReactNode;
  cargando?: boolean;
  hayRegistros?: boolean;
  mostrarEstadoVacio?: boolean;
  paginacion?: BecaPaginacion;
  descripcionTabla?: string;
  despuesTabla?: ReactNode;
  children?: ReactNode;
}

function normalizarOpcion(opcion: string | OpcionFiltroBeca): OpcionFiltroBeca {
  if (typeof opcion !== "string") {
    return opcion;
  }

  const esCodigo = /^[A-Z0-9_]+$/.test(opcion);
  return {
    value: opcion,
    label: esCodigo ? etiquetaCodigo(opcion) : opcion,
  };
}

export function BecaSectionShell({
  config,
  kpis,
  estado,
  filtros,
  onAplicarFiltros,
  aplicandoFiltros = false,
  accionesExtra = [],
  onAccionPrimaria,
  accionPrimariaLabel,
  accionPrimariaDeshabilitada = false,
  accionPrimariaTitulo,
  avisoSuperior,
  avisoLista,
  cargando = false,
  hayRegistros = true,
  mostrarEstadoVacio = true,
  paginacion,
  descripcionTabla = "Consulta y filtra información de becas",
  despuesTabla,
  children,
}: BecaSectionShellProps) {
  const badgeEstado = estado ?? {
    label: config.status,
    variant: config.statusVariant ?? "neutral",
  };
  const etiquetaAccion = accionPrimariaLabel ?? config.actionLabel;
  const accionPrimariaActiva = Boolean(onAccionPrimaria) && !accionPrimariaDeshabilitada;

  const controles =
    filtros ??
    config.filters.map((filtro) => ({
      label: filtro.label,
      placeholder: filtro.placeholder,
      options: filtro.options,
      value: "",
      onChange: () => undefined,
      disabled: true,
    }));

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

        {((etiquetaAccion && onAccionPrimaria) || accionesExtra.length > 0) && (
          <div className="flex flex-wrap items-center gap-2">
            {accionesExtra.map((accion) => (
              <button
                key={accion.label}
                type="button"
                onClick={accion.onClick}
                disabled={accion.disabled}
                title={accion.title}
                className="inline-flex h-10 shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3.5 text-sm font-semibold text-[#0F172A] shadow-xs transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
              >
                {accion.label}
              </button>
            ))}
            {etiquetaAccion && onAccionPrimaria && (
              <button
                type="button"
                onClick={onAccionPrimaria}
                disabled={!accionPrimariaActiva}
                title={accionPrimariaTitulo}
                className={
                  accionPrimariaActiva
                    ? "inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                    : "inline-flex h-10 shrink-0 cursor-not-allowed items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#94A3B8]"
                }
              >
                {etiquetaAccion}
              </button>
            )}
          </div>
        )}
      </section>

      {avisoSuperior && <div>{avisoSuperior}</div>}

      <section className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4" aria-label="Resumen de la sección">
        {config.kpis.map(({ label, accentColor, icon: Icon, footer }, indice) => {
          const override = kpis?.[indice];
          return (
            <KpiCard
              key={label}
              label={label}
              value={override?.value ?? "—"}
              unit={override?.unit}
              accentColor={accentColor}
              icon={<Icon className="h-5 w-5" />}
              footer={
                <span className="text-[#64748B]">
                  {override?.footer ?? footer}
                </span>
              }
            />
          );
        })}
      </section>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="border-b border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <div className="flex flex-col justify-between gap-3 lg:flex-row lg:items-center">
            <div>
              <h2 className="font-display text-lg font-semibold text-[#0F172A]">Registros</h2>
              <p className="mt-0.5 text-xs text-[#64748B]">{descripcionTabla}</p>
            </div>
            <Badge variant={badgeEstado.variant ?? "neutral"}>{badgeEstado.label}</Badge>
          </div>

          <div className="mt-4 flex flex-wrap items-end gap-2.5">
            {controles.map((filtro) => (
              <label
                key={filtro.label}
                className={
                  filtro.options
                    ? "min-w-[160px] flex-1 text-xs font-semibold text-[#475569]"
                    : "relative min-w-[220px] flex-[2] text-xs font-semibold text-[#475569]"
                }
              >
                {filtro.label}
                {filtro.options ? (
                  <select
                    aria-label={filtro.label}
                    value={filtro.value}
                    disabled={filtro.disabled}
                    onChange={(event) => filtro.onChange(event.target.value)}
                    className="mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-normal text-[#475569] focus:border-[#F97316] focus:outline-none disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]"
                  >
                    <option value="">{filtro.placeholder}</option>
                    {filtro.options.map((opcion) => {
                      const normalizada = normalizarOpcion(opcion);
                      return (
                        <option key={normalizada.value} value={normalizada.value}>
                          {normalizada.label}
                        </option>
                      );
                    })}
                  </select>
                ) : (
                  <>
                    <Search className="pointer-events-none absolute bottom-2.5 left-3 h-4 w-4 text-[#94A3B8]" />
                    <input
                      aria-label={filtro.label}
                      type="search"
                      value={filtro.value}
                      disabled={filtro.disabled}
                      onChange={(event) => filtro.onChange(event.target.value)}
                      placeholder={filtro.placeholder}
                      className="mt-1 h-9 w-full rounded-lg border border-[#E2E8F0] bg-white pl-9 pr-3 text-xs font-normal text-[#475569] focus:border-[#F97316] focus:outline-none disabled:bg-[#F8FAFC] disabled:text-[#94A3B8]"
                    />
                  </>
                )}
              </label>
            ))}
            <button
              type="button"
              onClick={onAplicarFiltros}
              disabled={!onAplicarFiltros || aplicandoFiltros}
              className={
                onAplicarFiltros
                  ? "inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#FED7AA] bg-[#FFF7ED] px-3 text-xs font-semibold text-[#EA580C] hover:bg-[#FFEDD5] disabled:cursor-wait disabled:opacity-60"
                  : "inline-flex h-9 cursor-not-allowed items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#94A3B8]"
              }
            >
              {aplicandoFiltros ? (
                <Loader2 className="h-3.5 w-3.5 animate-spin" />
              ) : (
                <Filter className="h-3.5 w-3.5" />
              )}
              Aplicar filtros
            </button>
          </div>
        </div>

        {avisoLista && <div className="px-4 pt-4">{avisoLista}</div>}

        {cargando ? (
          <div className="space-y-3 p-4">
            <Skeleton className="h-8 w-full" />
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
            <Skeleton className="h-12 w-full" />
          </div>
        ) : (
          <>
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
                {hayRegistros && (
                  <tbody className="divide-y divide-[#F1F5F9] text-[#475569]">{children}</tbody>
                )}
              </table>
              {!hayRegistros && mostrarEstadoVacio && (
                <div className="p-4">
                  <EmptyState
                    icon={<config.icon className="h-5 w-5" />}
                    title={config.emptyTitle}
                    description={config.emptyDescription}
                  />
                </div>
              )}
            </div>

            {paginacion && hayRegistros && (
              <Pagination
                pagina={paginacion.pagina}
                tamanoPagina={paginacion.tamanoPagina}
                totalRegistros={paginacion.totalRegistros}
                onChangePagina={paginacion.onChangePagina}
                etiquetaEntidad={paginacion.etiquetaEntidad}
              />
            )}
          </>
        )}
      </section>

      {despuesTabla}
    </div>
  );
}

/**
 * Construye controles de filtro a partir de la configuración declarativa,
 * conectando cada uno con el estado de la vista.
 */
export function crearFiltrosDesdeConfig(
  config: BecaSectionConfig,
  valores: Record<string, string>,
  onCambiar: (label: string, valor: string) => void,
  opcional: Partial<Record<string, Array<string | OpcionFiltroBeca>>> = {},
): BecaFiltroControl[] {
  return config.filters.map((filtro) => ({
    label: filtro.label,
    placeholder: filtro.placeholder,
    options: opcional[filtro.label] ?? filtro.options,
    value: valores[filtro.label] ?? "",
    onChange: (valor) => onCambiar(filtro.label, valor),
  }));
}
