import type { ReactNode } from "react";

export type BadgeVariant =
  | "neutral"
  | "primary"
  | "success"
  | "warning"
  | "danger"
  | "info"
  | "dark";

const VARIANTES: Record<BadgeVariant, string> = {
  neutral: "bg-[#F1F5F9] text-[#475569] border-[#E2E8F0]",
  primary: "bg-[#FFF7ED] text-[#EA580C] border-[#FED7AA]",
  success: "bg-[#DCFCE7] text-[#166534] border-[#BBF7D0]",
  warning: "bg-[#FEF3C7] text-[#92400E] border-[#FDE68A]",
  danger: "bg-[#FEE2E2] text-[#B91C1C] border-[#FECACA]",
  info: "bg-[#DBEAFE] text-[#1E40AF] border-[#BFDBFE]",
  dark: "bg-[#0F172A] text-white border-[#0F172A]",
};

export interface BadgeProps {
  variant?: BadgeVariant;
  dot?: boolean;
  className?: string;
  children: ReactNode;
}

const DOT_COLORS: Record<BadgeVariant, string> = {
  neutral: "bg-[#64748B]",
  primary: "bg-[#F97316]",
  success: "bg-[#16A34A]",
  warning: "bg-[#D97706]",
  danger: "bg-[#DC2626]",
  info: "bg-[#2563EB]",
  dark: "bg-white",
};

export function Badge({ variant = "neutral", dot = false, className = "", children }: BadgeProps) {
  return (
    <span
      className={`inline-flex items-center gap-1.5 whitespace-nowrap rounded-full border px-2.5 py-0.5 text-[11px] font-semibold tracking-wide ${VARIANTES[variant]} ${className}`}
    >
      {dot && <span className={`h-1.5 w-1.5 rounded-full ${DOT_COLORS[variant]}`} />}
      {children}
    </span>
  );
}
