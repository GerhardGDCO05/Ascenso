"use client";

import { useEffect, useState } from "react";
import { PermissionGate } from "@/components/auth/permission-gate";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { configurarCriteriosElegibilidad } from "@/lib/api/ms-prg/programas.service";
import type {
  ConsecuenciaIncumplimiento,
  FrecuenciaReporteAcademico,
  ProgramaBecaDetalleDto,
  UniversidadDetalleDto,
} from "@/lib/api/ms-prg/types";

export interface ProgramaPasoElegibilidadProps {
  programa: ProgramaBecaDetalleDto;
  universidades: UniversidadDetalleDto[];
  onActualizado: (actualizado: ProgramaBecaDetalleDto, mensaje: string) => void;
}

export function ProgramaPasoElegibilidad({
  programa,
  universidades,
  onActualizado,
}: ProgramaPasoElegibilidadProps) {
  const [promedioMinimoIngreso, setPromedioMinimoIngreso] = useState("16");
  const [edadMinima, setEdadMinima] = useState("16");
  const [edadMaxima, setEdadMaxima] = useState("24");
  const [topeIngresoFamiliarMensual, setTopeIngresoFamiliarMensual] = useState("800");
  const [universidadesIds, setUniversidadesIds] = useState<string[]>([]);
  const [carrerasIds, setCarrerasIds] = useState<string[]>([]);

  const [promedioMinimoRenovacion, setPromedioMinimoRenovacion] = useState("15");
  const [margenRiesgoPromedio, setMargenRiesgoPromedio] = useState("1");
  const [materiasMinimasAprobadas, setMateriasMinimasAprobadas] = useState("4");
  const [maximoMateriasReprobadas, setMaximoMateriasReprobadas] = useState("1");
  const [horasServicioPorPeriodo, setHorasServicioPorPeriodo] = useState("30");
  const [duracionMaximaPausaPeriodos, setDuracionMaximaPausaPeriodos] = useState("1");
  const [frecuenciaReportes, setFrecuenciaReportes] =
    useState<FrecuenciaReporteAcademico>("SEMESTRAL");
  const [consecuenciaIncumplimiento, setConsecuenciaIncumplimiento] =
    useState<ConsecuenciaIncumplimiento>("SUSPENSION");
  const [permiteRenovacionTardiaExcepcional, setPermiteRenovacionTardiaExcepcional] =
    useState(false);

  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    setError(null);
    const crit = programa.criteriosElegibilidad;
    if (crit) {
      setPromedioMinimoIngreso(String(crit.promedioMinimoIngreso));
      setEdadMinima(String(crit.edadMinima));
      setEdadMaxima(String(crit.edadMaxima));
      setTopeIngresoFamiliarMensual(String(crit.topeIngresoFamiliarMensual));
      setUniversidadesIds(crit.universidadesElegiblesIds);
      setCarrerasIds(crit.carrerasElegiblesIds);
    }

    const perm = programa.condicionesPermanencia;
    if (perm) {
      setPromedioMinimoRenovacion(String(perm.promedioMinimoRenovacion));
      setMargenRiesgoPromedio(String(perm.margenRiesgoPromedio));
      setMateriasMinimasAprobadas(String(perm.materiasMinimasAprobadas));
      setMaximoMateriasReprobadas(String(perm.maximoMateriasReprobadas));
      setHorasServicioPorPeriodo(String(perm.horasServicioPorPeriodo));
      setDuracionMaximaPausaPeriodos(String(perm.duracionMaximaPausaPeriodos));
      if (
        perm.frecuenciaReportes === "SEMESTRAL" ||
        perm.frecuenciaReportes === "TRIMESTRAL" ||
        perm.frecuenciaReportes === "ANUAL"
      ) {
        setFrecuenciaReportes(perm.frecuenciaReportes);
      }
      if (
        perm.consecuenciaIncumplimiento === "LLAMADO_ATENCION" ||
        perm.consecuenciaIncumplimiento === "SUSPENSION" ||
        perm.consecuenciaIncumplimiento === "REVOCACION"
      ) {
        setConsecuenciaIncumplimiento(perm.consecuenciaIncumplimiento);
      }
      setPermiteRenovacionTardiaExcepcional(perm.permiteRenovacionTardiaExcepcional);
    }
  }, [programa]);

  function alternarId(actuales: string[], id: string, setter: (ids: string[]) => void) {
    if (actuales.includes(id)) {
      setter(actuales.filter((x) => x !== id));
    } else {
      setter([...actuales, id]);
    }
  }

  const carrerasDisponibles = universidades
    .filter((u) => universidadesIds.length === 0 || universidadesIds.includes(u.id))
    .flatMap((u) =>
      u.carreras.map((c) => ({
        id: c.id,
        etiqueta: `${u.codigoInstitucional} · ${c.nombre}`,
      })),
    );

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
    setGuardando(true);

    try {
      const actualizado = await configurarCriteriosElegibilidad(programa.id, {
        criteriosElegibilidad: {
          promedioMinimoIngreso: Number.parseFloat(promedioMinimoIngreso) || 0,
          edadMinima: Number.parseInt(edadMinima, 10) || 0,
          edadMaxima: Number.parseInt(edadMaxima, 10) || 0,
          topeIngresoFamiliarMensual: Number.parseFloat(topeIngresoFamiliarMensual) || 0,
          universidadesElegiblesIds: universidadesIds,
          carrerasElegiblesIds: carrerasIds,
        },
        condicionesPermanencia: {
          promedioMinimoRenovacion: Number.parseFloat(promedioMinimoRenovacion) || 0,
          materiasMinimasAprobadas: Number.parseInt(materiasMinimasAprobadas, 10) || 0,
          maximoMateriasReprobadas: Number.parseInt(maximoMateriasReprobadas, 10) || 0,
          horasServicioPorPeriodo: Number.parseInt(horasServicioPorPeriodo, 10) || 0,
          frecuenciaReportes,
          consecuenciaIncumplimiento,
          margenRiesgoPromedio: Number.parseFloat(margenRiesgoPromedio) || 0,
          duracionMaximaPausaPeriodos: Number.parseInt(duracionMaximaPausaPeriodos, 10) || 0,
          permiteRenovacionTardiaExcepcional,
        },
      });
      onActualizado(
        actualizado,
        `Elegibilidad y permanencia guardadas. Estado actual: ${actualizado.estado}.`,
      );
    } catch (err) {
      setError(err);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <PermissionGate
      permission="programas:editar"
      fallback={
        <div className="rounded-xl border border-[#FDE68A] bg-[#FEF3C7] p-4 text-xs text-[#92400E]">
          Tu perfil no cuenta con permiso para actualizar criterios de elegibilidad y permanencia.
        </div>
      }
    >
      <form
        onSubmit={manejarSubmit}
        className="space-y-5 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-5"
      >
        <ProblemAlert error={error} onDismiss={() => setError(null)} />

        <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
          <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-white p-5">
            <h3 className="font-display text-sm font-bold text-[#0F172A]">
              Criterios de Elegibilidad
            </h3>
            <div className="grid grid-cols-2 gap-3 text-xs">
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Promedio Mín. Ingreso
                </label>
                <input
                  type="number"
                  min="0"
                  max="20"
                  step="0.01"
                  required
                  value={promedioMinimoIngreso}
                  onChange={(e) => setPromedioMinimoIngreso(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Tope Ingreso Familiar (USD)
                </label>
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  required
                  value={topeIngresoFamiliarMensual}
                  onChange={(e) => setTopeIngresoFamiliarMensual(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">Edad Mínima</label>
                <input
                  type="number"
                  min="0"
                  required
                  value={edadMinima}
                  onChange={(e) => setEdadMinima(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">Edad Máxima</label>
                <input
                  type="number"
                  min="0"
                  required
                  value={edadMaxima}
                  onChange={(e) => setEdadMaxima(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
            </div>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-[#475569]">Universidades Elegibles</p>
              <div className="flex flex-wrap gap-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-2.5">
                {universidades.length === 0 ? (
                  <span className="text-xs text-[#64748B]">Sin universidades cargadas.</span>
                ) : (
                  universidades.map((u) => {
                    const sel = universidadesIds.includes(u.id);
                    return (
                      <button
                        key={u.id}
                        type="button"
                        onClick={() => alternarId(universidadesIds, u.id, setUniversidadesIds)}
                        className={`rounded-full border px-2.5 py-1 text-xs font-semibold transition-colors ${
                          sel
                            ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                            : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9]"
                        }`}
                      >
                        {u.codigoInstitucional}
                      </button>
                    );
                  })
                )}
              </div>
            </div>

            <div className="space-y-1.5">
              <p className="text-xs font-medium text-[#475569]">Carreras Elegibles</p>
              <div className="flex max-h-36 flex-wrap gap-1.5 overflow-y-auto rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-2.5">
                {carrerasDisponibles.length === 0 ? (
                  <span className="text-xs text-[#64748B]">
                    Sin carreras disponibles para la selección actual.
                  </span>
                ) : (
                  carrerasDisponibles.map((c) => {
                    const sel = carrerasIds.includes(c.id);
                    return (
                      <button
                        key={c.id}
                        type="button"
                        onClick={() => alternarId(carrerasIds, c.id, setCarrerasIds)}
                        className={`rounded-full border px-2.5 py-1 text-[11px] font-semibold transition-colors ${
                          sel
                            ? "border-[#FDE68A] bg-[#FEF3C7] text-[#92400E]"
                            : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F1F5F9]"
                        }`}
                      >
                        {c.etiqueta}
                      </button>
                    );
                  })
                )}
              </div>
            </div>
          </div>

          <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-white p-5">
            <h3 className="font-display text-sm font-bold text-[#0F172A]">
              Condiciones de Permanencia
            </h3>
            <div className="grid grid-cols-2 gap-3 text-xs">
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Promedio Mín. Renovación
                </label>
                <input
                  type="number"
                  min="0"
                  max="20"
                  step="0.01"
                  required
                  value={promedioMinimoRenovacion}
                  onChange={(e) => setPromedioMinimoRenovacion(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Margen Riesgo Promedio
                </label>
                <input
                  type="number"
                  min="0"
                  step="0.01"
                  required
                  value={margenRiesgoPromedio}
                  onChange={(e) => setMargenRiesgoPromedio(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Materias Mín. Aprobadas
                </label>
                <input
                  type="number"
                  min="0"
                  required
                  value={materiasMinimasAprobadas}
                  onChange={(e) => setMateriasMinimasAprobadas(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Máx. Materias Reprobadas
                </label>
                <input
                  type="number"
                  min="0"
                  required
                  value={maximoMateriasReprobadas}
                  onChange={(e) => setMaximoMateriasReprobadas(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Horas Servicio / Período
                </label>
                <input
                  type="number"
                  min="0"
                  required
                  value={horasServicioPorPeriodo}
                  onChange={(e) => setHorasServicioPorPeriodo(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Máx. Pausa (períodos)
                </label>
                <input
                  type="number"
                  min="0"
                  required
                  value={duracionMaximaPausaPeriodos}
                  onChange={(e) => setDuracionMaximaPausaPeriodos(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 tabular-nums focus:border-[#F97316] focus:outline-none"
                />
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Frecuencia Reportes
                </label>
                <select
                  value={frecuenciaReportes}
                  onChange={(e) =>
                    setFrecuenciaReportes(e.target.value as FrecuenciaReporteAcademico)
                  }
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 focus:border-[#F97316] focus:outline-none"
                >
                  <option value="SEMESTRAL">SEMESTRAL</option>
                  <option value="TRIMESTRAL">TRIMESTRAL</option>
                  <option value="ANUAL">ANUAL</option>
                </select>
              </div>
              <div>
                <label className="mb-1 block font-medium text-[#475569]">
                  Consecuencia Incumplimiento
                </label>
                <select
                  value={consecuenciaIncumplimiento}
                  onChange={(e) =>
                    setConsecuenciaIncumplimiento(e.target.value as ConsecuenciaIncumplimiento)
                  }
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 focus:border-[#F97316] focus:outline-none"
                >
                  <option value="LLAMADO_ATENCION">LLAMADO_ATENCION</option>
                  <option value="SUSPENSION">SUSPENSION</option>
                  <option value="REVOCACION">REVOCACION</option>
                </select>
              </div>
            </div>

            <label className="flex cursor-pointer items-center justify-between gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3 text-xs">
              <span className="font-medium text-[#0F172A]">
                Permitir renovación tardía excepcional
              </span>
              <input
                type="checkbox"
                checked={permiteRenovacionTardiaExcepcional}
                onChange={(e) => setPermiteRenovacionTardiaExcepcional(e.target.checked)}
                className="h-4 w-4 accent-[#F97316]"
              />
            </label>
          </div>
        </div>

        <div className="flex justify-end">
          <button
            type="submit"
            disabled={guardando}
            className="h-10 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-70"
          >
            {guardando ? "Guardando..." : "Guardar elegibilidad y permanencia"}
          </button>
        </div>
      </form>
    </PermissionGate>
  );
}
