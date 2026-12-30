"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { nombrePeriodo, usePeriodosPrograma } from "@/components/programas/periodos-programa";
import {
  AlertTriangle,
  Building2,
  CheckCircle2,
  ChevronRight,
  Download,
  ExternalLink,
  FileText,
  GraduationCap,
  Lock,
  MapPin,
  Plus,
  Search,
  Zap,
} from "lucide-react";
import { useSession } from "next-auth/react";
import { AgregarCarreraModal } from "@/components/universidades/agregar-carrera-modal";
import { NuevoConvenioModal } from "@/components/universidades/nuevo-convenio-modal";
import { RegistrarUniversidadModal } from "@/components/universidades/registrar-universidad-modal";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { KpiCard } from "@/components/ui/kpi-card";
import { Pagination } from "@/components/ui/pagination";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { puedeGestionarUniversidades } from "@/lib/auth/roles-portal";
import { obtenerRolesFuncionales } from "@/lib/auth/token";
import { descargarCsv } from "@/lib/api/ms-prg/csv";
import {
  formatearFecha,
  formatearMonedaUsd,
  obtenerDiasRestantes,
} from "@/lib/api/ms-prg/formatters";
import type {
  CostoMatriculaReferenciaDto,
  UniversidadDetalleDto,
  UniversidadResumenDto,
} from "@/lib/api/ms-prg/types";
import {
  actualizarCostoMatricula,
  consultarHistorialCostosCarrera,
  consultarUniversidades,
  marcarConvenioVencido,
  obtenerUniversidadPorId,
} from "@/lib/api/ms-prg/universidades.service";

const TAMANO_PAGINA = 10;

