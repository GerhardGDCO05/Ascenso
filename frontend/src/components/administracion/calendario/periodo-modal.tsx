"use client";

import { useEffect, useState, type FormEvent } from "react";
import { Info } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  actualizarPeriodoAcademico,
  crearPeriodoAcademico,
} from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import { humanizarErrorServidor } from "@/lib/api/problem-details";

const MAPA_NOMBRES_VACIO = new Map<string, string>();

function sumarUnDiaIso(fechaIso: string): string {
  const [anioStr, mesStr, diaStr] = fechaIso.split("-");
  const anio = Number.parseInt(anioStr ?? "", 10);
  const mes = Number.parseInt(mesStr ?? "", 10);
  const dia = Number.parseInt(diaStr ?? "", 10);
  if (Number.isNaN(anio) || Number.isNaN(mes) || Number.isNaN(dia)) {
    return "2000-01-02";
  }
  const fecha = new Date(Date.UTC(anio, mes - 1, dia + 1));
  return fecha.toISOString().slice(0, 10);
}

export interface PeriodoModalProps {
  open: boolean;
  onClose: () => void;
  periodoEditar: PeriodoAcademicoDto | null;
  siguienteOrdenSugerido: number;
  onGuardado: (periodo: PeriodoAcademicoDto, fueCreacion: boolean) => void;
}

