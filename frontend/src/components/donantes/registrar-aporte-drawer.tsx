"use client";

import { useEffect, useState } from "react";
import { Building2 } from "lucide-react";
import { Drawer } from "@/components/ui/drawer";
import { FileUploadDropzone } from "@/components/ui/file-upload-dropzone";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { registrarAporteDonante } from "@/lib/api/ms-prg/donantes.service";
import type { AporteDonanteDto, DonanteResumenDto } from "@/lib/api/ms-prg/types";
import { firebaseStorageAdapter } from "@/lib/storage/firebase-storage.adapter";

export interface RegistrarAporteDrawerProps {
  open: boolean;
  onClose: () => void;
  donante: DonanteResumenDto | null;
  onSuccess: (aporte: AporteDonanteDto) => void;
}

export function RegistrarAporteDrawer({
  open,
  onClose,
  donante,
  onSuccess,
}: RegistrarAporteDrawerProps) {
  const [montoAporte, setMontoAporte] = useState("");
  const [periodoAcademicoId, setPeriodoAcademicoId] = useState("2026-2");
  const [fechaAporte, setFechaAporte] = useState(() => new Date().toISOString().slice(0, 10));
  const [bancoEmisor, setBancoEmisor] = useState("");
  const [numeroReferenciaBancaria, setNumeroReferenciaBancaria] = useState("");
  const [observaciones, setObservaciones] = useState("");
  const [archivo, setArchivo] = useState<File | null>(null);
  const [subiendo, setSubiendo] = useState(false);
  const [pasoActual, setPasoActual] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setPasoActual(null);
    setMontoAporte("");
    setBancoEmisor("");
    setNumeroReferenciaBancaria("");
    setObservaciones("");
    setArchivo(null);
  }, [open, donante?.id]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    if (!donante) return;
    setError(null);

    const montoNum = Number.parseFloat(montoAporte.replace(/,/g, ""));
    if (!Number.isFinite(montoNum) || montoNum <= 0) {
      setError(new Error("El monto del aporte debe ser un número positivo mayor a 0."));
      return;
    }

    if (!archivo) {
      setError(
        new Error("Debes seleccionar el comprobante de transferencia antes de registrar el aporte."),
      );
      return;
    }

    setSubiendo(true);
    try {
      setPasoActual("Subiendo comprobante a Firebase Storage...");
      const resultadoCarga = await firebaseStorageAdapter.subirDocumento(archivo, {
        perfil: "comprobante-aporte",
        entidadId: donante.id,
      });

      setPasoActual("Registrando aporte financiero...");
      const aporte = await registrarAporteDonante(donante.id, {
        montoAporte: montoNum,
        moneda: "USD",
        periodoAcademicoId: periodoAcademicoId.trim(),
        fechaAporte: new Date(`${fechaAporte}T12:00:00Z`).toISOString(),
        bancoEmisor: bancoEmisor.trim(),
        numeroReferenciaBancaria: numeroReferenciaBancaria.trim(),
        urlComprobanteFirebase: resultadoCarga.uri,
        observaciones: observaciones.trim() || null,
      });

      onSuccess(aporte);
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
        donante
          ? `${donante.razonSocialNombre} · ${donante.identificacionFiscal}`
          : "Selecciona un donante activo"
      }
      footer={
        <>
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
            disabled={subiendo || !donante}
            className="h-10 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-70"
          >
            {subiendo ? pasoActual ?? "Procesando..." : "Confirmar y registrar aporte"}
          </button>
        </>
      }
    >
      <form id="form-registrar-aporte" onSubmit={manejarSubmit} className="space-y-4">
        {donante && (
          <div className="inline-flex items-center gap-2 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-1.5 text-xs">
            <Building2 className="h-4 w-4 text-[#F97316]" />
            <span className="font-semibold text-[#0F172A]">{donante.razonSocialNombre}</span>
            <span className="text-[#CBD5E1]">•</span>
            <span className="font-mono text-[#64748B]">{donante.identificacionFiscal}</span>
          </div>
        )}

        <ProblemAlert error={error} onDismiss={() => setError(null)} />

        <div>
          <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
            Monto del Aporte (USD) *
          </label>
          <div className="flex overflow-hidden rounded-lg border border-[#E2E8F0] focus-within:border-[#F97316]">
            <span className="inline-flex items-center bg-[#F1F5F9] px-3 text-sm font-semibold text-[#0F172A]">
              $
            </span>
            <input
              type="number"
              min="0.01"
              step="0.01"
              required
              value={montoAporte}
              onChange={(e) => setMontoAporte(e.target.value)}
              placeholder="35000.00"
              className="h-10 flex-1 bg-white px-3 text-sm font-bold text-[#0F172A] tabular-nums focus:outline-none"
            />
            <span className="inline-flex items-center bg-[#F1F5F9] px-3 text-xs font-semibold text-[#475569]">
              USD
            </span>
          </div>
        </div>

        <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Período Académico *
            </label>
            <input
              type="text"
              required
              value={periodoAcademicoId}
              onChange={(e) => setPeriodoAcademicoId(e.target.value)}
              placeholder="2026-2"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Fecha del Aporte *
            </label>
            <input
              type="date"
              required
              value={fechaAporte}
              onChange={(e) => setFechaAporte(e.target.value)}
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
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
              value={bancoEmisor}
              onChange={(e) => setBancoEmisor(e.target.value)}
              placeholder="Mercantil Banco Universal"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              N° Referencia Bancaria *
            </label>
            <input
              type="text"
              required
              value={numeroReferenciaBancaria}
              onChange={(e) => setNumeroReferenciaBancaria(e.target.value)}
              placeholder="TRF-2026-8849210"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 font-mono text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <FileUploadDropzone
          perfil="comprobante-aporte"
          entidadId={donante?.id ?? "borrador"}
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
