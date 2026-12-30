"use client";

import { useEffect, useMemo, useRef, useState } from "react";
import { textoVisible } from "@/lib/presentacion";
import { AlertTriangle, Building2, Check, ChevronDown, Search, X } from "lucide-react";
import { Drawer } from "@/components/ui/drawer";
import { FileUploadDropzone } from "@/components/ui/file-upload-dropzone";
import { ApiProblemError } from "@/lib/api/problem-details";
import { consultarDonantes, registrarAporteDonante } from "@/lib/api/ms-prg/donantes.service";
import type { AporteDonanteDto, DonanteResumenDto } from "@/lib/api/ms-prg/types";
import { firebaseStorageAdapter } from "@/lib/storage/firebase-storage.adapter";
import {
  sanitizarMontoDecimal,
  validarBancoEmisor,
  validarFechaAporte,
  validarMontoAporte,
  validarPeriodoAcademico,
  validarReferenciaBancaria,
} from "@/lib/validation/donantes-form";

export interface RegistrarAporteDrawerProps {
  open: boolean;
  onClose: () => void;
  donante: DonanteResumenDto | null;
  onSelectDonante?: (donante: DonanteResumenDto) => void;
  onSuccess: (aporte: AporteDonanteDto, donanteId: string) => void;
}

type CampoAporte =
  | "montoAporte"
  | "periodoAcademicoId"
  | "fechaAporte"
  | "bancoEmisor"
  | "numeroReferenciaBancaria";

const TODOS_CAMPOS_APORTE: Record<CampoAporte, boolean> = {
  montoAporte: true,
  periodoAcademicoId: true,
  fechaAporte: true,
  bancoEmisor: true,
  numeroReferenciaBancaria: true,
};

function claseInput(tieneError: boolean, extra = ""): string {
  const borde = tieneError
    ? "border-[#EF4444] focus:border-[#DC2626] focus:ring-1 focus:ring-[#FCA5A5]"
    : "border-[#E2E8F0] focus:border-[#F97316]";
  return `${borde} ${extra}`.trim();
}