export function PeriodoModal({
  open,
  onClose,
  periodoEditar,
  siguienteOrdenSugerido,
  onGuardado,
}: PeriodoModalProps) {
  const esEdicion = periodoEditar !== null;
  const esVigente = periodoEditar?.estado === "VIGENTE";

  const [codigo, setCodigo] = useState("");
  const [nombre, setNombre] = useState("");
  const [fechaInicio, setFechaInicio] = useState("");
  const [fechaFin, setFechaFin] = useState("");
  const [motivo, setMotivo] = useState("");
  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  useEffect(() => {
    if (!open) return;

    if (periodoEditar) {
      setCodigo(periodoEditar.codigo);
      setNombre(periodoEditar.nombre);
      setFechaInicio(periodoEditar.fechaInicio);
      setFechaFin(periodoEditar.fechaFin);
      setMotivo("");
    } else {
      setCodigo("");
      setNombre("");
      setFechaInicio("");
      setFechaFin("");
      setMotivo("");
    }
    setErrorValidacion(null);
    setErrorServidor(null);
  }, [open, periodoEditar]);

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);

    const codigoLimpio = codigo.trim();
    const nombreLimpio = nombre.trim();
    const motivoLimpio = motivo.trim();

    if (!codigoLimpio) {
      setErrorValidacion("El código del periodo es obligatorio (ej. 2026-2).");
      return;
    }
    if (!nombreLimpio) {
      setErrorValidacion("El nombre descriptivo del periodo es obligatorio.");
      return;
    }
    if (!fechaInicio || !fechaFin) {
      setErrorValidacion("Las fechas de inicio y fin son obligatorias.");
      return;
    }
    if (fechaInicio >= fechaFin) {
      setErrorValidacion("La fecha de inicio debe ser estrictamente anterior a la fecha de fin.");
      return;
    }
    if (esVigente && motivoLimpio.length < 5) {
      setErrorValidacion(
        "Para modificar o extender un periodo vigente debes ingresar un motivo justificativo (mínimo 5 caracteres).",
      );
      return;
    }

    setGuardando(true);
    try {
      if (esEdicion && periodoEditar) {
        const actualizado = await actualizarPeriodoAcademico(periodoEditar.id, {
          codigo: esVigente ? periodoEditar.codigo : codigoLimpio,
          nombre: nombreLimpio,
          ordenSecuencia: periodoEditar.ordenSecuencia,
          fechaInicio: esVigente ? periodoEditar.fechaInicio : fechaInicio,
          fechaFin,
          motivo: esVigente ? motivoLimpio : motivoLimpio || null,
          version: periodoEditar.version,
        });
        onGuardado(actualizado, false);
        onClose();
      } else {
        const creado = await crearPeriodoAcademico({
          codigo: codigoLimpio,
          nombre: nombreLimpio,
          ordenSecuencia: Math.max(1, siguienteOrdenSugerido),
          fechaInicio,
          fechaFin,
        });
        onGuardado(creado, true);
        onClose();
      }
    } catch (error) {
      setErrorServidor(error);
    } finally {
      setGuardando(false);
    }
  }

  const tituloModal = !esEdicion
    ? "Nuevo Periodo Académico"
    : esVigente
      ? `Extender o actualizar periodo vigente (${periodoEditar.codigo})`
      : `Editar periodo programado (${periodoEditar.codigo})`;

  const subtituloModal = !esEdicion
    ? "Se creará en estado Programado al final de la secuencia. Se permite solapamiento de fechas con otros periodos."
    : esVigente
      ? "El código y la fecha de inicio son inmutables mientras el periodo está vigente. Toda extensión queda auditada."
      : "Puedes ajustar los datos mientras el periodo permanezca en estado Programado.";

  return (
    <Modal
      open={open}
      onClose={guardando ? () => undefined : onClose}
      title={tituloModal}
      subtitle={subtituloModal}
      eyebrow="Calendario Académico"
      maxWidthClass="max-w-xl"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-periodo-academico"
            disabled={guardando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {guardando
              ? "Guardando..."
              : !esEdicion
                ? "Crear periodo"
                : esVigente
                  ? "Guardar extensión auditada"
                  : "Guardar cambios"}
          </button>
        </>
      }
    >
      <form id="form-periodo-academico" noValidate onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs font-medium text-[#991B1B]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert
          error={humanizarErrorServidor(errorServidor, MAPA_NOMBRES_VACIO)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorServidor(null)}
        />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
          <div className="sm:col-span-1">
            <label
              htmlFor="periodo-codigo"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Código *
            </label>
            <input
              id="periodo-codigo"
              type="text"
              value={codigo}
              onChange={(e) =>
                setCodigo(e.target.value.toUpperCase().replace(/[^A-Z0-9-]/g, "").slice(0, 32))
              }
              disabled={esVigente || guardando}
              placeholder="Ej. 2026-2"
              maxLength={32}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F1F5F9] disabled:text-[#64748B]"
            />
          </div>

          <div className="sm:col-span-2">
            <label
              htmlFor="periodo-nombre"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Nombre del periodo *
            </label>
            <input
              id="periodo-nombre"
              type="text"
              value={nombre}
              onChange={(e) => setNombre(e.target.value)}
              disabled={guardando}
              placeholder="Ej. Semestre II 2026"
              maxLength={120}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
            />
          </div>
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label
              htmlFor="periodo-inicio"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Fecha de inicio *
            </label>
            <input
              id="periodo-inicio"
              type="date"
              min="2000-01-01"
              max="2100-12-31"
              value={fechaInicio}
              onChange={(e) => setFechaInicio(e.target.value)}
              disabled={esVigente || guardando}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F1F5F9] disabled:text-[#64748B]"
            />
            {esVigente && (
              <p className="mt-1 text-[11px] text-[#64748B]">
                La fecha de inicio no puede modificarse en un periodo vigente.
              </p>
            )}
          </div>

          <div>
            <label
              htmlFor="periodo-fin"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Fecha de fin *
            </label>
            <input
              id="periodo-fin"
              type="date"
              min={fechaInicio ? sumarUnDiaIso(fechaInicio) : "2000-01-02"}
              max="2100-12-31"
              value={fechaFin}
              onChange={(e) => setFechaFin(e.target.value)}
              disabled={guardando}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] tabular-nums focus:border-[#F97316] focus:outline-none disabled:opacity-60"
            />
          </div>
        </div>

        {esVigente ? (
          <div>
            <label
              htmlFor="periodo-motivo"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Motivo de la extensión / modificación *
            </label>
            <textarea
              id="periodo-motivo"
              rows={3}
              value={motivo}
              onChange={(e) => setMotivo(e.target.value)}
              disabled={guardando}
              placeholder="Ej. Prórroga solicitada por retraso en cierre de notas de la Universidad Aliada Norte."
              maxLength={500}
              className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:border-[#F97316] focus:outline-none disabled:opacity-60"
            />
          </div>
        ) : (
          <div className="flex items-start gap-2.5 rounded-lg border border-[#BFDBFE] bg-[#DBEAFE]/50 px-3.5 py-2.5 text-xs text-[#1E40AF]">
            <Info className="mt-0.5 h-4 w-4 shrink-0" />
            <p>
              Las fechas pueden solaparse con periodos contiguos para acomodar los calendarios de
              las universidades aliadas. Los periodos programados ya permiten asociar futuras
              convocatorias y renovaciones.
            </p>
          </div>
        )}
      </form>
    </Modal>
  );
}
