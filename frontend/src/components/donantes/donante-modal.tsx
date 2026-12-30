"use client";

import { useEffect, useMemo, useState } from "react";
import { textoVisible } from "@/lib/presentacion";
import { AlertTriangle, X } from "lucide-react";
import { Modal } from "@/components/ui/modal";
import { ApiProblemError } from "@/lib/api/problem-details";
import {
  actualizarContactoDonante,
  registrarDonante,
} from "@/lib/api/ms-prg/donantes.service";
import type { DonanteDetalleDto, TipoDonante } from "@/lib/api/ms-prg/types";
import {
  formatearTelefono,
  validarCargo,
  validarDireccionFiscal,
  validarEmail,
  validarIdentificacionFiscal,
  validarNombreRepresentante,
  validarRazonSocial,
  validarTelefono,
} from "@/lib/validation/donantes-form";

export interface DonanteModalProps {
  open: boolean;
  onClose: () => void;
  /** Si se pasa un donante existente, el modal opera en modo edición de contacto (`PUT .../contacto`). */
  donanteEditar: DonanteDetalleDto | null;
  onSuccess: (donante: DonanteDetalleDto, mensaje: string) => void;
}

type CampoDonante =
  | "razonSocialNombre"
  | "identificacionFiscal"
  | "email"
  | "telefono"
  | "direccionFiscal"
  | "nombreRepresentante"
  | "cargo"
  | "emailContacto"
  | "telefonoContacto";

const TIPOS_DONANTE: Array<{ value: TipoDonante; label: string; desc: string }> = [
  { value: "EMPRESA", label: "EMPRESA", desc: "Corporación / Jurídico" },
  { value: "ORGANIZACION", label: "ORGANIZACIÓN", desc: "Fundación / ONG" },
  { value: "EGRESADO_PERSONA", label: "PERSONA NATURAL", desc: "Egresado / Filántropo" },
];

const TODOS_CAMPOS_TOCADOS: Record<CampoDonante, boolean> = {
  razonSocialNombre: true,
  identificacionFiscal: true,
  email: true,
  telefono: true,
  direccionFiscal: true,
  nombreRepresentante: true,
  cargo: true,
  emailContacto: true,
  telefonoContacto: true,
};

function claseInput(tieneError: boolean, extra = ""): string {
  const borde = tieneError
    ? "border-[#EF4444] focus:border-[#DC2626] focus:ring-1 focus:ring-[#FCA5A5]"
    : "border-[#E2E8F0] focus:border-[#F97316]";
  return `${borde} ${extra}`.trim();
}