export function RegistrarAporteDrawer({
  open,
  onClose,
  donante,
  onSelectDonante,
  onSuccess,
}: RegistrarAporteDrawerProps) {
  const [donanteActual, setDonanteActual] = useState<DonanteResumenDto | null>(donante);
  const [donantesActivos, setDonantesActivos] = useState<DonanteResumenDto[]>([]);
  const [cargandoDonantes, setCargandoDonantes] = useState(false);
  const [selectorAbierto, setSelectorAbierto] = useState(false);
  const [busquedaDonante, setBusquedaDonante] = useState("");
  const selectorRef = useRef<HTMLDivElement | null>(null);

  const [montoAporte, setMontoAporte] = useState("");
  const [periodoAcademicoId, setPeriodoAcademicoId] = useState("2026-2");
  const [fechaAporte, setFechaAporte] = useState(() => new Date().toISOString().slice(0, 10));
  const [bancoEmisor, setBancoEmisor] = useState("");
  const [numeroReferenciaBancaria, setNumeroReferenciaBancaria] = useState("");
  const [observaciones, setObservaciones] = useState("");
  const [archivo, setArchivo] = useState<File | null>(null);
  const [tocados, setTocados] = useState<Partial<Record<CampoAporte, boolean>>>({});
  const [subiendo, setSubiendo] = useState(false);
  const [pasoActual, setPasoActual] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    setDonanteActual(donante);
  }, [donante]);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setPasoActual(null);
    setTocados({});
    setSelectorAbierto(false);
    setBusquedaDonante("");
    setMontoAporte("");
    setBancoEmisor("");
    setNumeroReferenciaBancaria("");
    setObservaciones("");
    setArchivo(null);

    let cancelado = false;
    setCargandoDonantes(true);
    consultarDonantes({ pagina: 1, tamanoPagina: 100, estadoDonante: "ACTIVO" })
      .then((resp) => {
        if (!cancelado) {
          setDonantesActivos(resp.items);
        }
      })
      .catch(() => {
        if (!cancelado) {
          setDonantesActivos((prev) => prev);
        }
      })
      .finally(() => {
        if (!cancelado) {
          setCargandoDonantes(false);
        }
      });

    return () => {
      cancelado = true;
    };
  }, [open]);

  useEffect(() => {
    if (!selectorAbierto) return;
    function manejarClickFuera(event: MouseEvent) {
      if (selectorRef.current && !selectorRef.current.contains(event.target as Node)) {
        setSelectorAbierto(false);
      }
    }
    document.addEventListener("mousedown", manejarClickFuera);
    return () => document.removeEventListener("mousedown", manejarClickFuera);
  }, [selectorAbierto]);

  const donantesFiltrados = useMemo(() => {
    const q = busquedaDonante.trim().toLowerCase();
    if (!q) return donantesActivos;
    return donantesActivos.filter(
      (d) =>
        d.razonSocialNombre.toLowerCase().includes(q) ||
        d.identificacionFiscal.toLowerCase().includes(q),
    );
  }, [donantesActivos, busquedaDonante]);

  const erroresCampos = useMemo<Record<CampoAporte, string | null>>(
    () => ({
      montoAporte: validarMontoAporte(montoAporte),
      periodoAcademicoId: validarPeriodoAcademico(periodoAcademicoId),
      fechaAporte: validarFechaAporte(fechaAporte),
      bancoEmisor: validarBancoEmisor(bancoEmisor),
      numeroReferenciaBancaria: validarReferenciaBancaria(numeroReferenciaBancaria),
    }),
    [montoAporte, periodoAcademicoId, fechaAporte, bancoEmisor, numeroReferenciaBancaria],
  );

  const formularioValido = useMemo(
    () => Object.values(erroresCampos).every((msg) => msg === null),
    [erroresCampos],
  );

  function marcarTocado(campo: CampoAporte) {
    setTocados((prev) => (prev[campo] ? prev : { ...prev, [campo]: true }));
  }

  function errorVisible(campo: CampoAporte): string | null {
    if (
      campo === "numeroReferenciaBancaria" &&
      error instanceof ApiProblemError &&
      error.codigo === "REFERENCIA_DUPLICADA"
    ) {
      return textoVisible(error.detail ?? error.message, "El valor indicado ya está registrado.");
    }
    return tocados[campo] ? erroresCampos[campo] : null;
  }

  const mensajeErrorServidor = useMemo(() => {
    if (!error) return null;
    if (error instanceof ApiProblemError) {
      return error.detail ?? error.message;
    }
    return error instanceof Error ? error.message : "No se pudo completar la operación.";
  }, [error]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    if (!donanteActual) {
      setError(new Error("Debes seleccionar un donante activo antes de registrar el aporte."));
      return;
    }
    setError(null);
    setTocados(TODOS_CAMPOS_APORTE);

    if (!formularioValido) {
      return;
    }

    const montoNum = Number.parseFloat(montoAporte.replace(/,/g, ""));

    if (!archivo) {
      setError(
        new Error("Debes seleccionar el comprobante de transferencia antes de registrar el aporte."),
      );
      return;
    }

    setSubiendo(true);
    try {
      setPasoActual("Subiendo comprobante...");
      const resultadoCarga = await firebaseStorageAdapter.subirDocumento(archivo, {
        perfil: "comprobante-aporte",
        entidadId: donanteActual.id,
      });

      setPasoActual("Registrando aporte financiero...");
      const aporte = await registrarAporteDonante(donanteActual.id, {
        montoAporte: montoNum,
        moneda: "USD",
        periodoAcademicoId: periodoAcademicoId.trim(),
        fechaAporte: new Date(`${fechaAporte}T12:00:00Z`).toISOString(),
        bancoEmisor: bancoEmisor.trim(),
        numeroReferenciaBancaria: numeroReferenciaBancaria.trim().toUpperCase(),
        urlComprobanteFirebase: resultadoCarga.uri,
        observaciones: observaciones.trim() || null,
      });

      onSuccess(aporte, donanteActual.id);
      onClose();
    } catch (err) {
      // Mantiene abierto el drawer y preserva todos los campos del formulario.
      setError(err);
    } finally {
      setSubiendo(false);
      setPasoActual(null);
    }
  }

  return (
    <Drawer
      open={open}
      onClose={onClose}
      eyebrow="Operación de fondo · RF-13"
      title="Registrar Aporte Financiero"
      subtitle={
        donanteActual
          ? `${donanteActual.razonSocialNombre} · ${donanteActual.identificacionFiscal}`
          : "Selecciona un donante activo"
      }
      footer={
        <div className="flex w-full flex-col gap-2.5">
          {mensajeErrorServidor && (
            <div
              role="alert"
              className="flex items-center gap-2 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
            >
              <AlertTriangle className="h-4 w-4 shrink-0 text-[#DC2626]" />
              <span className="min-w-0 flex-1 leading-snug">
                {textoVisible(mensajeErrorServidor, "No se pudo completar la operación.")}
              </span>
              <button
                type="button"
                onClick={() => setError(null)}
                className="shrink-0 rounded p-0.5 text-[#991B1B]/70 hover:text-[#991B1B]"
                aria-label="Ocultar error"
              >
                <X className="h-3.5 w-3.5" />
              </button>
            </div>
          )}
          <div className="flex items-center justify-end gap-2.5">
            <button
              type="button"
              onClick={onClose}
              disabled={subiendo}
              className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
            >
              Cancelar
            </button>
            <button
              type="submit"
              form="form-registrar-aporte"
              disabled={subiendo || !donanteActual}
              className="h-10 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-70"
            >
              {subiendo ? pasoActual ?? "Procesando..." : "Confirmar y registrar aporte"}
            </button>
          </div>
        </div>
      }
    >
      <form id="form-registrar-aporte" onSubmit={manejarSubmit} noValidate className="space-y-4">
        <div ref={selectorRef} className="relative">
          <button
            type="button"
            disabled={subiendo}
            onClick={() => setSelectorAbierto((prev) => !prev)}
            aria-expanded={selectorAbierto}
            aria-haspopup="listbox"
            className="flex w-full items-center justify-between gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-left text-xs transition-colors hover:border-[#F97316] hover:bg-[#FFF7ED] disabled:opacity-60"
            title="Haz clic para cambiar de donante"
          >
            <span className="flex min-w-0 items-center gap-2">
              <Building2 className="h-4 w-4 shrink-0 text-[#F97316]" />
              {donanteActual ? (
                <>
                  <span className="truncate font-semibold text-[#0F172A]">
                    {donanteActual.razonSocialNombre}
                  </span>
                  <span className="text-[#CBD5E1]">•</span>
                  <span className="shrink-0 font-mono text-[#64748B]">
                    {donanteActual.identificacionFiscal}
                  </span>
                </>
              ) : (
                <span className="text-[#64748B]">Seleccionar donante activo...</span>
              )}
            </span>
            <span className="flex shrink-0 items-center gap-1 text-[11px] font-medium text-[#EA580C]">
              <span>Cambiar</span>
              <ChevronDown
                className={`h-3.5 w-3.5 transition-transform ${selectorAbierto ? "rotate-180" : ""}`}
              />
            </span>
          </button>

          {selectorAbierto && (
            <div
              role="listbox"
              aria-label="Seleccionar donante activo"
              className="absolute left-0 right-0 z-20 mt-1.5 overflow-hidden rounded-lg border border-[#E2E8F0] bg-white shadow-lg"
            >
              <div className="flex items-center gap-2 border-b border-[#E2E8F0] px-2.5 py-2">
                <Search className="h-3.5 w-3.5 text-[#94A3B8]" />
                <input
                  type="text"
                  value={busquedaDonante}
                  onChange={(e) => setBusquedaDonante(e.target.value)}
                  placeholder="Buscar donante por nombre o RIF..."
                  className="w-full bg-transparent text-xs text-[#0F172A] focus:outline-none"
                  autoFocus
                />
              </div>
              <div className="max-h-48 overflow-y-auto py-1">
                {cargandoDonantes ? (
                  <p className="px-3 py-2 text-xs text-[#64748B]">Cargando donantes activos...</p>
                ) : donantesFiltrados.length === 0 ? (
                  <p className="px-3 py-2 text-xs text-[#64748B]">
                    No hay donantes activos que coincidan.
                  </p>
                ) : (
                  donantesFiltrados.map((item) => {
                    const seleccionado = donanteActual?.id === item.id;
                    return (
                      <button
                        key={item.id}
                        type="button"
                        role="option"
                        aria-selected={seleccionado}
                        onClick={() => {
                          setDonanteActual(item);
                          onSelectDonante?.(item);
                          setSelectorAbierto(false);
                          setBusquedaDonante("");
                          setError(null);
                        }}
                        className={`flex w-full items-center justify-between gap-2 px-3 py-2 text-left text-xs transition-colors hover:bg-[#FFF7ED] ${
                          seleccionado ? "bg-[#FFF7ED]/70 font-semibold text-[#0F172A]" : "text-[#334155]"
                        }`}
                      >
                        <span className="min-w-0 truncate">
                          <span className="font-medium text-[#0F172A]">{item.razonSocialNombre}</span>
                          <span className="ml-2 font-mono text-[11px] text-[#64748B]">
                            {item.identificacionFiscal}
                          </span>
                        </span>
                        {seleccionado && <Check className="h-3.5 w-3.5 shrink-0 text-[#F97316]" />}
                      </button>
                    );
                  })
                )}
              </div>
            </div>
          )}
        </div>

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Monto del Aporte (USD) *
          </label>
          <div
            className={`flex overflow-hidden rounded-lg border ${
              errorVisible("montoAporte")
                ? "border-[#EF4444] focus-within:border-[#DC2626]"
                : "border-[#E2E8F0] focus-within:border-[#F97316]"
            }`}
          >
            <span className="inline-flex items-center bg-[#F1F5F9] px-3 text-sm font-semibold text-[#0F172A]">
              $
            </span>
            <input
              type="text"
              inputMode="decimal"
              required
              aria-invalid={Boolean(errorVisible("montoAporte"))}
              value={montoAporte}
              onChange={(e) => {
                setMontoAporte(sanitizarMontoDecimal(e.target.value));
                marcarTocado("montoAporte");
              }}
              onBlur={() => marcarTocado("montoAporte")}
              placeholder="35000.00"
              className="h-10 flex-1 bg-white px-3 text-sm font-bold text-[#0F172A] tabular-nums focus:outline-none"
            />
            <span className="inline-flex items-center bg-[#F1F5F9] px-3 text-xs font-semibold text-[#475569]">
              USD
            </span>
          </div>
          {errorVisible("montoAporte") && (
            <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
              {errorVisible("montoAporte")}
            </p>
          )}
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Período Académico *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("periodoAcademicoId"))}
              value={periodoAcademicoId}
              onChange={(e) => {
                setPeriodoAcademicoId(e.target.value.replace(/\s+/g, ""));
                marcarTocado("periodoAcademicoId");
              }}
              onBlur={() => marcarTocado("periodoAcademicoId")}
              placeholder="2026-2"
              className={claseInput(
                Boolean(errorVisible("periodoAcademicoId")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("periodoAcademicoId") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("periodoAcademicoId")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Fecha del Aporte *
            </label>
            <input
              type="date"
              required
              aria-invalid={Boolean(errorVisible("fechaAporte"))}
              value={fechaAporte}
              onChange={(e) => {
                setFechaAporte(e.target.value);
                marcarTocado("fechaAporte");
              }}
              onBlur={() => marcarTocado("fechaAporte")}
              className={claseInput(
                Boolean(errorVisible("fechaAporte")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("fechaAporte") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("fechaAporte")}
              </p>
            )}
          </div>
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Banco Emisor *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("bancoEmisor"))}
              value={bancoEmisor}
              onChange={(e) => {
                setBancoEmisor(e.target.value);
                marcarTocado("bancoEmisor");
              }}
              onBlur={() => marcarTocado("bancoEmisor")}
              placeholder="Mercantil Banco Universal"
              className={claseInput(
                Boolean(errorVisible("bancoEmisor")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("bancoEmisor") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("bancoEmisor")}
              </p>
            )}
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              N° Referencia Bancaria *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("numeroReferenciaBancaria"))}
              value={numeroReferenciaBancaria}
              onChange={(e) => {
                setNumeroReferenciaBancaria(
                  e.target.value.replace(/[^A-Za-z0-9-]/g, "").toUpperCase(),
                );
                marcarTocado("numeroReferenciaBancaria");
                if (
                  error instanceof ApiProblemError &&
                  error.codigo === "REFERENCIA_DUPLICADA"
                ) {
                  setError(null);
                }
              }}
              onBlur={() => marcarTocado("numeroReferenciaBancaria")}
              placeholder="TRF-2026-8849210"
              className={claseInput(
                Boolean(errorVisible("numeroReferenciaBancaria")),
                "h-10 w-full rounded-lg border bg-white px-3 font-mono text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("numeroReferenciaBancaria") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("numeroReferenciaBancaria")}
              </p>
            )}
          </div>
        </div>

        <FileUploadDropzone
          perfil="comprobante-aporte"
          entidadId={donanteActual?.id ?? "borrador"}
          file={archivo}
          onSelectFile={setArchivo}
          label="Comprobante de Transferencia"
          disabled={subiendo}
        />

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Observaciones Contables (opcional)
          </label>
          <textarea
            rows={3}
            value={observaciones}
            onChange={(e) => setObservaciones(e.target.value)}
            placeholder="Destino sugerido o notas de conciliación..."
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
          />
        </div>
      </form>
    </Drawer>
  );
}
