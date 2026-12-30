"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useState, type FormEvent } from "react";
import Link from "next/link";
import { ArrowLeft, CheckCircle2, EyeOff, HeartHandshake, Plus, RefreshCw, ShieldCheck, X } from "lucide-react";
import { formatearFechaHora } from "@/components/auditoria/auditoria-utils";
import { Badge } from "@/components/ui/badge";
import { EmptyState } from "@/components/ui/empty-state";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import {
  listarMisConsentimientos,
  otorgarConsentimiento,
  revocarConsentimiento,
} from "@/lib/api/ms-aud/consentimientos.service";
import type { ConsentimientoDto } from "@/lib/api/ms-aud/types";
import { consultarBecas } from "@/lib/api/ms-becas/becas.service";
import type { BecaResumenDto } from "@/lib/api/ms-becas/types";
import { obtenerDonantePorId } from "@/lib/api/ms-prg/donantes.service";
import { obtenerProgramaPorId } from "@/lib/api/ms-prg/programas.service";

const ALCANCE_POR_DEFECTO =
  "Autorizo que mi caso aparezca en el reporte de impacto de este donante con mi programa, universidad, carrera, rango de ingreso familiar y último promedio. No se compartirán mi nombre, cédula ni ingreso exacto.";

const MAXIMO_ALCANCE = 500;

interface OpcionDonante {
  donanteId: string;
  nombre: string;
}

const CLASE_CAMPO =
  "w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none";

/**
 * HU-33A (`RF-33`): el becario decide si su caso aparece de forma individual en el
 * reporte de impacto de cada donante que financia su programa, y puede revocarlo.
 */
