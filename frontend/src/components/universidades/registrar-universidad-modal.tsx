"use client";

import { useEffect, useMemo, useState } from "react";
import { textoVisible } from "@/lib/presentacion";
import { AlertTriangle, X } from "lucide-react";
import { FileUploadDropzone } from "@/components/ui/file-upload-dropzone";
import { Modal } from "@/components/ui/modal";
import { ApiProblemError } from "@/lib/api/problem-details";
import type { UniversidadDetalleDto } from "@/lib/api/ms-prg/types";
import { registrarUniversidadConvenio } from "@/lib/api/ms-prg/universidades.service";
import { firebaseStorageAdapter } from "@/lib/storage/firebase-storage.adapter";
import { formatearTelefono } from "@/lib/validation/donantes-form";
import {
  validarBancoCuenta,
  validarCodigoInstitucional,
  validarDireccionUniversidad,
  validarEmail,
  validarFechaFinConvenio,
  validarFechaObligatoria,
  validarIdentificacionFiscal,
  validarNombreEnlace,
  validarNombreUniversidad,
  validarNumeroConvenio,
  validarNumeroCuenta,
  validarTelefono,
  validarTerminosConvenio,
} from "@/lib/validation/universidades-form";

export interface RegistrarUniversidadModalProps {
  open: boolean;
  onClose: () => void;
  onSuccess: (universidad: UniversidadDetalleDto) => void;
}

type CampoUniversidad =
  | "codigoInstitucional"
  | "nombre"
  | "direccion"
  | "enlaceNombre"
  | "enlaceEmail"
  | "enlaceTelefono"
  | "banco"
  | "numeroCuentaCifrado"
  | "rifTitular"
  | "numeroConvenio"
  | "fechaInicioConvenio"
  | "fechaFinConvenio"
  | "terminosResumen";

const TODOS_CAMPOS: Record<CampoUniversidad, boolean> = {
  codigoInstitucional: true,
  nombre: true,
  direccion: true,
  enlaceNombre: true,
  enlaceEmail: true,
  enlaceTelefono: true,
  banco: true,
  numeroCuentaCifrado: true,
  rifTitular: true,
  numeroConvenio: true,
  fechaInicioConvenio: true,
  fechaFinConvenio: true,
  terminosResumen: true,
};