export function UniversidadesView() {
  const { data: session } = useSession();
  const puedeEditarUniversidades = useMemo(
    () => puedeGestionarUniversidades(obtenerRolesFuncionales(session?.user?.roles ?? [])),
    [session?.user?.roles],
  );
  const [lista, setLista] = useState<UniversidadResumenDto[]>([]);
  const [pagina, setPagina] = useState(1);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [busqueda, setBusqueda] = useState("");
  const [filtroConvenio, setFiltroConvenio] = useState<"TODAS" | "VIGENTE" | "SIN_CONVENIO">(
    "TODAS",
  );
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);

  const [seleccionadaId, setSeleccionadaId] = useState<string | null>(null);
  const [detalle, setDetalle] = useState<UniversidadDetalleDto | null>(null);
  const [cargandoDetalle, setCargandoDetalle] = useState(false);
  const [errorDetalle, setErrorDetalle] = useState<unknown>(null);

  const [carreraSeleccionadaId, setCarreraSeleccionadaId] = useState<string | null>(null);
  const [costos, setCostos] = useState<CostoMatriculaReferenciaDto[]>([]);
  const periodos = usePeriodosPrograma(costos.map((c) => c.periodoAcademicoId));
  const [filtroPeriodoCosto, setFiltroPeriodoCosto] = useState("");
  const [cargandoCostos, setCargandoCostos] = useState(false);
  const [errorCostos, setErrorCostos] = useState<unknown>(null);

  const [nuevoPeriodoCosto, setNuevoPeriodoCosto] = useState("2026-2");
  const [nuevoMontoCosto, setNuevoMontoCosto] = useState("");
  const [publicandoCosto, setPublicandoCosto] = useState(false);
  const [errorPublicarCosto, setErrorPublicarCosto] = useState<unknown>(null);

  const [modalUniversidad, setModalUniversidad] = useState(false);
  const [modalConvenio, setModalConvenio] = useState(false);
  const [modalCarrera, setModalCarrera] = useState(false);
  const [venciendoConvenioId, setVenciendoConvenioId] = useState<string | null>(null);
  const [errorAccion, setErrorAccion] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const cargarUniversidades = useCallback(async () => {
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const resp = await consultarUniversidades({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: busqueda.trim() || undefined,
      });
      setLista(resp.items);
      setTotalRegistros(resp.totalRegistros);
      setSeleccionadaId((prev) => {
        if (prev && resp.items.some((u) => u.id === prev)) return prev;
        return resp.items[0]?.id ?? null;
      });
    } catch (err) {
      setErrorLista(err);
    } finally {
      setCargandoLista(false);
    }
  }, [pagina, busqueda]);

  const listaFiltrada = useMemo(() => {
    if (filtroConvenio === "VIGENTE") {
      return lista.filter((u) => u.tieneConvenioVigente);
    }
    if (filtroConvenio === "SIN_CONVENIO") {
      return lista.filter((u) => !u.tieneConvenioVigente);
    }
    return lista;
  }, [lista, filtroConvenio]);

  const cargarDetalle = useCallback(async (id: string) => {
    setCargandoDetalle(true);
    setErrorDetalle(null);
    try {
      const data = await obtenerUniversidadPorId(id);
      setDetalle(data);
      setCarreraSeleccionadaId((prev) => {
        if (prev && data.carreras.some((c) => c.id === prev)) return prev;
        return data.carreras[0]?.id ?? null;
      });
    } catch (err) {
      setErrorDetalle(err);
      setDetalle(null);
    } finally {
      setCargandoDetalle(false);
    }
  }, []);

  const cargarCostos = useCallback(
    async (universidadId: string, carreraId: string, periodo: string) => {
      setCargandoCostos(true);
      setErrorCostos(null);
      try {
        const resp = await consultarHistorialCostosCarrera(
          universidadId,
          carreraId,
          periodo.trim() || undefined,
        );
        setCostos(resp);
      } catch (err) {
        setErrorCostos(err);
        setCostos([]);
      } finally {
        setCargandoCostos(false);
      }
    },
    [],
  );

  useEffect(() => {
    void cargarUniversidades();
  }, [cargarUniversidades]);

  useEffect(() => {
    if (!seleccionadaId) {
      setDetalle(null);
      return;
    }
    void cargarDetalle(seleccionadaId);
  }, [seleccionadaId, cargarDetalle]);

  useEffect(() => {
    if (!detalle || !carreraSeleccionadaId) {
      setCostos([]);
      return;
    }
    void cargarCostos(detalle.id, carreraSeleccionadaId, filtroPeriodoCosto);
  }, [detalle, carreraSeleccionadaId, filtroPeriodoCosto, cargarCostos]);

  const kpis = useMemo(() => {
    const conConvenio = lista.filter((u) => u.tieneConvenioVigente).length;
    const totalCarreras = lista.reduce((acc, u) => acc + u.totalCarreras, 0);
    const intercambioDetalle = detalle
      ? detalle.convenios.some(
          (c) => c.estado === "VIGENTE" && c.permiteIntercambioAutomaticoDatos,
        )
        ? "Habilitado"
        : "No habilitado"
      : "N/D";
    const arancelVigente = costos.find((c) => c.estado === "VIGENTE");
    return { conConvenio, totalCarreras, intercambioDetalle, arancelVigente };
  }, [lista, detalle, costos]);

  const carreraActiva = detalle?.carreras.find((c) => c.id === carreraSeleccionadaId) ?? null;

  async function manejarVencerConvenio(convenioId: string, numeroConvenio: string) {
    if (!detalle) return;
    const confirmado = window.confirm(
      `¿Marcar el convenio ${numeroConvenio} como VENCIDO? Las becas activas continuarán sin interrupción, pero se bloquearán nuevas postulaciones si no queda otro convenio vigente.`,
    );
    if (!confirmado) return;

    setErrorAccion(null);
    setMensajeExito(null);
    setVenciendoConvenioId(convenioId);
    try {
      await marcarConvenioVencido(detalle.id, convenioId);
      setMensajeExito(`Convenio ${numeroConvenio} marcado como VENCIDO.`);
      await Promise.all([cargarUniversidades(), cargarDetalle(detalle.id)]);
    } catch (err) {
      setErrorAccion(err);
    } finally {
      setVenciendoConvenioId(null);
    }
  }

  async function manejarPublicarCosto(event: React.FormEvent) {
    event.preventDefault();
    if (!detalle || !carreraSeleccionadaId) return;
    setErrorPublicarCosto(null);
    setMensajeExito(null);

    const monto = Number.parseFloat(nuevoMontoCosto.replace(/,/g, ""));
    if (!Number.isFinite(monto) || monto <= 0) {
      setErrorPublicarCosto(new Error("El monto de referencia debe ser mayor a 0."));
      return;
    }

    setPublicandoCosto(true);
    try {
      const nuevo = await actualizarCostoMatricula(detalle.id, carreraSeleccionadaId, {
        periodoAcademicoId: nuevoPeriodoCosto.trim(),
        montoReferenciaMatricula: monto,
        moneda: "USD",
      });
      setNuevoMontoCosto("");
      setMensajeExito(
        `Versión v${nuevo.numeroVersion} publicada para ${nombrePeriodo(periodos, nuevo.periodoAcademicoId)}.`,
      );
      await cargarCostos(detalle.id, carreraSeleccionadaId, filtroPeriodoCosto);
    } catch (err) {
      setErrorPublicarCosto(err);
    } finally {
      setPublicandoCosto(false);
    }
  }

  function exportarCsv() {
    descargarCsv(
      `universidades-pagina-${pagina}`,
      ["Código", "Nombre", "Estado", "Convenio Vigente", "Total Carreras"],
      lista.map((u) => [
        u.codigoInstitucional,
        u.nombre,
        u.estado,
        u.tieneConvenioVigente ? "SI" : "NO",
        u.totalCarreras,
      ]),
    );
  }

  return (
    <div className="space-y-6">
      <div className="flex flex-col justify-between gap-4 md:flex-row md:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Universidades Aliadas</Badge>
            <span className="text-xs text-[#64748B]">Registro institucional</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Universidades Aliadas y Convenios
          </h1>
          <p className="mt-1 text-sm text-[#475569]">
            Directorio maestro-detalle, convenios en PDF, carreras elegibles y
            versionado histórico de aranceles.
          </p>
        </div>

        <div className="flex flex-wrap items-center gap-2.5 shrink-0">
          <button
            type="button"
            onClick={exportarCsv}
            disabled={lista.length === 0}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-50"
          >
            <Download className="h-4 w-4 text-[#475569]" />
            <span>Exportar CSV</span>
          </button>
          {puedeEditarUniversidades && (
            <button
              type="button"
              onClick={() => setModalUniversidad(true)}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs hover:bg-[#EA580C]"
            >
              <Plus className="h-4 w-4" />
              <span>Registrar universidad</span>
            </button>
          )}
        </div>
      </div>

      {mensajeExito && (
        <div className="flex items-center justify-between gap-2 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-2.5 text-xs font-medium text-[#166534]">
          <span className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            {mensajeExito}
          </span>
          <button
            type="button"
            onClick={() => setMensajeExito(null)}
            className="font-semibold underline"
          >
            Ocultar
          </button>
        </div>
      )}

      <ProblemAlert error={errorAccion} onDismiss={() => setErrorAccion(null)} />

      <div className="grid grid-cols-1 gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <KpiCard
          label="Instituciones Aliadas"
          value={String(totalRegistros)}
          accentColor="slate"
          icon={<Building2 className="h-5 w-5 text-[#475569]" />}
          footer={<span className="text-[#166534]">{kpis.conConvenio} con convenio en página</span>}
        />
        <KpiCard
          label="Carreras Validadas"
          value={String(kpis.totalCarreras)}
          accentColor="amber"
          icon={<GraduationCap className="h-5 w-5 text-[#D97706]" />}
          footer={<span className="text-[#64748B]">En el lote visible actual</span>}
        />
        <KpiCard
          label="Intercambio (seleccionada)"
          value={kpis.intercambioDetalle}
          accentColor="blue"
          icon={<Zap className="h-5 w-5 text-[#2563EB]" />}
          footer={<span className="text-[#64748B]">Según convenio vigente</span>}
        />
        <KpiCard
          label="Arancel Vigente (carrera)"
          value={
            kpis.arancelVigente
              ? formatearMonedaUsd(kpis.arancelVigente.montoReferenciaMatricula)
              : "N/D"
          }
          unit={kpis.arancelVigente ? "USD" : undefined}
          accentColor="orange"
          footer={
            <span className="text-[#64748B]">
              {kpis.arancelVigente
                ? `v${kpis.arancelVigente.numeroVersion} · ${nombrePeriodo(periodos, kpis.arancelVigente.periodoAcademicoId)}`
                : "Selecciona una carrera con arancel"}
            </span>
          }
        />
      </div>

      <div className="flex flex-col items-start gap-6 lg:flex-row">
        <aside className="flex w-full shrink-0 flex-col gap-3 lg:sticky lg:top-22 lg:w-[320px]">
          <div className="rounded-xl border border-[#E2E8F0] bg-white p-4 shadow-xs space-y-3">
            <div className="relative">
              <Search className="pointer-events-none absolute left-3 top-1/2 h-4 w-4 -translate-y-1/2 text-[#94A3B8]" />
              <input
                id="universidades-busqueda"
                name="universidades-busqueda"
                type="text"
                aria-label="Buscar universidad por código o nombre"
                value={busqueda}
                onChange={(e) => {
                  setPagina(1);
                  setBusqueda(e.target.value);
                }}
                placeholder="Buscar código o nombre..."
                className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] pl-9 pr-3 text-xs text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none"
              />
            </div>
            <div className="flex items-center gap-1 rounded-lg bg-[#F1F5F9] p-1">
              {[
                { label: "Todas", value: "TODAS" as const },
                { label: "Con convenio", value: "VIGENTE" as const },
                { label: "Sin convenio", value: "SIN_CONVENIO" as const },
              ].map((tab) => (
                <button
                  key={tab.label}
                  type="button"
                  onClick={() => {
                    setFiltroConvenio(tab.value);
                  }}
                  className={`flex-1 rounded-md px-2 py-1 text-xs font-semibold transition-colors ${
                    filtroConvenio === tab.value
                      ? "bg-white text-[#EA580C] shadow-xs"
                      : "text-[#64748B] hover:text-[#0F172A]"
                  }`}
                >
                  {tab.label}
                </button>
              ))}
            </div>
          </div>

          <ProblemAlert error={errorLista} />

          {cargandoLista ? (
            <div className="space-y-2">
              <Skeleton className="h-24 w-full" />
              <Skeleton className="h-24 w-full" />
            </div>
          ) : listaFiltrada.length === 0 ? (
            <EmptyState
              icon={<Building2 className="h-5 w-5" />}
              title="Sin universidades"
              description={
                filtroConvenio === "TODAS"
                  ? "Registra una institución aliada con su convenio PDF."
                  : "Ninguna institución en esta página coincide con el filtro de vigencia."
              }
            />
          ) : (
            <div className="space-y-2">
              {listaFiltrada.map((u) => {
                const activa = seleccionadaId === u.id;
                return (
                  <button
                    key={u.id}
                    type="button"
                    onClick={() => setSeleccionadaId(u.id)}
                    className={`w-full rounded-xl border p-3.5 text-left transition-all ${
                      activa
                        ? "border-[#FDBA74] border-l-4 border-l-[#F97316] bg-[#FFF7ED] shadow-xs"
                        : "border-[#E2E8F0] bg-white hover:border-[#FDBA74] hover:bg-[#FFF7ED]/30"
                    }`}
                  >
                    <div className="flex items-start justify-between gap-2">
                      <div className="flex min-w-0 items-center gap-2.5">
                        <span
                          className={`flex h-9 w-9 shrink-0 items-center justify-center rounded-lg text-[11px] font-bold ${
                            activa
                              ? "bg-[#F97316] text-white"
                              : "bg-[#F1F5F9] text-[#0F172A]"
                          }`}
                        >
                          {u.codigoInstitucional.slice(0, 4)}
                        </span>
                        <div className="min-w-0">
                          <p className="truncate text-sm font-bold text-[#0F172A]">{u.nombre}</p>
                          <p className="font-mono text-[11px] text-[#64748B]">
                            {u.codigoInstitucional} · {u.totalCarreras} carreras
                          </p>
                        </div>
                      </div>
                      <ChevronRight
                        className={`h-4 w-4 shrink-0 ${
                          activa ? "text-[#F97316]" : "text-[#94A3B8]"
                        }`}
                      />
                    </div>
                    <div className="mt-2.5 flex items-center justify-between border-t border-[#E2E8F0]/70 pt-2">
                      <Badge variant={u.tieneConvenioVigente ? "success" : "danger"} dot>
                        {u.tieneConvenioVigente ? "Convenio vigente" : "Sin convenio vigente"}
                      </Badge>
                    </div>
                  </button>
                );
              })}

              <div className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white">
                <Pagination
                  pagina={pagina}
                  tamanoPagina={TAMANO_PAGINA}
                  totalRegistros={totalRegistros}
                  onChangePagina={setPagina}
                  etiquetaEntidad="instituciones"
                />
              </div>
            </div>
          )}
        </aside>

        <div className="min-w-0 flex-1 space-y-6">
          <ProblemAlert error={errorDetalle} />

          {cargandoDetalle ? (
            <div className="space-y-4">
              <Skeleton className="h-36 w-full" />
              <Skeleton className="h-52 w-full" />
            </div>
          ) : !detalle ? (
            <EmptyState
              icon={<Building2 className="h-5 w-5" />}
              title="Selecciona una universidad"
              description="Elige una institución en el directorio para ver sus convenios, carreras y costos de matrícula."
            />
          ) : (
            <>
              {!detalle.tieneConvenioVigente && (
                <div className="flex items-start gap-3 rounded-xl border border-[#FECACA] bg-[#FEF2F2] p-4 text-xs text-[#991B1B]">
                  <AlertTriangle className="mt-0.5 h-5 w-5 shrink-0 text-[#DC2626]" />
                  <div>
                    <p className="font-bold">Alerta de vigencia contractual</p>
                    <p className="mt-0.5">
                      Esta universidad no mantiene ningún convenio vigente. No se admitirán nuevas
                      postulaciones ni ofertas vinculadas hasta registrar un nuevo convenio; las
                      becas activas continúan normalmente.
                    </p>
                  </div>
                </div>
              )}

              <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs">
                <div className="flex flex-wrap items-start justify-between gap-4">
                  <div className="flex items-start gap-4">
                    <span className="flex h-14 w-14 shrink-0 items-center justify-center rounded-xl bg-[#F97316] font-display text-sm font-bold text-white">
                      {detalle.codigoInstitucional.slice(0, 5)}
                    </span>
                    <div>
                      <div className="flex flex-wrap items-center gap-2">
                        <h2 className="font-display text-xl font-bold text-[#0F172A]">
                          {detalle.nombre}
                        </h2>
                        <Badge
                          variant={detalle.tieneConvenioVigente ? "success" : "danger"}
                          dot
                        >
                          {detalle.tieneConvenioVigente
                            ? "Convenio vigente"
                            : "Sin convenio vigente"}
                        </Badge>
                        <Badge variant="neutral">{detalle.codigoInstitucional}</Badge>
                      </div>
                      <p className="mt-1 flex items-center gap-1.5 text-sm text-[#64748B]">
                        <MapPin className="h-4 w-4 text-[#94A3B8]" />
                        {detalle.direccion}
                      </p>
                    </div>
                  </div>
                  <span className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-2.5 py-1 text-[11px] font-medium text-[#64748B]">
                    Ficha institucional de solo lectura
                  </span>
                </div>

                <div className="mt-4 grid grid-cols-1 gap-4 border-t border-[#F1F5F9] pt-4 md:grid-cols-2">
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
                    <p className="font-bold uppercase tracking-wider text-[#64748B]">
                      Contacto de Enlace
                    </p>
                    <p className="mt-1 font-semibold text-[#0F172A]">
                      {detalle.contactoEnlace.nombre}
                    </p>
                    <p className="text-[#475569]">
                      {detalle.contactoEnlace.email} · {detalle.contactoEnlace.telefono}
                    </p>
                  </div>
                  <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-3.5 text-xs">
                    <p className="font-bold uppercase tracking-wider text-[#64748B]">
                      Cuenta Bancaria Institucional
                    </p>
                    {detalle.cuentaBancariaInstitucional ? (
                      <>
                        <p className="mt-1 font-semibold text-[#0F172A]">
                          {detalle.cuentaBancariaInstitucional.banco} ·{" "}
                          {detalle.cuentaBancariaInstitucional.tipoCuenta}
                        </p>
                        <p className="font-mono text-[#475569]">
                          {detalle.cuentaBancariaInstitucional.numeroCuentaCifrado} ·{" "}
                          {detalle.cuentaBancariaInstitucional.rifTitular}
                        </p>
                      </>
                    ) : (
                      <p className="mt-1 text-[#64748B]">No registrada</p>
                    )}
                  </div>
                </div>
              </section>

              <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs space-y-4">
                <div className="flex items-center justify-between border-b border-[#F1F5F9] pb-3">
                  <h3 className="flex items-center gap-2 font-display text-base font-bold text-[#0F172A]">
                    <FileText className="h-5 w-5 text-[#F97316]" />
                    Convenios Marco y Específicos
                  </h3>
                  {puedeEditarUniversidades && (
                    <button
                      type="button"
                      onClick={() => setModalConvenio(true)}
                      className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                    >
                      <Plus className="h-4 w-4" />
                      Nuevo convenio
                    </button>
                  )}
                </div>

                {detalle.convenios.length === 0 ? (
                  <p className="text-xs text-[#64748B]">No hay convenios registrados.</p>
                ) : (
                  <div className="space-y-3">
                    {detalle.convenios.map((c) => {
                      const vigente = c.estado === "VIGENTE";
                      const dias = vigente ? obtenerDiasRestantes(c.fechaFin) : null;
                      return (
                        <div
                          key={c.id}
                          className={`rounded-xl border p-4 ${
                            vigente
                              ? "border-[#FED7AA] bg-[#FFF7ED]/35"
                              : "border-[#E2E8F0] bg-[#F8FAFC]"
                          }`}
                        >
                          <div className="flex flex-wrap items-center justify-between gap-2">
                            <div className="flex flex-wrap items-center gap-2">
                              <span className="rounded bg-[#F1F5F9] px-2 py-0.5 font-mono text-xs font-bold text-[#0F172A]">
                                {c.numeroConvenio}
                              </span>
                              <Badge variant={vigente ? "success" : "neutral"} dot>
                                {c.estado}
                              </Badge>
                              {c.permiteIntercambioAutomaticoDatos && (
                                <Badge variant="info">Intercambio automático</Badge>
                              )}
                            </div>
                            <span className="text-xs text-[#64748B]">
                              {formatearFecha(c.fechaInicio)} – {formatearFecha(c.fechaFin)}
                              {dias !== null && ` (${dias} días)`}
                            </span>
                          </div>
                          <p className="mt-2.5 text-xs text-[#475569]">{c.terminosResumen}</p>
                          <div className="mt-3 flex flex-wrap items-center justify-between gap-2">
                            <a
                              href={c.urlDocumentoPdfFirebase}
                              target="_blank"
                              rel="noopener noreferrer"
                              className="inline-flex items-center gap-1 text-xs font-semibold text-[#EA580C] hover:underline"
                            >
                              <ExternalLink className="h-3.5 w-3.5" />
                              Ver documento PDF
                            </a>
                            {vigente && puedeEditarUniversidades && (
                              <button
                                type="button"
                                disabled={venciendoConvenioId === c.id}
                                onClick={() => void manejarVencerConvenio(c.id, c.numeroConvenio)}
                                className="rounded-lg border border-[#FECACA] bg-white px-2.5 py-1 text-xs font-semibold text-[#B91C1C] hover:bg-[#FEF2F2] disabled:opacity-50"
                              >
                                {venciendoConvenioId === c.id
                                  ? "Procesando..."
                                  : "Marcar como VENCIDO"}
                              </button>
                            )}
                          </div>
                        </div>
                      );
                    })}
                  </div>
                )}
              </section>

              <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-xs space-y-4">
                <div className="flex flex-wrap items-center justify-between gap-2 border-b border-[#F1F5F9] pb-3">
                  <h3 className="flex items-center gap-2 font-display text-base font-bold text-[#0F172A]">
                    <GraduationCap className="h-5 w-5 text-[#F97316]" />
                    Carreras Elegibles y Aranceles Versionados
                  </h3>
                  {puedeEditarUniversidades && (
                    <button
                      type="button"
                      onClick={() => setModalCarrera(true)}
                      className="inline-flex h-9 items-center gap-1.5 rounded-lg bg-[#F97316] px-3.5 text-xs font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                    >
                      <Plus className="h-4 w-4" />
                      Agregar carrera
                    </button>
                  )}
                </div>

                {detalle.carreras.length === 0 ? (
                  <EmptyState
                    icon={<GraduationCap className="h-5 w-5" />}
                    title="Sin carreras registradas"
                    description="Agrega la primera carrera elegible para publicar aranceles por período."
                  />
                ) : (
                  <>
                    <div className="flex flex-wrap gap-2">
                      {detalle.carreras.map((carrera) => {
                        const sel = carrera.id === carreraSeleccionadaId;
                        return (
                          <button
                            key={carrera.id}
                            type="button"
                            onClick={() => setCarreraSeleccionadaId(carrera.id)}
                            className={`rounded-lg px-3 py-2 text-xs font-semibold transition-colors ${
                              sel
                                ? "bg-[#F97316] text-white shadow-xs"
                                : "border border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                            }`}
                          >
                            {carrera.codigoCarrera} · {carrera.nombre} ({carrera.duracionSemestres}{" "}
                            sem.)
                          </button>
                        );
                      })}
                    </div>

                    {carreraActiva && (
                      <div className="space-y-4 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4">
                        <div className="flex flex-wrap items-center justify-between gap-2">
                          <div>
                            <h4 className="text-sm font-bold text-[#0F172A]">
                              Historial de Aranceles — {carreraActiva.nombre}
                            </h4>
                            <p className="text-xs text-[#64748B]">
                              Versionado histórico inmutable (N → N+1)
                            </p>
                          </div>
                          <input
                            id="universidades-filtro-periodo-costo"
                            name="universidades-filtro-periodo-costo"
                            type="text"
                            aria-label="Filtrar historial de aranceles por período académico"
                            value={filtroPeriodoCosto}
                            onChange={(e) => setFiltroPeriodoCosto(e.target.value)}
                            placeholder="Filtrar período (ej. 2026-2)"
                            className="h-8 w-44 rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-xs focus:border-[#F97316] focus:outline-none"
                          />
                        </div>

                        <ProblemAlert error={errorCostos} />

                        {cargandoCostos ? (
                          <Skeleton className="h-24 w-full" />
                        ) : costos.length === 0 ? (
                          <p className="text-xs text-[#64748B]">
                            Aún no hay costos de matrícula registrados para esta carrera.
                          </p>
                        ) : (
                          <div className="overflow-x-auto rounded-lg border border-[#E2E8F0] bg-white">
                            <table className="w-full text-left text-xs">
                              <thead>
                                <tr className="border-b border-[#E2E8F0] bg-[#F8FAFC] text-[11px] font-bold uppercase text-[#64748B]">
                                  <th className="px-3 py-2.5">Versión</th>
                                  <th className="px-3 py-2.5">Período</th>
                                  <th className="px-3 py-2.5 text-right">Monto Ref. (USD)</th>
                                  <th className="px-3 py-2.5">Vigencia Desde</th>
                                  <th className="px-3 py-2.5">Vigencia Hasta</th>
                                  <th className="px-3 py-2.5 text-center">Estado</th>
                                </tr>
                              </thead>
                              <tbody className="divide-y divide-[#F1F5F9]">
                                {costos.map((c) => (
                                  <tr
                                    key={c.id}
                                    className={
                                      c.estado === "VIGENTE" ? "bg-[#FFFBEB]" : "bg-white"
                                    }
                                  >
                                    <td className="px-3 py-2.5 font-mono font-bold text-[#0F172A]">
                                      v{c.numeroVersion}
                                    </td>
                                    <td className="px-3 py-2.5 font-semibold text-[#0F172A]">
                                      {nombrePeriodo(periodos, c.periodoAcademicoId)}
                                    </td>
                                    <td className="px-3 py-2.5 text-right font-mono font-bold text-[#0F172A] tabular-nums">
                                      {formatearMonedaUsd(c.montoReferenciaMatricula)}
                                    </td>
                                    <td className="px-3 py-2.5 text-[#475569]">
                                      {formatearFecha(c.fechaVigenciaDesde)}
                                    </td>
                                    <td className="px-3 py-2.5 text-[#475569]">
                                      {c.fechaVigenciaHasta
                                        ? formatearFecha(c.fechaVigenciaHasta)
                                        : "Indefinida"}
                                    </td>
                                    <td className="px-3 py-2.5 text-center">
                                      <Badge
                                        variant={c.estado === "VIGENTE" ? "success" : "neutral"}
                                      >
                                        {c.estado}
                                      </Badge>
                                    </td>
                                  </tr>
                                ))}
                              </tbody>
                            </table>
                          </div>
                        )}

                        {puedeEditarUniversidades && (
                          <form
                            onSubmit={manejarPublicarCosto}
                            className="space-y-3 rounded-lg border border-[#E2E8F0] bg-white p-4"
                          >
                            <div className="flex items-start gap-2 rounded-lg border border-[#FDE68A] bg-[#FEF3C7] p-3 text-xs text-[#92400E]">
                              <Lock className="mt-0.5 h-4 w-4 shrink-0" />
                              <span>
                                Al publicar una nueva versión, la versión <strong>VIGENTE</strong>{" "}
                                anterior pasará automáticamente a <strong>HISTORICO</strong>. La fecha
                                efectiva la asigna el servidor al publicar.
                              </span>
                            </div>

                            <ProblemAlert
                              error={errorPublicarCosto}
                              onDismiss={() => setErrorPublicarCosto(null)}
                            />

                            <div className="grid grid-cols-1 gap-3 sm:grid-cols-3 sm:items-end">
                              <div>
                                <label
                                  htmlFor="universidades-nuevo-periodo-costo"
                                  className="mb-1 block text-xs font-semibold text-[#0F172A]"
                                >
                                  Período Académico *
                                </label>
                                <input
                                  id="universidades-nuevo-periodo-costo"
                                  name="universidades-nuevo-periodo-costo"
                                  type="text"
                                  required
                                  value={nuevoPeriodoCosto}
                                  onChange={(e) => setNuevoPeriodoCosto(e.target.value)}
                                  placeholder="2026-2"
                                  className="h-9 w-full rounded-lg border border-[#E2E8F0] px-3 text-xs focus:border-[#F97316] focus:outline-none"
                                />
                              </div>
                              <div>
                                <label
                                  htmlFor="universidades-nuevo-monto-costo"
                                  className="mb-1 block text-xs font-semibold text-[#0F172A]"
                                >
                                  Monto Referencia (USD) *
                                </label>
                                <input
                                  id="universidades-nuevo-monto-costo"
                                  name="universidades-nuevo-monto-costo"
                                  type="number"
                                  min="0.01"
                                  step="0.01"
                                  required
                                  value={nuevoMontoCosto}
                                  onChange={(e) => setNuevoMontoCosto(e.target.value)}
                                  placeholder="2520.00"
                                  className="h-9 w-full rounded-lg border border-[#E2E8F0] px-3 font-mono text-xs tabular-nums focus:border-[#F97316] focus:outline-none"
                                />
                              </div>
                              <button
                                type="submit"
                                disabled={publicandoCosto}
                                className="h-9 rounded-lg bg-[#F97316] px-4 text-xs font-semibold text-white hover:bg-[#EA580C] disabled:opacity-60"
                              >
                                {publicandoCosto ? "Publicando..." : "Publicar nueva versión"}
                              </button>
                            </div>
                          </form>
                        )}
                      </div>
                    )}
                  </>
                )}
              </section>
            </>
          )}
        </div>
      </div>

      <RegistrarUniversidadModal
        open={modalUniversidad}
        onClose={() => setModalUniversidad(false)}
        onSuccess={(creada) => {
          setMensajeExito(`Universidad ${creada.nombre} registrada correctamente.`);
          setSeleccionadaId(creada.id);
          void cargarUniversidades();
          void cargarDetalle(creada.id);
        }}
      />

      {detalle && (
        <>
          <NuevoConvenioModal
            open={modalConvenio}
            onClose={() => setModalConvenio(false)}
            universidadId={detalle.id}
            universidadNombre={detalle.nombre}
            onSuccess={(c) => {
              setMensajeExito(`Convenio ${c.numeroConvenio} registrado.`);
              void cargarUniversidades();
              void cargarDetalle(detalle.id);
            }}
          />

          <AgregarCarreraModal
            open={modalCarrera}
            onClose={() => setModalCarrera(false)}
            universidadId={detalle.id}
            universidadNombre={detalle.nombre}
            onSuccess={(carrera) => {
              setMensajeExito(`Carrera ${carrera.nombre} agregada.`);
              setCarreraSeleccionadaId(carrera.id);
              void cargarUniversidades();
              void cargarDetalle(detalle.id);
            }}
          />
        </>
      )}
    </div>
  );
}
