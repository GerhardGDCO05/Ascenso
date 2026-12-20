import type { ReactNode } from "react";

export interface KpiCardProps {
  label: string;
  value: string;
  unit?: string;
  accentColor?: "slate" | "orange" | "amber" | "blue" | "emerald";
  footer?: ReactNode;
  icon?: ReactNode;
}

const TOP_BAR_COLOR: Record<NonNullable<KpiCardProps["accentColor"]>, string> = {
  slate: "bg-[#0F172A]",
  orange: "bg-[#F97316]",
  amber: "bg-[#F59E0B]",
  blue: "bg-[#3B82F6]",
  emerald: "bg-[#10B981]",
};

const DOT_COLOR: Record<NonNullable<KpiCardProps["accentColor"]>, string> = {
  slate: "bg-[#0F172A]",
  orange: "bg-[#F97316]",
  amber: "bg-[#F59E0B]",
  blue: "bg-[#3B82F6]",
  emerald: "bg-[#10B981]",
};

export function KpiCard({
  label,
  value,
  unit,
  accentColor = "slate",
  footer,
  icon,
}: KpiCardProps) {
  return (
    <div className="relative flex flex-col justify-between overflow-hidden rounded-xl border border-[#E2E8F0] bg-white p-5 shadow-xs">
      <div className={`absolute inset-x-0 top-0 h-1 ${TOP_BAR_COLOR[accentColor]}`} />
      <div>
        <div className="flex items-start justify-between gap-2">
          <span className="flex items-center gap-2 text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
            <span className={`h-2 w-2 rounded-full ${DOT_COLOR[accentColor]}`} />
            {label}
          </span>
          {icon && <div className="shrink-0">{icon}</div>}
        </div>
        <div className="mt-3 font-display text-2xl font-bold tracking-tight text-[#0F172A] tabular-nums sm:text-[26px]">
          {value}{" "}
          {unit && <span className="font-sans text-xs font-semibold text-[#64748B]">{unit}</span>}
        </div>
      </div>
      {footer && <div className="mt-4 border-t border-[#F1F5F9] pt-3 text-xs">{footer}</div>}
    </div>
  );
}