export function DonanteModal({ open, onClose, donanteEditar, onSuccess }: DonanteModalProps) {
  const esEdicion = Boolean(donanteEditar);

  const [tipoDonante, setTipoDonante] = useState<TipoDonante>("EMPRESA");
  const [razonSocialNombre, setRazonSocialNombre] = useState("");
  const [identificacionFiscal, setIdentificacionFiscal] = useState("");
  const [email, setEmail] = useState("");
  const [telefono, setTelefono] = useState("");
  const [direccionFiscal, setDireccionFiscal] = useState("");
  const [nombreRepresentante, setNombreRepresentante] = useState("");
  const [cargo, setCargo] = useState("");
  const [emailContacto, setEmailContacto] = useState("");
  const [telefonoContacto, setTelefonoContacto] = useState("");
  const [tocados, setTocados] = useState<Partial<Record<CampoDonante, boolean>>>({});
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);
    setTocados({});

    if (donanteEditar) {
      const tipo = donanteEditar.tipoDonante;
      setTipoDonante(
        tipo === "ORGANIZACION" || tipo === "EGRESADO_PERSONA" ? tipo : "EMPRESA",
      );
      setRazonSocialNombre(donanteEditar.razonSocialNombre);
      setIdentificacionFiscal(donanteEditar.identificacionFiscal);
      setEmail(donanteEditar.email);
      setTelefono(formatearTelefono(donanteEditar.telefono) || donanteEditar.telefono);
      setDireccionFiscal(donanteEditar.direccionFiscal);
      setNombreRepresentante(donanteEditar.contactoPrincipal?.nombreRepresentante ?? "");
      setCargo(donanteEditar.contactoPrincipal?.cargo ?? "");
      setEmailContacto(donanteEditar.contactoPrincipal?.emailContacto ?? "");
      const telContactoRaw = donanteEditar.contactoPrincipal?.telefonoContacto ?? "";
      setTelefonoContacto(formatearTelefono(telContactoRaw) || telContactoRaw);
    } else {
      setTipoDonante("EMPRESA");
      setRazonSocialNombre("");
      setIdentificacionFiscal("");
      setEmail("");
      setTelefono("");
      setDireccionFiscal("");
      setNombreRepresentante("");
      setCargo("");
      setEmailContacto("");
      setTelefonoContacto("");
    }
  }, [open, donanteEditar]);

  const erroresCampos = useMemo<Record<CampoDonante, string | null>>(
    () => ({
      razonSocialNombre: esEdicion ? null : validarRazonSocial(razonSocialNombre),
      identificacionFiscal: esEdicion ? null : validarIdentificacionFiscal(identificacionFiscal),
      email: validarEmail(email),
      telefono: validarTelefono(telefono),
      direccionFiscal: validarDireccionFiscal(direccionFiscal),
      nombreRepresentante: validarNombreRepresentante(nombreRepresentante),
      cargo: validarCargo(cargo),
      emailContacto: validarEmail(emailContacto),
      telefonoContacto: validarTelefono(telefonoContacto),
    }),
    [
      esEdicion,
      razonSocialNombre,
      identificacionFiscal,
      email,
      telefono,
      direccionFiscal,
      nombreRepresentante,
      cargo,
      emailContacto,
      telefonoContacto,
    ],
  );

  const formularioValido = useMemo(
    () => Object.values(erroresCampos).every((msg) => msg === null),
    [erroresCampos],
  );

  function marcarTocado(campo: CampoDonante) {
    setTocados((prev) => (prev[campo] ? prev : { ...prev, [campo]: true }));
  }

  function errorVisible(campo: CampoDonante): string | null {
    if (
      campo === "identificacionFiscal" &&
      error instanceof ApiProblemError &&
      error.codigo === "IDENTIFICACION_FISCAL_DUPLICADA"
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
    setTocados(TODOS_CAMPOS_TOCADOS);

    if (!formularioValido) {
      return;
    }

    setGuardando(true);

    try {
      const contactoPrincipal = {
        nombreRepresentante: nombreRepresentante.trim(),
        cargo: cargo.trim(),
        emailContacto: emailContacto.trim(),
        telefonoContacto: telefonoContacto.trim(),
      };

      if (donanteEditar) {
        const actualizado = await actualizarContactoDonante(donanteEditar.id, {
          email: email.trim(),
          telefono: telefono.trim(),
          direccionFiscal: direccionFiscal.trim(),
          contactoPrincipal,
        });
        onSuccess(actualizado, `Datos de contacto actualizados para ${actualizado.razonSocialNombre}.`);
      } else {
        const creado = await registrarDonante({
          tipoDonante,
          razonSocialNombre: razonSocialNombre.trim(),
          identificacionFiscal: identificacionFiscal.trim().toUpperCase(),
          email: email.trim(),
          telefono: telefono.trim(),
          direccionFiscal: direccionFiscal.trim(),
          contactoPrincipal,
        });
        onSuccess(creado, `Donante ${creado.razonSocialNombre} registrado correctamente.`);
      }
      onClose();
    } catch (err) {
      // Mantiene abierto el modal y conserva todos los campos ante errores 400/403/409/422.
      setError(err);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={onClose}
      eyebrow={esEdicion ? "Actualización de contacto" : "Ficha de afiliación"}
      title={esEdicion ? "Editar Contacto del Donante" : "Registrar Nuevo Donante Institucional"}
      subtitle={
        esEdicion
          ? "La razón social, el tipo y la identificación fiscal no se pueden modificar después del registro."
          : "Los donantes se crean en estado ACTIVO con saldo inicial $0.00 USD."
      }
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
              form="form-donante"
              disabled={guardando}
              className="h-10 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-70"
            >
              {guardando
                ? "Guardando..."
                : esEdicion
                  ? "Guardar contacto"
                  : "Guardar y crear ficha"}
            </button>
          </div>
        </div>
      }
    >
      <form id="form-donante" onSubmit={manejarSubmit} noValidate className="space-y-5">

        <div>
          <label className="mb-2 block text-xs font-semibold text-[#0F172A]">Tipo de Donante</label>
          <div className="grid grid-cols-1 gap-2.5 sm:grid-cols-3">
            {TIPOS_DONANTE.map((item) => {
              const seleccionado = tipoDonante === item.value;
              return (
                <label
                  key={item.value}
                  className={`flex flex-col items-center justify-center rounded-lg border p-3 text-center transition-colors ${
                    esEdicion ? "cursor-not-allowed opacity-70" : "cursor-pointer"
                  } ${
                    seleccionado
                      ? "border-[#FED7AA] bg-[#FFF7ED]"
                      : "border-[#E2E8F0] bg-[#F8FAFC] hover:bg-[#F1F5F9]"
                  }`}
                >
                  <input
                    type="radio"
                    name="tipoDonante"
                    value={item.value}
                    checked={seleccionado}
                    disabled={esEdicion}
                    onChange={() => setTipoDonante(item.value)}
                    className="mb-1 accent-[#F97316]"
                  />
                  <span className="text-xs font-bold text-[#0F172A]">{item.label}</span>
                  <span className="text-[11px] text-[#64748B]">{item.desc}</span>
                </label>
              );
            })}
          </div>
        </div>

        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div className="sm:col-span-2">
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Razón Social o Nombre Completo *
            </label>
            <input
              type="text"
              required
              readOnly={esEdicion}
              aria-invalid={Boolean(errorVisible("razonSocialNombre"))}
              value={razonSocialNombre}
              onChange={(e) => {
                setRazonSocialNombre(e.target.value);
                marcarTocado("razonSocialNombre");
              }}
              onBlur={() => marcarTocado("razonSocialNombre")}
              placeholder="Ej. Empresas Polar C.A."
              className={claseInput(
                Boolean(errorVisible("razonSocialNombre")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] read-only:bg-[#F1F5F9] read-only:text-[#475569] focus:outline-none",
              )}
            />
            {errorVisible("razonSocialNombre") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("razonSocialNombre")}
              </p>
            )}
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Identificación Fiscal (RIF / Cédula) *
            </label>
            <input
              type="text"
              required
              readOnly={esEdicion}
              aria-invalid={Boolean(errorVisible("identificacionFiscal"))}
              value={identificacionFiscal}
              onChange={(e) => {
                setIdentificacionFiscal(e.target.value.toUpperCase());
                marcarTocado("identificacionFiscal");
                if (
                  error instanceof ApiProblemError &&
                  error.codigo === "IDENTIFICACION_FISCAL_DUPLICADA"
                ) {
                  setError(null);
                }
              }}
              onBlur={() => marcarTocado("identificacionFiscal")}
              placeholder="J-00006372-9"
              className={claseInput(
                Boolean(errorVisible("identificacionFiscal")),
                "h-10 w-full rounded-lg border bg-white px-3 font-mono text-sm text-[#0F172A] read-only:bg-[#F1F5F9] read-only:text-[#475569] focus:outline-none",
              )}
            />
            {errorVisible("identificacionFiscal") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("identificacionFiscal")}
              </p>
            )}
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Correo Electrónico Institucional *
            </label>
            <input
              type="email"
              inputMode="email"
              autoComplete="email"
              required
              aria-invalid={Boolean(errorVisible("email"))}
              value={email}
              onChange={(e) => {
                setEmail(e.target.value.replace(/\s+/g, ""));
                marcarTocado("email");
              }}
              onBlur={() => marcarTocado("email")}
              placeholder="alianzas@institucion.org"
              className={claseInput(
                Boolean(errorVisible("email")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("email") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("email")}
              </p>
            )}
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Teléfono Principal *
            </label>
            <input
              type="tel"
              inputMode="numeric"
              autoComplete="tel"
              required
              aria-invalid={Boolean(errorVisible("telefono"))}
              value={telefono}
              onChange={(e) => {
                setTelefono(formatearTelefono(e.target.value));
                marcarTocado("telefono");
              }}
              onBlur={() => marcarTocado("telefono")}
              placeholder="+58 414 3042916"
              className={claseInput(
                Boolean(errorVisible("telefono")),
                "h-10 w-full rounded-lg border bg-white px-3 font-mono text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("telefono") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("telefono")}
              </p>
            )}
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Dirección Fiscal / Sede *
            </label>
            <input
              type="text"
              required
              aria-invalid={Boolean(errorVisible("direccionFiscal"))}
              value={direccionFiscal}
              onChange={(e) => {
                setDireccionFiscal(e.target.value);
                marcarTocado("direccionFiscal");
              }}
              onBlur={() => marcarTocado("direccionFiscal")}
              placeholder="Av. Principal, Torre Corporativa, Caracas"
              className={claseInput(
                Boolean(errorVisible("direccionFiscal")),
                "h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
              )}
            />
            {errorVisible("direccionFiscal") && (
              <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                {errorVisible("direccionFiscal")}
              </p>
            )}
          </div>
        </div>

        <div className="rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] p-4">
          <h3 className="mb-3 text-xs font-bold uppercase tracking-wider text-[#475569]">
            Contacto Principal / Representante
          </h3>
          <div className="grid grid-cols-1 gap-3 sm:grid-cols-2">
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Nombre Representante *
              </label>
              <input
                type="text"
                required
                aria-invalid={Boolean(errorVisible("nombreRepresentante"))}
                value={nombreRepresentante}
                onChange={(e) => {
                  setNombreRepresentante(e.target.value);
                  marcarTocado("nombreRepresentante");
                }}
                onBlur={() => marcarTocado("nombreRepresentante")}
                placeholder="Dra. Valentina Castro"
                className={claseInput(
                  Boolean(errorVisible("nombreRepresentante")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
                )}
              />
              {errorVisible("nombreRepresentante") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("nombreRepresentante")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">Cargo *</label>
              <input
                type="text"
                required
                aria-invalid={Boolean(errorVisible("cargo"))}
                value={cargo}
                onChange={(e) => {
                  setCargo(e.target.value);
                  marcarTocado("cargo");
                }}
                onBlur={() => marcarTocado("cargo")}
                placeholder="Directora de RSE"
                className={claseInput(
                  Boolean(errorVisible("cargo")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
                )}
              />
              {errorVisible("cargo") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("cargo")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Email Directo *
              </label>
              <input
                type="email"
                inputMode="email"
                required
                aria-invalid={Boolean(errorVisible("emailContacto"))}
                value={emailContacto}
                onChange={(e) => {
                  setEmailContacto(e.target.value.replace(/\s+/g, ""));
                  marcarTocado("emailContacto");
                }}
                onBlur={() => marcarTocado("emailContacto")}
                placeholder="vcastro@institucion.org"
                className={claseInput(
                  Boolean(errorVisible("emailContacto")),
                  "h-9 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] focus:outline-none",
                )}
              />
              {errorVisible("emailContacto") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("emailContacto")}
                </p>
              )}
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Teléfono Directo *
              </label>
              <input
                type="tel"
                inputMode="numeric"
                required
                aria-invalid={Boolean(errorVisible("telefonoContacto"))}
                value={telefonoContacto}
                onChange={(e) => {
                  setTelefonoContacto(formatearTelefono(e.target.value));
                  marcarTocado("telefonoContacto");
                }}
                onBlur={() => marcarTocado("telefonoContacto")}
                placeholder="+58 414 3042916"
                className={claseInput(
                  Boolean(errorVisible("telefonoContacto")),
                  "h-9 w-full rounded-lg border bg-white px-3 font-mono text-sm text-[#0F172A] focus:outline-none",
                )}
              />
              {errorVisible("telefonoContacto") && (
                <p role="alert" className="mt-1 text-xs font-medium text-[#DC2626]">
                  {errorVisible("telefonoContacto")}
                </p>
              )}
            </div>
          </div>
        </div>
      </form>
    </Modal>
  );
}