export function MisConsentimientosView() {
  const [consentimientos, setConsentimientos] = useState<ConsentimientoDto[]>([]);
  const [becas, setBecas] = useState<BecaResumenDto[]>([]);
  const [donantesPorPrograma, setDonantesPorPrograma] = useState<Map<string, OpcionDonante[]>>(new Map());
  const [nombresDonantes, setNombresDonantes] = useState<Map<string, string>>(new Map());
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const [modalAbierto, setModalAbierto] = useState(false);
  const [becaId, setBecaId] = useState("");
  const [donanteId, setDonanteId] = useState("");
  const [alcance, setAlcance] = useState(ALCANCE_POR_DEFECTO);
  const [guardando, setGuardando] = useState(false);
  const [errorModal, setErrorModal] = useState<unknown>(null);

  const [porRevocar, setPorRevocar] = useState<ConsentimientoDto | null>(null);
  const [revocando, setRevocando] = useState(false);
  const [errorRevocar, setErrorRevocar] = useState<unknown>(null);

  const cargar = useCallback(async () => {
    setCargando(true);
    setError(null);
    try {
      const [lista, paginaBecas] = await Promise.all([
        listarMisConsentimientos(),
        consultarBecas({ pagina: 1, tamanoPagina: 50 }),
      ]);
      setConsentimientos(lista);
      setBecas(paginaBecas.items);

      // Donantes que financian cada programa del becario (asignaciones vigentes de MS-PRG).
      const programas = [...new Set(paginaBecas.items.map((b) => b.programaBecaId))];
      const detalles = await Promise.allSettled(programas.map((id) => obtenerProgramaPorId(id)));
      const idsPorPrograma = new Map<string, string[]>();
      detalles.forEach((r, i) => {
        const programa = programas[i];
        if (r.status !== "fulfilled" || !programa) return;
        const ids = r.value.asignacionesFondo
          .filter((a) => String(a.estado).toUpperCase() !== "DESASIGNADA")
          .map((a) => a.donanteId);
        idsPorPrograma.set(programa, [...new Set(ids)]);
      });

      const todos = [...new Set([...idsPorPrograma.values()].flat().concat(lista.map((c) => c.donanteId)))];
      const nombres = await Promise.allSettled(todos.map((id) => obtenerDonantePorId(id)));
      const mapaNombres = new Map<string, string>();
      nombres.forEach((r, i) => {
        const id = todos[i];
        if (r.status === "fulfilled" && id) mapaNombres.set(id, r.value.razonSocialNombre);
      });
      setNombresDonantes(mapaNombres);
      setDonantesPorPrograma(
        new Map(
          [...idsPorPrograma].map(([programa, ids]) => [
            programa,
            ids.map((id, n) => ({ donanteId: id, nombre: mapaNombres.get(id) ?? `Donante ${n + 1} del programa` })),
          ]),
        ),
      );
    } catch (e) {
      setError(e);
    } finally {
      setCargando(false);
    }
  }, []);

  useEffect(() => {
    void cargar();
  }, [cargar]);

  const becasPorId = useMemo(() => new Map(becas.map((b) => [b.becaId, b])), [becas]);
  const becaSeleccionada = becasPorId.get(becaId);
  const opcionesDonante = becaSeleccionada ? donantesPorPrograma.get(becaSeleccionada.programaBecaId) ?? [] : [];
  const yaVigente = consentimientos.some((c) => c.vigente && c.becaId === becaId && c.donanteId === donanteId);

  const vigentes = consentimientos.filter((c) => c.vigente);
  const revocados = consentimientos.filter((c) => !c.vigente);

  function etiquetaBeca(id: string): string {
    const beca = becasPorId.get(id);
    const codigo = textoVisible(beca?.codigoBeca) || referenciaVisible(id, "Beca");
    return [codigo, textoVisible(beca?.nombrePrograma)].filter(Boolean).join(" · ");
  }

  function abrirModal() {
    const primera = becas[0];
    setBecaId(primera?.becaId ?? "");
    setDonanteId("");
    setAlcance(ALCANCE_POR_DEFECTO);
    setErrorModal(null);
    setModalAbierto(true);
  }

  async function guardar(evento: FormEvent) {
    evento.preventDefault();
    if (!becaId || !donanteId || !alcance.trim() || yaVigente) return;
    setGuardando(true);
    setErrorModal(null);
    try {
      await otorgarConsentimiento({ becaId, donanteId, alcanceConsentimiento: alcance.trim() });
      setModalAbierto(false);
      setMensajeExito("Listo: tu caso aparecerá en el próximo reporte de impacto de ese donante.");
      await cargar();
    } catch (e) {
      setErrorModal(e);
    } finally {
      setGuardando(false);
    }
  }

  async function confirmarRevocacion() {
    if (!porRevocar) return;
    setRevocando(true);
    setErrorRevocar(null);
    try {
      await revocarConsentimiento(porRevocar.id);
      setPorRevocar(null);
      setMensajeExito("Revocaste el consentimiento: tu caso ya no aparecerá en los próximos reportes de ese donante.");
      await cargar();
    } catch (e) {
      setErrorRevocar(e);
    } finally {
      setRevocando(false);
    }
  }

  return (
    <div className="space-y-6">
      <Link
        href="/mis-becas"
        className="inline-flex items-center gap-1.5 text-xs font-semibold text-[#475569] hover:text-[#EA580C]"
      >
        <ArrowLeft className="h-3.5 w-3.5" /> Volver a Mis Becas
      </Link>

      <section className="flex flex-col justify-between gap-4 sm:flex-row sm:items-end">
        <div>
          <div className="mb-1 flex items-center gap-2">
            <Badge variant="primary">Privacidad</Badge>
            <span className="text-xs text-[#64748B]">Reportes de impacto a donantes</span>
          </div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mis Consentimientos
          </h1>
          <p className="mt-1 max-w-2xl text-sm leading-6 text-[#475569]">
            Los donantes solo reciben datos agregados. Si quieres, puedes autorizar que tu caso aparezca de forma
            individual en el reporte de un donante que financia tu beca. Puedes revocarlo cuando quieras.
          </p>
        </div>
        <div className="flex flex-wrap items-center gap-2">
          <button
            type="button"
            onClick={() => void cargar()}
            disabled={cargando}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-medium text-[#475569] hover:bg-[#F1F5F9] hover:text-[#0F172A] disabled:opacity-60"
          >
            <RefreshCw className={`h-4 w-4 ${cargando ? "animate-spin" : ""}`} />
            Actualizar
          </button>
          <button
            type="button"
            onClick={abrirModal}
            disabled={cargando || becas.length === 0}
            className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white shadow-xs hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
          >
            <Plus className="h-4 w-4" />
            Dar consentimiento
          </button>
        </div>
      </section>

      {mensajeExito && (
        <div role="status" className="flex items-start gap-3 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-sm text-[#166534]">
          <CheckCircle2 className="mt-0.5 h-4 w-4 shrink-0" />
          <p className="flex-1 font-medium">{mensajeExito}</p>
          <button type="button" onClick={() => setMensajeExito(null)} aria-label="Cerrar aviso" className="rounded p-0.5 opacity-70 hover:opacity-100">
            <X className="h-4 w-4" />
          </button>
        </div>
      )}

      <ProblemAlert error={error} onDismiss={() => setError(null)} />

      {cargando ? (
        <div className="space-y-3">
          <Skeleton className="h-24 w-full rounded-xl" />
          <Skeleton className="h-24 w-full rounded-xl" />
        </div>
      ) : (
        <>
          <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
            <div className="flex items-center justify-between border-b border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
              <h2 className="flex items-center gap-2 text-sm font-semibold text-[#0F172A]">
                <ShieldCheck className="h-4 w-4 text-[#16A34A]" /> Vigentes
              </h2>
              <Badge variant="success">{vigentes.length}</Badge>
            </div>
            {vigentes.length === 0 ? (
              <div className="p-6">
                <EmptyState
                  icon={<EyeOff className="h-5 w-5" />}
                  title="No has autorizado a ningún donante"
                  description="Tu caso solo cuenta en los totales agregados, sin datos individuales."
                />
              </div>
            ) : (
              <ul className="divide-y divide-[#F1F5F9]">
                {vigentes.map((c) => (
                  <li key={c.id} className="flex flex-col gap-3 px-4 py-4 sm:flex-row sm:items-start sm:justify-between">
                    <div className="min-w-0">
                      <p className="flex items-center gap-2 text-sm font-semibold text-[#0F172A]">
                        <HeartHandshake className="h-4 w-4 text-[#F97316]" />
                        {nombresDonantes.get(c.donanteId) ?? "Donante de tu programa"}
                      </p>
                      <p className="mt-0.5 text-xs text-[#475569]">{etiquetaBeca(c.becaId)}</p>
                      <p className="mt-2 max-w-2xl text-xs text-[#64748B]">«{c.alcanceConsentimiento}»</p>
                      <p className="mt-1 text-[11px] text-[#94A3B8]">Otorgado el {formatearFechaHora(c.fechaConsentimiento)}</p>
                    </div>
                    <button
                      type="button"
                      onClick={() => {
                        setErrorRevocar(null);
                        setPorRevocar(c);
                      }}
                      className="inline-flex h-9 shrink-0 items-center rounded-lg border border-[#FECACA] bg-white px-3 text-xs font-semibold text-[#B91C1C] hover:bg-[#FEF2F2]"
                    >
                      Revocar
                    </button>
                  </li>
                ))}
              </ul>
            )}
          </section>

          {revocados.length > 0 && (
            <section className="overflow-hidden rounded-xl border border-[#E2E8F0] bg-white shadow-xs">
              <div className="flex items-center justify-between border-b border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3">
                <h2 className="text-sm font-semibold text-[#0F172A]">Revocados</h2>
                <Badge variant="neutral">{revocados.length}</Badge>
              </div>
              <ul className="divide-y divide-[#F1F5F9]">
                {revocados.map((c) => (
                  <li key={c.id} className="flex flex-wrap items-center justify-between gap-2 px-4 py-3 text-xs">
                    <span className="font-medium text-[#475569]">
                      {nombresDonantes.get(c.donanteId) ?? "Donante de tu programa"} · {etiquetaBeca(c.becaId)}
                    </span>
                    <span className="text-[#94A3B8]">Revocado el {formatearFechaHora(c.fechaRevocacion)}</span>
                  </li>
                ))}
              </ul>
            </section>
          )}

          {becas.length === 0 && !error && (
            <p className="text-xs text-[#64748B]">Podrás dar consentimientos cuando tengas una beca registrada.</p>
          )}
        </>
      )}

      <Modal
        open={modalAbierto}
        onClose={() => setModalAbierto(false)}
        eyebrow="Privacidad"
        title="Dar consentimiento a un donante"
        subtitle="Solo verá los datos que se indican abajo. Puedes revocarlo cuando quieras."
        footer={
          <div className="flex justify-end gap-2">
            <button
              type="button"
              onClick={() => setModalAbierto(false)}
              className="inline-flex h-10 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-consentimiento"
              disabled={guardando || !becaId || !donanteId || !alcance.trim() || yaVigente}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
            >
              {guardando && <RefreshCw className="h-4 w-4 animate-spin" />}
              Autorizar
            </button>
          </div>
        }
      >
        <form id="form-consentimiento" onSubmit={guardar} className="space-y-4">
          <ProblemAlert error={errorModal} />
          <label className="block text-xs font-semibold text-[#334155]">
            Beca
            <select
              value={becaId}
              onChange={(e) => {
                setBecaId(e.target.value);
                setDonanteId("");
              }}
              className={`${CLASE_CAMPO} mt-1.5 h-10`}
            >
              {becas.map((b) => (
                <option key={b.becaId} value={b.becaId}>
                  {etiquetaBeca(b.becaId)}
                </option>
              ))}
            </select>
          </label>
          <label className="block text-xs font-semibold text-[#334155]">
            Donante que financia tu programa
            <select
              value={donanteId}
              onChange={(e) => setDonanteId(e.target.value)}
              disabled={opcionesDonante.length === 0}
              className={`${CLASE_CAMPO} mt-1.5 h-10 disabled:bg-[#F1F5F9] disabled:text-[#94A3B8]`}
            >
              <option value="">{opcionesDonante.length === 0 ? "Tu programa aún no tiene donantes" : "Elige un donante"}</option>
              {opcionesDonante.map((d) => (
                <option key={d.donanteId} value={d.donanteId}>
                  {d.nombre}
                </option>
              ))}
            </select>
          </label>
          {yaVigente && (
            <p className="text-xs font-medium text-[#B45309]">Ya autorizaste a este donante para esta beca.</p>
          )}
          <label className="block text-xs font-semibold text-[#334155]">
            Qué autorizas
            <textarea
              value={alcance}
              maxLength={MAXIMO_ALCANCE}
              onChange={(e) => setAlcance(e.target.value)}
              rows={4}
              className={`${CLASE_CAMPO} mt-1.5 py-2 text-xs leading-5`}
            />
            <span className="mt-1 block text-right text-[11px] font-normal text-[#94A3B8]">
              {alcance.length}/{MAXIMO_ALCANCE}
            </span>
          </label>
        </form>
      </Modal>

      <Modal
        open={porRevocar !== null}
        onClose={() => setPorRevocar(null)}
        eyebrow="Revocar consentimiento"
        title={porRevocar ? nombresDonantes.get(porRevocar.donanteId) ?? "Donante de tu programa" : ""}
        subtitle="Tu caso dejará de aparecer en los próximos reportes de este donante. Los reportes ya emitidos no cambian."
        footer={
          <div className="flex justify-end gap-2">
            <button
              type="button"
              onClick={() => setPorRevocar(null)}
              className="inline-flex h-10 items-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC]"
            >
              Cancelar
            </button>
            <button
              type="button"
              onClick={() => void confirmarRevocacion()}
              disabled={revocando}
              className="inline-flex h-10 items-center gap-1.5 rounded-lg bg-[#DC2626] px-4 text-sm font-semibold text-white hover:bg-[#B91C1C] disabled:opacity-60"
            >
              {revocando && <RefreshCw className="h-4 w-4 animate-spin" />}
              Sí, revocar
            </button>
          </div>
        }
      >
        <ProblemAlert error={errorRevocar} />
      </Modal>
    </div>
  );
}
