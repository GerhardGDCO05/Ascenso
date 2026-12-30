"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState, type ReactNode } from "react";
import {
  CheckCircle2,
  Download,
  Fingerprint,
  KeyRound,
  Link2,
  RefreshCw,
  ScrollText,
  ShieldAlert,
  ShieldCheck,
  UserRound,
  X,
} from "lucide-react";
import { AuditoriaSubnav } from "@/components/auditoria/auditoria-subnav";
import {
  abreviar,
  etiquetaAccion,
  finDiaCaracas,
  formatearFechaHora,
  humanizarCodigo,
  inicioDiaCaracas,
  varianteAccion,
} from "@/components/auditoria/auditoria-utils";
import { Badge } from "@/components/ui/badge";
import { Drawer } from "@/components/ui/drawer";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { buscarRegistrosAuditoria, verificarIntegridadBitacora } from "@/lib/api/ms-aud/auditoria.service";
import type { RegistroAuditoriaDto, ResultadoIntegridadCadenaDto } from "@/lib/api/ms-aud/types";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import { formatearNombreRol } from "@/lib/auth/token";
import { consultarProgramas } from "@/lib/api/ms-prg/programas.service";
import type { ProgramaBecaResumenDto } from "@/lib/api/ms-prg/types";

const TAMANO_PAGINA = 20;

/** Filtro que se fija desde una fila de la tabla, sin escribir identificadores a mano. */
interface FiltroContextual {
  campo: "postulanteId" | "becaId" | "usuarioAutorId";
  valor: string;
  etiqueta: string;
}

const CLASE_INPUT =
  "h-10 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] focus:border-[#F97316] focus:outline-none";

/**
 * HU-35B (`RF-35`): la Dirección busca en la bitácora inmutable de decisiones y verifica
 * la integridad de la cadena SHA-256. Solo lectura: no hay acciones de edición ni borrado.
 */
