"use client";

export interface PaginationProps {
  pagina: number;
  tamanoPagina: number;
  totalRegistros: number;
  onChangePagina: (nuevaPagina: number) => void;
  etiquetaEntidad?: string;
}

export function Pagination({
  pagina,
  tamanoPagina,
  totalRegistros,
  onChangePagina,
  etiquetaEntidad = "registros",
}: PaginationProps) {
  const totalPaginas = Math.max(1, Math.ceil(totalRegistros / Math.max(1, tamanoPagina)));
  const inicio = totalRegistros === 0 ? 0 : (pagina - 1) * tamanoPagina + 1;
  const fin = Math.min(totalRegistros, pagina * tamanoPagina);

  return (
    <div className="flex flex-col items-center justify-between gap-3 border-t border-[#E2E8F0] px-4 py-3.5 sm:flex-row">
      <span className="text-xs text-[#64748B]">
        Mostrando <strong className="font-semibold text-[#0F172A]">{inicio}–{fin}</strong> de{" "}
        <strong className="font-semibold text-[#0F172A]">{totalRegistros}</strong> {etiquetaEntidad}
      </span>

      <div className="flex items-center gap-2">
        <button
          type="button"
          disabled={pagina <= 1}
          onClick={() => onChangePagina(pagina - 1)}
          className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-45"
        >
          Anterior
        </button>
        <span className="px-2 text-xs font-semibold text-[#0F172A] tabular-nums">
          {pagina} / {totalPaginas}
        </span>
        <button
          type="button"
          disabled={pagina >= totalPaginas}
          onClick={() => onChangePagina(pagina + 1)}
          className="rounded-lg border border-[#E2E8F0] bg-white px-3 py-1.5 text-xs font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-45"
        >
          Siguiente
        </button>
      </div>
    </div>
  );
}
