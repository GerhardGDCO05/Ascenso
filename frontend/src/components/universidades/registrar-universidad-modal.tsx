"use client";

import { useEffect, useState } from "react";
import { FileUploadDropzone } from "@/components/ui/file-upload-dropzone";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import type { UniversidadDetalleDto } from "@/lib/api/ms-prg/types";
import { registrarUniversidadConvenio } from "@/lib/api/ms-prg/universidades.service";
import { firebaseStorageAdapter } from "@/lib/storage/firebase-storage.adapter";

export interface RegistrarUniversidadModalProps {
  open: boolean;
  onClose: () => void;
  onSuccess: (universidad: UniversidadDetalleDto) => void;
}

export function RegistrarUniversidadModal({
  open,
  onClose,
  onSuccess,
}: RegistrarUniversidadModalProps) {
  const [codigoInstitucional, setCodigoInstitucional] = useState("");
  const [nombre, setNombre] = useState("");
  const [direccion, setDireccion] = useState("");
  const [enlaceNombre, setEnlaceNombre] = useState("");
  const [enlaceEmail, setEnlaceEmail] = useState("");
  const [enlaceTelefono, setEnlaceTelefono] = useState("");
  const [incluirCuenta, setIncluirCuenta] = useState(false);
  const [banco, setBanco] = useState("");
  const [tipoCuenta, setTipoCuenta] = useState("CORRIENTE");
  const [numeroCuentaCifrado, setNumeroCuentaCifrado] = useState("");
  const [rifTitular, setRifTitular] = useState("");
  const [numeroConvenio, setNumeroConvenio] = useState("");
  const [terminosResumen, setTerminosResumen] = useState("");
  const [fechaInicioConvenio, setFechaInicioConvenio] = useState("");
  const [fechaFinConvenio, setFechaFinConvenio] = useState("");
  const [permiteIntercambio, setPermiteIntercambio] = useState(true);
  const [archivoPdf, setArchivoPdf] = useState<File | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [pasoActual, setPasoActual] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setPasoActual(null);
  }, [open]);

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);

    if (!archivoPdf) {
      setError(new Error("Debes adjuntar el documento PDF del convenio inicial."));
      return;
    }

    if (fechaFinConvenio <= fechaInicioConvenio) {
      setError(new Error("La fecha de fin del convenio debe ser posterior a la fecha de inicio."));
      return;
    }

    setGuardando(true);
    try {
      setPasoActual("Subiendo PDF de convenio a Firebase Storage...");
      const codigoSeguro = codigoInstitucional.trim().toUpperCase().replace(/[^A-Z0-9_-]/g, "-");
      const carga = await firebaseStorageAdapter.subirDocumento(archivoPdf, {
        perfil: "convenio-universidad",
        entidadId: codigoSeguro || "nueva-universidad",
      });

      setPasoActual("Registrando universidad aliada...");
      const creada = await registrarUniversidadConvenio({
        codigoInstitucional: codigoInstitucional.trim().toUpperCase(),
        nombre: nombre.trim(),
        direccion: direccion.trim(),
        contactoEnlace: {
          nombre: enlaceNombre.trim(),
          email: enlaceEmail.trim(),
          telefono: enlaceTelefono.trim(),
        },
        cuentaBancariaInstitucional: incluirCuenta
          ? {
              banco: banco.trim(),
              tipoCuenta: tipoCuenta.trim(),
              numeroCuentaCifrado: numeroCuentaCifrado.trim(),
              rifTitular: rifTitular.trim(),
            }
          : null,
        numeroConvenio: numeroConvenio.trim(),
        terminosResumen: terminosResumen.trim(),
        fechaInicioConvenio,
        fechaFinConvenio,
        urlDocumentoPdfFirebase: carga.uri,
        permiteIntercambioAutomaticoDatos: permiteIntercambio,
      });

      onSuccess(creada);
      onClose();
    } catch (err) {
      setError(err);
    } finally {
      setGuardando(false);
      setPasoActual(null);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow="Registro institucional · RF-14"
      title="Registrar Universidad Aliada y Convenio Inicial"
      subtitle="Requiere código institucional único y documento PDF del convenio marco vigente."
      maxWidthClass="max-w-3xl"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="h-10 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-medium text-[#0F172A] hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-registrar-universidad"
            disabled={guardando}
            className="h-10 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white hover:bg-[#EA580C] disabled:opacity-70"
          >
            {guardando ? pasoActual ?? "Guardando..." : "Registrar universidad"}
          </button>
        </>
      }
    >
      <form id="form-registrar-universidad" onSubmit={manejarSubmit} className="space-y-5">
        <ProblemAlert error={error} onDismiss={() => setError(null)} />

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Código Institucional *
            </label>
            <input
              type="text"
              required
              value={codigoInstitucional}
              onChange={(e) => setCodigoInstitucional(e.target.value)}
              placeholder="UCAB"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 font-mono text-sm uppercase focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div className="sm:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Nombre *</label>
            <input
              type="text"
              required
              value={nombre}
              onChange={(e) => setNombre(e.target.value)}
              placeholder="Universidad Católica Andrés Bello"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <div className="sm:col-span-3">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Dirección *
            </label>
            <input
              type="text"
              required
              value={direccion}
              onChange={(e) => setDireccion(e.target.value)}
              placeholder="Av. Teherán, Montalbán, Caracas"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <h3 className="mb-3 text-xs font-bold uppercase tracking-wider text-[#475569]">
            Contacto de Enlace Institucional
          </h3>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <input
              type="text"
              required
              value={enlaceNombre}
              onChange={(e) => setEnlaceNombre(e.target.value)}
              placeholder="Nombre completo *"
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
            <input
              type="email"
              required
              value={enlaceEmail}
              onChange={(e) => setEnlaceEmail(e.target.value)}
              placeholder="Correo enlace *"
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
            <input
              type="tel"
              required
              value={enlaceTelefono}
              onChange={(e) => setEnlaceTelefono(e.target.value)}
              placeholder="Teléfono *"
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
        </div>

        <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <label className="flex cursor-pointer items-center gap-2 text-xs font-bold uppercase tracking-wider text-[#475569]">
            <input
              type="checkbox"
              checked={incluirCuenta}
              onChange={(e) => setIncluirCuenta(e.target.checked)}
              className="accent-[#F97316]"
            />
            Incluir cuenta bancaria institucional (opcional)
          </label>
          {incluirCuenta && (
            <div className="mt-3 grid grid-cols-1 gap-3 sm:grid-cols-2">
              <input
                type="text"
                required
                value={banco}
                onChange={(e) => setBanco(e.target.value)}
                placeholder="Banco *"
                className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
              />
              <input
                type="text"
                required
                value={tipoCuenta}
                onChange={(e) => setTipoCuenta(e.target.value)}
                placeholder="Tipo de cuenta *"
                className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
              />
              <input
                type="text"
                required
                value={numeroCuentaCifrado}
                onChange={(e) => setNumeroCuentaCifrado(e.target.value)}
                placeholder="Número de cuenta *"
                className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 font-mono text-sm focus:border-[#F97316] focus:outline-none"
              />
              <input
                type="text"
                required
                value={rifTitular}
                onChange={(e) => setRifTitular(e.target.value)}
                placeholder="RIF titular *"
                className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 font-mono text-sm focus:border-[#F97316] focus:outline-none"
              />
            </div>
          )}
        </div>

        <div className="space-y-3 rounded-lg border border-[#FED7AA] bg-[#FFF7ED]/50 p-4">
          <h3 className="text-xs font-bold uppercase tracking-wider text-[#EA580C]">
            Convenio Inicial Vigente
          </h3>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <input
              type="text"
              required
              value={numeroConvenio}
              onChange={(e) => setNumeroConvenio(e.target.value)}
              placeholder="N° Convenio (CONV-2026-01) *"
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 font-mono text-sm focus:border-[#F97316] focus:outline-none"
            />
            <input
              type="date"
              required
              value={fechaInicioConvenio}
              onChange={(e) => setFechaInicioConvenio(e.target.value)}
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
            <input
              type="date"
              required
              value={fechaFinConvenio}
              onChange={(e) => setFechaFinConvenio(e.target.value)}
              className="h-9 rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
            />
          </div>
          <textarea
            rows={2}
            required
            value={terminosResumen}
            onChange={(e) => setTerminosResumen(e.target.value)}
            placeholder="Resumen de términos del convenio *"
            className="w-full rounded-lg border border-[#E2E8F0] bg-white px-3 py-2 text-sm focus:border-[#F97316] focus:outline-none"
          />
          <label className="flex cursor-pointer items-center gap-2 text-xs text-[#475569]">
            <input
              type="checkbox"
              checked={permiteIntercambio}
              onChange={(e) => setPermiteIntercambio(e.target.checked)}
              className="accent-[#F97316]"
            />
            Permite intercambio automático de datos académicos
          </label>
          <FileUploadDropzone
            perfil="convenio-universidad"
            entidadId={codigoInstitucional || "nueva-universidad"}
            file={archivoPdf}
            onSelectFile={setArchivoPdf}
            label="Documento PDF del Convenio"
            disabled={guardando}
          />
        </div>
      </form>
    </Modal>
  );
}