export function BitacoraView() {
  const [registros, setRegistros] = useState<RegistroAuditoriaDto[]>([]);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [pagina, setPagina] = useState(1);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<unknown>(null);

  const [desde, setDesde] = useState("");
  const [hasta, setHasta] = useState("");
  const [programaId, setProgramaId] = useState("");
  const [filtrosContextuales, setFiltrosContextuales] = useState<FiltroContextual[]>([]);

  const [programas, setProgramas] = useState<ProgramaBecaResumenDto[]>([]);
  const [catalogoProgramasDisponible, setCatalogoProgramasDisponible] = useState(true);

  const [integridad, setIntegridad] = useState<ResultadoIntegridadCadenaDto | null>(null);
  const [verificando, setVerificando] = useState(false);
  const [errorIntegridad, setErrorIntegridad] = useState<unknown>(null);

  const [seleccionado, setSeleccionado] = useState<RegistroAuditoriaDto | null>(null);

  const rangoInvalido = Boolean(desde && hasta && desde > hasta);

  const nombresProgramas = useMemo(
    () => new Map(programas.map((p) => [p.id, `${p.codigo} · ${p.nombre}`])),
    [programas],
  );

  useEffect(() => {
    let cancelado = false;
    consultarProgramas({ pagina: 1, tamanoPagina: 100 })
      .then((respuesta) => {
        if (cancelado) return;
        setProgramas(respuesta.items);
        setCatalogoProgramasDisponible(true);
      })
      .catch(() => {
        if (!cancelado) setCatalogoProgramasDisponible(false);
      });
    return () => {
      cancelado = true;
    };
  }, []);

  const cargarRegistros = useCallback(
    async (signal?: AbortSignal) => {
      if (rangoInvalido) {
        setRegistros([]);
        setTotalRegistros(0);
        setCargando(false);
        return;
      }

      setCargando(true);
      setError(null);
      const contextual = Object.fromEntries(filtrosContextuales.map((f) => [f.campo, f.valor]));
      try {
        const respuesta = await buscarRegistrosAuditoria(
          {
            desde: inicioDiaCaracas(desde),
            hasta: finDiaCaracas(hasta),
            programaId: programaId || null,
            ...contextual,
            pagina,
            tamanoPagina: TAMANO_PAGINA,
          },
          signal,
        );
        setRegistros(respuesta.elementos);
        setTotalRegistros(respuesta.totalElementos);
      } catch (e) {
        if (signal?.aborted) return;
        setError(e);
        setRegistros([]);
        setTotalRegistros(0);
      } finally {
        if (!signal?.aborted) setCargando(false);
      }
    },
    [desde, hasta, programaId, filtrosContextuales, pagina, rangoInvalido],
  );

  useEffect(() => {
    const controlador = new AbortController();
    void cargarRegistros(controlador.signal);
    return () => controlador.abort();
  }, [cargarRegistros]);

  const verificarIntegridad = useCallback(async () => {
    setVerificando(true);
    setErrorIntegridad(null);
    try {
      setIntegridad(await verificarIntegridadBitacora());
    } catch (e) {
      setErrorIntegridad(e);
    } finally {
      setVerificando(false);
    }
  }, []);

  const conOtpEnPagina = registros.filter((r) => r.operacionCriticaConOtp).length;
  const responsablesEnPagina = new Set(registros.map((r) => r.usuarioAutorId)).size;

  function fijarFiltro(filtro: FiltroContextual) {
    setPagina(1);
    setSeleccionado(null);
    setFiltrosContextuales((actuales) => [...actuales.filter((f) => f.campo !== filtro.campo), filtro]);
  }

  function quitarFiltro(campo: FiltroContextual["campo"]) {
    setPagina(1);
    setFiltrosContextuales((actuales) => actuales.filter((f) => f.campo !== campo));
  }

  function limpiarFiltros() {
    setPagina(1);
    setDesde("");
    setHasta("");
    setProgramaId("");
    setFiltrosContextuales([]);
  }

  const hayFiltros = Boolean(desde || hasta || programaId || filtrosContextuales.length > 0);

  function exportarCsv() {
    descargarCsv(
      `bitacora-auditoria-pagina-${pagina}.csv`,
      [
        "Secuencia",
        "Fecha y hora",
        "Acción",
        "Entidad",
        "Estado anterior",
        "Estado nuevo",
        "Responsable",
        "Rol",
        "Motivo",
        "Microservicio",
        "Con OTP",
        "Hash SHA-256",
      ],
      registros.map((r) => [
        r.secuencia,
        formatearFechaHora(r.fechaHoraExacta),
        etiquetaAccion(r.tipoAccion),
        humanizarCodigo(r.entidadAfectada),
        r.estadoAnterior ?? "",
        r.estadoNuevo,
        textoVisible(r.nombreAutor) || referenciaVisible(r.usuarioAutorId, "Responsable"),
        formatearNombreRol(r.rolAutor),
        humanizarCodigo(r.motivoJustificado),
        r.microservicioOrigen,
        r.operacionCriticaConOtp ? "Sí" : "No",
        r.hashRegistro,
      ]),
    );
  }

  return (
    <div className="space-y-6">
      <AuditoriaSubnav />

      <div className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Auditoría y Trazabilidad</Badge>
            <span className="text-xs text-[#64748B]">Bitácora inmutable de decisiones</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Bitácora de Decisiones
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Quién decidió qué, cuándo y con qué justificación. Los registros no se pueden editar ni borrar.
          </p>
        </div>

        <div className="flex shrink-0 flex-wrap items-center gap-2.5">
          <button
            type="button"
            onClick={exportarCsv}
            disabled={registros.length === 0}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:cursor-not-allowed disabled:opacity-50"
          >
            <Download className="h-4 w-4 text-[#475569]" />
            <span>Exportar CSV</span>
          </button>
          <button
            type="button"
            onClick={() => void verificarIntegridad()}
            disabled={verificando}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            {verificando ? <RefreshCw className="h-4 w-4 animate-spin" /> : <ShieldCheck className="h-4 w-4" />}
            <span>{verificando ? "Verificando…" : "Verificar integridad"}</span>
          </button>
        </div>
      </div>

      <ProblemAlert error={errorIntegridad} onDismiss={() => setErrorIntegridad(null)} />

      {integridad && (
        <div
          role="status"
          className={`flex items-start gap-3 rounded-lg border px-4 py-3 text-sm ${
            integridad.esIntegra
              ? "border-[#BBF7D0] bg-[#DCFCE7] text-[#166534]"
              : "border-[#FECACA] bg-[#FEF2F2] text-[#991B1B]"
          }`}
        >
          {integridad.esIntegra ? (
            <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" />
          ) : (
            <ShieldAlert className="mt-0.5 h-4 w-4 shrink-0 text-[#DC2626]" />
          )}
          <div className="min-w-0 flex-1">
            <p className="font-semibold">
              {integridad.esIntegra
                ? "La cadena de la bitácora está íntegra"
                : `Cadena alterada a partir del registro #${integridad.secuenciaComprometida ?? "?"}`}
            </p>
            <p className="mt-0.5 text-xs">
              Se recalcularon {integridad.registrosVerificados.toLocaleString("es-VE")} registros con SHA-256 el{" "}
              {formatearFechaHora(integridad.fechaVerificacion)}.
              {!integridad.esIntegra && " Reporta este hallazgo a la Dirección: un registro fue modificado fuera del sistema."}
            </p>
          </div>
          <button
            type="button"
            onClick={() => setIntegridad(null)}
            aria-label="Ocultar resultado de integridad"
            className="rounded p-0.5 opacity-70 hover:opacity-100"
          >
            <X className="h-4 w-4" />
          </button>
        </div>
      )}

      <div className="grid grid-cols-1 gap-4 md:grid-cols-2 xl:grid-cols-4">
        <KpiCard
          label="Registros encontrados"
          value={totalRegistros.toLocaleString("es-VE")}
          accentColor="blue"
          icon={<ScrollText className="h-5 w-5 text-[#3B82F6]" />}
          footer={<span className="text-[#475569]">{hayFiltros ? "Según los filtros aplicados" : "Toda la bitácora"}</span>}
        />
        <KpiCard
          label="Operaciones con OTP"
          value={conOtpEnPagina.toLocaleString("es-VE")}
          accentColor="amber"
          icon={<KeyRound className="h-5 w-5 text-[#D97706]" />}
          footer={<span className="text-[#475569]">Críticas confirmadas con OTP en esta página</span>}
        />
        <KpiCard
          label="Responsables distintos"
          value={responsablesEnPagina.toLocaleString("es-VE")}
          accentColor="slate"
          icon={<UserRound className="h-5 w-5 text-[#475569]" />}
          footer={<span className="text-[#475569]">Usuarios que decidieron en esta página</span>}
        />
        <KpiCard
          label="Integridad de la cadena"
          value={integridad ? (integridad.esIntegra ? "Íntegra" : "Alterada") : "Sin verificar"}
          accentColor={integridad ? (integridad.esIntegra ? "emerald" : "orange") : "slate"}
          icon={<Fingerprint className={`h-5 w-5 ${integridad?.esIntegra ? "text-[#10B981]" : "text-[#64748B]"}`} />}
          footer={
            <span className={integridad?.esIntegra ? "font-semibold text-[#166534]" : "text-[#475569]"}>
              {integridad
                ? `${integridad.registrosVerificados.toLocaleString("es-VE")} registros recalculados`
                : "Usa «Verificar integridad» para recalcular"}
            </span>
          }
        />
      </div>

      <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
        <div className="space-y-3 border-b border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <div className="flex flex-col justify-between gap-3 lg:flex-row lg:items-end">
            <div className="flex flex-1 flex-wrap items-end gap-2.5">
              <label className="flex flex-col gap-1 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                Desde
                <input
                  type="date"
                  value={desde}
                  max={hasta || undefined}
                  onChange={(e) => {
                    setPagina(1);
                    setDesde(e.target.value);
                  }}
                  className={CLASE_INPUT}
                />
              </label>
              <label className="flex flex-col gap-1 text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                Hasta
                <input
                  type="date"
                  value={hasta}
                  min={desde || undefined}
                  onChange={(e) => {
                    setPagina(1);
                    setHasta(e.target.value);
                  }}
                  className={CLASE_INPUT}
                />
              </label>
              <label className="flex min-w-[240px] flex-1 flex-col gap-1 text-[11px] font-semibold uppercase tracking-wider text-[#64748B] lg:max-w-sm">
                Programa de becas
                <select
                  value={programaId}
                  disabled={!catalogoProgramasDisponible}
                  onChange={(e) => {
                    setPagina(1);
                    setProgramaId(e.target.value);
                  }}
                  className={`${CLASE_INPUT} disabled:cursor-not-allowed disabled:bg-[#F1F5F9] disabled:text-[#94A3B8]`}
                >
                  <option value="">Todos los programas</option>
                  {programas.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.codigo} · {p.nombre}
                    </option>
                  ))}
                </select>
              </label>
            </div>

            <div className="flex items-center gap-2">
              {hayFiltros && (
                <button
                  type="button"
                  onClick={limpiarFiltros}
                  className="inline-flex h-10 items-center justify-center rounded-lg px-3 text-xs font-semibold text-[#EA580C] hover:bg-[#FFF7ED]"
                >
                  Limpiar filtros
                </button>
              )}
              <button
                type="button"
                onClick={() => void cargarRegistros()}
                className="inline-flex h-10 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A]"
              >
                <RefreshCw className="h-4 w-4" />
                <span>Actualizar</span>
              </button>
            </div>
          </div>

          {!catalogoProgramasDisponible && (
            <p className="text-[11px] text-[#64748B]">Catálogo de programas temporalmente no disponible.</p>
          )}
          {rangoInvalido && (
            <p className="text-xs font-medium text-[#B91C1C]">La fecha «Desde» no puede ser posterior a «Hasta».</p>
          )}

          {filtrosContextuales.length > 0 && (
            <div className="flex flex-wrap items-center gap-2">
              {filtrosContextuales.map((f) => (
                <span
                  key={f.campo}
                  className="inline-flex items-center gap-1.5 rounded-full border border-[#FED7AA] bg-[#FFF7ED] py-1 pl-3 pr-1.5 text-xs font-semibold text-[#EA580C]"
                >
                  {f.etiqueta}
                  <button
                    type="button"
                    onClick={() => quitarFiltro(f.campo)}
                    aria-label={`Quitar filtro ${f.etiqueta}`}
                    className="rounded-full p-0.5 hover:bg-[#FFEDD5]"
                  >
                    <X className="h-3.5 w-3.5" />
                  </button>
                </span>
              ))}
            </div>
          )}
        </div>

        <ProblemAlert error={error} className="m-4" />

        {cargando ? (
          <div className="space-y-3 p-6">
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
            <Skeleton className="h-10 w-full" />
          </div>
        ) : registros.length === 0 ? (
          <div className="p-6">
            <EmptyState
              icon={<ScrollText className="h-5 w-5" />}
              title={hayFiltros ? "No hay decisiones con esos filtros" : "La bitácora todavía no tiene registros"}
              description={
                hayFiltros
                  ? "Amplía el rango de fechas o quita algún filtro."
                  : "Cada decisión que cambie el estado de una postulación o beca aparecerá aquí automáticamente."
              }
            />
          </div>
        ) : (
          <>
            <div className="overflow-x-auto">
              <table className="w-full text-left text-sm">
                <thead>
                  <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
                    <th className="px-4 py-3">#</th>
                    <th className="whitespace-nowrap px-4 py-3">Fecha y hora</th>
                    <th className="px-4 py-3">Acción</th>
                    <th className="px-4 py-3">Cambio de estado</th>
                    <th className="px-4 py-3">Responsable</th>
                    <th className="px-4 py-3">Justificación</th>
                    <th className="px-4 py-3 text-center">OTP</th>
                    <th className="px-4 py-3">Huella</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-[#F1F5F9]">
                  {registros.map((r) => (
                    <tr
                      key={r.secuencia}
                      onClick={() => setSeleccionado(r)}
                      className={`cursor-pointer transition-colors ${
                        seleccionado?.secuencia === r.secuencia ? "bg-[#FFF7ED]/70" : "hover:bg-[#F8FAFC]"
                      }`}
                    >
                      <td className="px-4 py-3 font-mono text-xs text-[#64748B] tabular-nums">{r.secuencia}</td>
                      <td className="whitespace-nowrap px-4 py-3 text-xs text-[#0F172A]">
                        {formatearFechaHora(r.fechaHoraExacta)}
                      </td>
                      <td className="px-4 py-3">
                        <Badge variant={varianteAccion(r.tipoAccion)} dot>
                          {etiquetaAccion(r.tipoAccion)}
                        </Badge>
                        <div className="mt-1 text-[11px] text-[#64748B]">{humanizarCodigo(r.entidadAfectada)}</div>
                      </td>
                      <td className="px-4 py-3 text-xs">
                        <span className="text-[#64748B]">{humanizarCodigo(r.estadoAnterior)}</span>
                        <span className="mx-1.5 text-[#94A3B8]">→</span>
                        <span className="font-semibold text-[#0F172A]">{humanizarCodigo(r.estadoNuevo)}</span>
                      </td>
                      <td className="px-4 py-3">
                        <div className="text-xs font-semibold text-[#0F172A]">{textoVisible(r.nombreAutor) || referenciaVisible(r.usuarioAutorId, "Responsable")}</div>
                        <div className="text-[11px] text-[#64748B]">{formatearNombreRol(r.rolAutor)}</div>
                      </td>
                      <td className="max-w-[260px] px-4 py-3 text-xs text-[#475569]">
                        <span className="line-clamp-2">{humanizarCodigo(r.motivoJustificado)}</span>
                      </td>
                      <td className="px-4 py-3 text-center">
                        {r.operacionCriticaConOtp ? (
                          <Badge variant="warning">Con OTP</Badge>
                        ) : (
                          <span className="text-xs text-[#94A3B8]">—</span>
                        )}
                      </td>
                      <td className="px-4 py-3 font-mono text-[11px] text-[#64748B]" title={r.hashRegistro}>
                        {abreviar(r.hashRegistro)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <Pagination
              pagina={pagina}
              tamanoPagina={TAMANO_PAGINA}
              totalRegistros={totalRegistros}
              onChangePagina={setPagina}
              etiquetaEntidad="registros"
            />
          </>
        )}
      </section>

      <Drawer
        open={seleccionado !== null}
        onClose={() => setSeleccionado(null)}
        eyebrow={seleccionado ? `Registro #${seleccionado.secuencia}` : undefined}
        title={seleccionado ? etiquetaAccion(seleccionado.tipoAccion) : ""}
        subtitle={seleccionado ? formatearFechaHora(seleccionado.fechaHoraExacta) : undefined}
      >
        {seleccionado && (
          <DetalleRegistro
            registro={seleccionado}
            nombrePrograma={
              seleccionado.programaBecaId ? nombresProgramas.get(seleccionado.programaBecaId) : undefined
            }
            onFiltrar={fijarFiltro}
          />
        )}
      </Drawer>
    </div>
  );
}

interface DetalleRegistroProps {
  registro: RegistroAuditoriaDto;
  nombrePrograma?: string;
  onFiltrar: (filtro: FiltroContextual) => void;
}

function DetalleRegistro({ registro, nombrePrograma, onFiltrar }: DetalleRegistroProps) {
  const filas: Array<[string, string]> = [
    ["Entidad afectada", humanizarCodigo(registro.entidadAfectada)],
    ["Estado anterior", humanizarCodigo(registro.estadoAnterior)],
    ["Estado nuevo", humanizarCodigo(registro.estadoNuevo)],
    ["Responsable", textoVisible(registro.nombreAutor) || referenciaVisible(registro.usuarioAutorId, "Responsable")],
    ["Rol", formatearNombreRol(registro.rolAutor)],
    ["Microservicio de origen", registro.microservicioOrigen],
    ["Programa", nombrePrograma ?? (registro.programaBecaId ? "Programa registrado" : "—")],
    ["Confirmada con OTP", registro.operacionCriticaConOtp ? "Sí" : "No"],
  ];

  return (
    <div className="space-y-5 text-sm">
      <dl className="divide-y divide-[#F1F5F9] rounded-xl border border-[#E2E8F0]">
        {filas.map(([etiqueta, valor]) => (
          <div key={etiqueta} className="flex items-start justify-between gap-4 px-4 py-2.5">
            <dt className="text-xs text-[#64748B]">{etiqueta}</dt>
            <dd className="text-right text-xs font-semibold text-[#0F172A]">{valor}</dd>
          </div>
        ))}
      </dl>

      <div>
        <h3 className="text-[11px] font-bold uppercase tracking-wider text-[#64748B]">Justificación</h3>
        <p className="mt-1.5 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2.5 text-xs text-[#0F172A]">
          {humanizarCodigo(registro.motivoJustificado)}
        </p>
      </div>

      <div>
        <h3 className="flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
          <Fingerprint className="h-3.5 w-3.5" /> Huella SHA-256
        </h3>
        <p className="mt-1.5 break-all rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2.5 font-mono text-[11px] text-[#0F172A]">
          {registro.hashRegistro}
        </p>
        <p className="mt-1 text-[11px] text-[#64748B]">
          Encadenada con el registro anterior: si alguien modifica este registro, la verificación de integridad lo detecta.
        </p>
      </div>

      <div>
        <h3 className="flex items-center gap-1.5 text-[11px] font-bold uppercase tracking-wider text-[#64748B]">
          <Link2 className="h-3.5 w-3.5" /> Ver decisiones relacionadas
        </h3>
        <div className="mt-2 flex flex-wrap gap-2">
          <BotonFiltro
            onClick={() =>
              onFiltrar({ campo: "usuarioAutorId", valor: registro.usuarioAutorId, etiqueta: `Responsable: ${textoVisible(registro.nombreAutor) || referenciaVisible(registro.usuarioAutorId, "Responsable")}` })
            }
          >
            Del mismo responsable
          </BotonFiltro>
          {registro.postulanteEstudianteId && (
            <BotonFiltro
              onClick={() =>
                onFiltrar({
                  campo: "postulanteId",
                  valor: registro.postulanteEstudianteId!,
                  etiqueta: `Persona del registro #${registro.secuencia}`,
                })
              }
            >
              De la misma persona
            </BotonFiltro>
          )}
          {registro.becaId && (
            <BotonFiltro
              onClick={() =>
                onFiltrar({ campo: "becaId", valor: registro.becaId!, etiqueta: `Beca del registro #${registro.secuencia}` })
              }
            >
              De la misma beca
            </BotonFiltro>
          )}
        </div>
      </div>
    </div>
  );
}

function BotonFiltro({ onClick, children }: { onClick: () => void; children: ReactNode }) {
  return (
    <button
      type="button"
      onClick={onClick}
      className="inline-flex h-9 items-center rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#0F172A] hover:border-[#FED7AA] hover:bg-[#FFF7ED] hover:text-[#EA580C]"
    >
      {children}
    </button>
  );
}