function claseInput(tieneError: boolean, extra = ""): string {
  const borde = tieneError
    ? "border-[#EF4444] focus:border-[#DC2626] focus:ring-1 focus:ring-[#FCA5A5]"
    : "border-[#E2E8F0] focus:border-[#F97316]";
  return `${borde} ${extra}`.trim();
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
  const [tocados, setTocados] = useState<Partial<Record<CampoUniversidad, boolean>>>({});
  const [guardando, setGuardando] = useState(false);
  const [pasoActual, setPasoActual] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setPasoActual(null);
    setTocados({});
  }, [open]);

  const erroresCampos = useMemo<Record<CampoUniversidad, string | null>>(
    () => ({
      codigoInstitucional: validarCodigoInstitucional(codigoInstitucional),
      nombre: validarNombreUniversidad(nombre),
      direccion: validarDireccionUniversidad(direccion),
      enlaceNombre: validarNombreEnlace(enlaceNombre),
      enlaceEmail: validarEmail(enlaceEmail),
      enlaceTelefono: validarTelefono(enlaceTelefono),
      banco: incluirCuenta ? validarBancoCuenta(banco) : null,
      numeroCuentaCifrado: incluirCuenta ? validarNumeroCuenta(numeroCuentaCifrado) : null,
      rifTitular: incluirCuenta ? validarIdentificacionFiscal(rifTitular) : null,
      numeroConvenio: validarNumeroConvenio(numeroConvenio),
      fechaInicioConvenio: validarFechaObligatoria(fechaInicioConvenio, "fecha de inicio"),
      fechaFinConvenio: validarFechaFinConvenio(fechaInicioConvenio, fechaFinConvenio),
      terminosResumen: validarTerminosConvenio(terminosResumen),
    }),
    [
      codigoInstitucional,
      nombre,
      direccion,
      enlaceNombre,
      enlaceEmail,
      enlaceTelefono,
      incluirCuenta,
      banco,
      numeroCuentaCifrado,
      rifTitular,
      numeroConvenio,
      fechaInicioConvenio,
      fechaFinConvenio,
      terminosResumen,
    ],
  );

  const formularioValido = useMemo(
    () => Object.values(erroresCampos).every((msg) => msg === null),
    [erroresCampos],
  );

  function marcarTocado(campo: CampoUniversidad) {
    setTocados((prev) => (prev[campo] ? prev : { ...prev, [campo]: true }));
  }

  function errorVisible(campo: CampoUniversidad): string | null {
    if (
      campo === "codigoInstitucional" &&
      error instanceof ApiProblemError &&
      error.codigo === "CODIGO_INSTITUCIONAL_DUPLICADO"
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
    setError(null);
    setTocados(TODOS_CAMPOS);

    if (!formularioValido) {
      return;
    }

    if (!archivoPdf) {
      setError(new Error("Debes adjuntar el documento PDF del convenio inicial."));
      return;
    }

    setGuardando(true);
    try {
      setPasoActual("Subiendo PDF de convenio...");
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
              rifTitular: rifTitular.trim().toUpperCase(),
            }
          : null,
        numeroConvenio: numeroConvenio.trim().toUpperCase(),
        terminosResumen: terminosResumen.trim(),
        fechaInicioConvenio,
        fechaFinConvenio,
        urlDocumentoPdfFirebase: carga.uri,
        permiteIntercambioAutomaticoDatos: permiteIntercambio,
      });

      setCodigoInstitucional("");
      setNombre("");
      setDireccion("");
      setEnlaceNombre("");
      setEnlaceEmail("");
      setEnlaceTelefono("");
      setIncluirCuenta(false);
      setBanco("");
      setTipoCuenta("CORRIENTE");
      setNumeroCuentaCifrado("");
      setRifTitular("");
      setNumeroConvenio("");
      setTerminosResumen("");
      setFechaInicioConvenio("");
      setFechaFinConvenio("");
      setArchivoPdf(null);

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
        <div className="flex w-full flex-wrap items-center justify-end gap-3">
          {mensajeErrorServidor && (
            <div
              role="alert"
              className="mr-auto flex min-w-0 flex-1 items-center gap-2 rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3 py-2 text-xs font-medium text-[#991B1B]"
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
          <div className="flex shrink-0 items-center gap-2.5">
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
          </div>
        </div>
      }
    >
      <form
        id="form-registrar-universidad"
        onSubmit={manejarSubmit}
        noValidate
        className="space-y-5"
      >
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Código Institucional *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("codigoInstitucional"))}
              value={codigoInstitucional}
              onChange={(e) => {
                setCodigoInstitucional(e.target.value.replace(/[^A-Za-z0-9-]/g, "").toUpperCase());
                marcarTocado("codigoInstitucional");
                if (
                  error instanceof ApiProblemError &&
                  error.codigo === "CODIGO_INSTITUCIONAL_DUPLICADO"
                ) {
                  setError(null);
                }
              }}
              onBlur={() => marcarTocado("codigoInstitucional")}
              placeholder="UCAB"
              className={claseInput(
                Boolean(errorVisible("codigoInstitucional")),
                "h-10 w-full rounded-lg border px-3 font-mono text-sm uppercase focus:outline-none",
              )}
            />
            {errorVisible("codigoInstitucional") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("codigoInstitucional")}
              </p>
            )}
          </div>
          <div className="sm:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">Nombre *</label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("nombre"))}
              value={nombre}
              onChange={(e) => {
                setNombre(e.target.value);
                marcarTocado("nombre");
              }}
              onBlur={() => marcarTocado("nombre")}
              placeholder="Universidad Católica Andrés Bello"
              className={claseInput(
                Boolean(errorVisible("nombre")),
                "h-10 w-full rounded-lg border px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("nombre") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("nombre")}
              </p>
            )}
          </div>
          <div className="sm:col-span-3">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Dirección *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("direccion"))}
              value={direccion}
              onChange={(e) => {
                setDireccion(e.target.value);
                marcarTocado("direccion");
              }}
              onBlur={() => marcarTocado("direccion")}
              placeholder="Av. Teherán, Montalbán, Caracas"
              className={claseInput(
                Boolean(errorVisible("direccion")),
                "h-10 w-full rounded-lg border px-3 text-sm focus:outline-none",
              )}
            />
            {errorVisible("direccion") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("direccion")}
              </p>
            )}
          </div>
        </div>

        <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <h3 className="mb-3 text-xs font-bold uppercase tracking-wider text-[#475569]">
            Contacto de Enlace Institucional
          </h3>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Nombre completo *
              </label>
              <input
                type="text"
                required
                aria-invalid={Boolean(errorVisible("enlaceNombre"))}
                value={enlaceNombre}
                onChange={(e) => {
                  setEnlaceNombre(e.target.value);
                  marcarTocado("enlaceNombre");
                }}
                onBlur={() => marcarTocado("enlaceNombre")}
                placeholder="Secretaría de Becas"
                className={claseInput(
                  Boolean(errorVisible("enlaceNombre")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
                )}
              />
              {errorVisible("enlaceNombre") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("enlaceNombre")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Correo electrónico *
              </label>
              <input
                type="email"
                inputMode="email"
                required
                aria-invalid={Boolean(errorVisible("enlaceEmail"))}
                value={enlaceEmail}
                onChange={(e) => {
                  setEnlaceEmail(e.target.value.replace(/\s+/g, ""));
                  marcarTocado("enlaceEmail");
                }}
                onBlur={() => marcarTocado("enlaceEmail")}
                placeholder="becas@universidad.edu.ve"
                className={claseInput(
                  Boolean(errorVisible("enlaceEmail")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
                )}
              />
              {errorVisible("enlaceEmail") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("enlaceEmail")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">Teléfono *</label>
              <input
                type="tel"
                inputMode="numeric"
                required
                aria-invalid={Boolean(errorVisible("enlaceTelefono"))}
                value={enlaceTelefono}
                onChange={(e) => {
                  setEnlaceTelefono(formatearTelefono(e.target.value));
                  marcarTocado("enlaceTelefono");
                }}
                onBlur={() => marcarTocado("enlaceTelefono")}
                placeholder="+58 414 3042916"
                className={claseInput(
                  Boolean(errorVisible("enlaceTelefono")),
                  "h-9 w-full rounded-lg border bg-white px-3 font-mono text-sm focus:outline-none",
                )}
              />
              {errorVisible("enlaceTelefono") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("enlaceTelefono")}
                </p>
              )}
            </div>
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
              <div>
                <label className="mb-1 block text-xs font-medium text-[#475569]">Banco *</label>
                <input
                  type="text"
                  required
                  aria-invalid={Boolean(errorVisible("banco"))}
                  value={banco}
                  onChange={(e) => {
                    setBanco(e.target.value);
                    marcarTocado("banco");
                  }}
                  onBlur={() => marcarTocado("banco")}
                  placeholder="Mercantil Banco Universal"
                  className={claseInput(
                    Boolean(errorVisible("banco")),
                    "h-9 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
                  )}
                />
                {errorVisible("banco") && (
                  <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                    {errorVisible("banco")}
                  </p>
                )}
              </div>
              <div>
                <label className="mb-1 block text-xs font-medium text-[#475569]">
                  Tipo de cuenta *
                </label>
                <select
                  value={tipoCuenta}
                  onChange={(e) => setTipoCuenta(e.target.value)}
                  className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm focus:border-[#F97316] focus:outline-none"
                >
                  <option value="CORRIENTE">Corriente</option>
                  <option value="AHORRO">Ahorro</option>
                </select>
              </div>
              <div>
                <label className="mb-1 block text-xs font-medium text-[#475569]">
                  Número de cuenta *
                </label>
                <input
                  type="text"
                  inputMode="numeric"
                  required
                  aria-invalid={Boolean(errorVisible("numeroCuentaCifrado"))}
                  value={numeroCuentaCifrado}
                  onChange={(e) => {
                    setNumeroCuentaCifrado(e.target.value.replace(/\D/g, "").slice(0, 24));
                    marcarTocado("numeroCuentaCifrado");
                  }}
                  onBlur={() => marcarTocado("numeroCuentaCifrado")}
                  placeholder="01050012345678901234"
                  className={claseInput(
                    Boolean(errorVisible("numeroCuentaCifrado")),
                    "h-9 w-full rounded-lg border bg-white px-3 font-mono text-sm focus:outline-none",
                  )}
                />
                {errorVisible("numeroCuentaCifrado") && (
                  <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                    {errorVisible("numeroCuentaCifrado")}
                  </p>
                )}
              </div>
              <div>
                <label className="mb-1 block text-xs font-medium text-[#475569]">
                  RIF titular *
                </label>
                <input
                  type="text"
                  required
                  aria-invalid={Boolean(errorVisible("rifTitular"))}
                  value={rifTitular}
                  onChange={(e) => {
                    setRifTitular(e.target.value.toUpperCase());
                    marcarTocado("rifTitular");
                  }}
                  onBlur={() => marcarTocado("rifTitular")}
                  placeholder="J-00012255-5"
                  className={claseInput(
                    Boolean(errorVisible("rifTitular")),
                    "h-9 w-full rounded-lg border bg-white px-3 font-mono text-sm focus:outline-none",
                  )}
                />
                {errorVisible("rifTitular") && (
                  <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                    {errorVisible("rifTitular")}
                  </p>
                )}
              </div>
            </div>
          )}
        </div>

        <div className="space-y-3 rounded-lg border border-[#FED7AA] bg-[#FFF7ED]/50 p-4">
          <h3 className="text-xs font-bold uppercase tracking-wider text-[#EA580C]">
            Convenio Inicial Vigente
          </h3>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-3">
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                N° de Convenio *
              </label>
              <input
                type="text"
                required
                aria-invalid={Boolean(errorVisible("numeroConvenio"))}
                value={numeroConvenio}
                onChange={(e) => {
                  setNumeroConvenio(e.target.value.replace(/[^A-Za-z0-9-]/g, "").toUpperCase());
                  marcarTocado("numeroConvenio");
                }}
                onBlur={() => marcarTocado("numeroConvenio")}
                placeholder="CONV-2026-01"
                className={claseInput(
                  Boolean(errorVisible("numeroConvenio")),
                  "h-9 w-full rounded-lg border bg-white px-3 font-mono text-sm focus:outline-none",
                )}
              />
              {errorVisible("numeroConvenio") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("numeroConvenio")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Fecha de inicio *
              </label>
              <input
                type="date"
                required
                aria-invalid={Boolean(errorVisible("fechaInicioConvenio"))}
                value={fechaInicioConvenio}
                onChange={(e) => {
                  setFechaInicioConvenio(e.target.value);
                  marcarTocado("fechaInicioConvenio");
                }}
                onBlur={() => marcarTocado("fechaInicioConvenio")}
                className={claseInput(
                  Boolean(errorVisible("fechaInicioConvenio")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
                )}
              />
              {errorVisible("fechaInicioConvenio") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("fechaInicioConvenio")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Fecha de fin *
              </label>
              <input
                type="date"
                required
                min={fechaInicioConvenio || undefined}
                aria-invalid={Boolean(errorVisible("fechaFinConvenio"))}
                value={fechaFinConvenio}
                onChange={(e) => {
                  setFechaFinConvenio(e.target.value);
                  marcarTocado("fechaFinConvenio");
                }}
                onBlur={() => marcarTocado("fechaFinConvenio")}
                className={claseInput(
                  Boolean(errorVisible("fechaFinConvenio")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm focus:outline-none",
                )}
              />
              {errorVisible("fechaFinConvenio") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("fechaFinConvenio")}
                </p>
              )}
            </div>
          </div>
          <div>
            <label className="mb-1 block text-xs font-medium text-[#475569]">
              Resumen de términos del convenio *
            </label>
            <textarea
              rows={2}
              required
              aria-invalid={Boolean(errorVisible("terminosResumen"))}
              value={terminosResumen}
              onChange={(e) => {
                setTerminosResumen(e.target.value);
                marcarTocado("terminosResumen");
              }}
              onBlur={() => marcarTocado("terminosResumen")}
              placeholder="Alcance de cobertura, condiciones académicas y renovación..."
              className={claseInput(
                Boolean(errorVisible("terminosResumen")),
                "w-full rounded-lg border bg-white px-3 py-2 text-sm focus:outline-none",
              )}
            />
            {errorVisible("terminosResumen") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("terminosResumen")}
              </p>
            )}
          </div>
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
