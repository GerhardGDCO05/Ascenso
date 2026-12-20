"use client";

import { useEffect, useState } from "react";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import {
  actualizarContactoDonante,
  registrarDonante,
} from "@/lib/api/ms-prg/donantes.service";
import type { DonanteDetalleDto, TipoDonante } from "@/lib/api/ms-prg/types";

export interface DonanteModalProps {
  open: boolean;
  onClose: () => void;
  /** Si se pasa un donante existente, el modal opera en modo edición de contacto (`PUT .../contacto`). */
  donanteEditar: DonanteDetalleDto | null;
  onSuccess: (donante: DonanteDetalleDto, mensaje: string) => void;
}

const TIPOS_DONANTE: Array<{ value: TipoDonante; label: string; desc: string }> = [
  { value: "EMPRESA", label: "EMPRESA", desc: "Corporación / Jurídico" },
  { value: "ORGANIZACION", label: "ORGANIZACIÓN", desc: "Fundación / ONG" },
  { value: "EGRESADO_PERSONA", label: "PERSONA NATURAL", desc: "Egresado / Filántropo" },
];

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
  const [guardando, setGuardando] = useState(false);
  const [error, setError] = useState<unknown>(null);

  useEffect(() => {
    if (!open) return;
    setError(null);

    if (donanteEditar) {
      const tipo = donanteEditar.tipoDonante;
      setTipoDonante(
        tipo === "ORGANIZACION" || tipo === "EGRESADO_PERSONA" ? tipo : "EMPRESA",
      );
      setRazonSocialNombre(donanteEditar.razonSocialNombre);
      setIdentificacionFiscal(donanteEditar.identificacionFiscal);
      setEmail(donanteEditar.email);
      setTelefono(donanteEditar.telefono);
      setDireccionFiscal(donanteEditar.direccionFiscal);
      setNombreRepresentante(donanteEditar.contactoPrincipal?.nombreRepresentante ?? "");
      setCargo(donanteEditar.contactoPrincipal?.cargo ?? "");
      setEmailContacto(donanteEditar.contactoPrincipal?.emailContacto ?? "");
      setTelefonoContacto(donanteEditar.contactoPrincipal?.telefonoContacto ?? "");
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

  async function manejarSubmit(event: React.FormEvent) {
    event.preventDefault();
    setError(null);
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
          identificacionFiscal: identificacionFiscal.trim(),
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
        </>
      }
    >
      <form id="form-donante" onSubmit={manejarSubmit} className="space-y-5">
        <ProblemAlert error={error} onDismiss={() => setError(null)} />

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
              value={razonSocialNombre}
              onChange={(e) => setRazonSocialNombre(e.target.value)}
              placeholder="Ej. Empresas Polar C.A."
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] read-only:bg-[#F1F5F9] read-only:text-[#475569] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Identificación Fiscal (RIF / Cédula) *
            </label>
            <input
              type="text"
              required
              readOnly={esEdicion}
              value={identificacionFiscal}
              onChange={(e) => setIdentificacionFiscal(e.target.value)}
              placeholder="J-00006372-9"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 font-mono text-sm text-[#0F172A] read-only:bg-[#F1F5F9] read-only:text-[#475569] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Correo Electrónico Institucional *
            </label>
            <input
              type="email"
              required
              value={email}
              onChange={(e) => setEmail(e.target.value)}
              placeholder="alianzas@institucion.org"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Teléfono Principal *
            </label>
            <input
              type="tel"
              required
              value={telefono}
              onChange={(e) => setTelefono(e.target.value)}
              placeholder="+58 212 555-0100"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
          </div>

          <div>
            <label className="mb-1 block text-xs font-semibold text-[#0F172A]">
              Dirección Fiscal / Sede *
            </label>
            <input
              type="text"
              required
              value={direccionFiscal}
              onChange={(e) => setDireccionFiscal(e.target.value)}
              placeholder="Av. Principal, Torre Corporativa, Caracas"
              className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
            />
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
                value={nombreRepresentante}
                onChange={(e) => setNombreRepresentante(e.target.value)}
                placeholder="Dra. Valentina Castro"
                className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">Cargo *</label>
              <input
                type="text"
                required
                value={cargo}
                onChange={(e) => setCargo(e.target.value)}
                placeholder="Directora de RSE"
                className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Email Directo *
              </label>
              <input
                type="email"
                required
                value={emailContacto}
                onChange={(e) => setEmailContacto(e.target.value)}
                placeholder="vcastro@institucion.org"
                className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
              />
            </div>
            <div>
              <label className="mb-1 block text-xs font-medium text-[#475569]">
                Teléfono Directo *
              </label>
              <input
                type="tel"
                required
                value={telefonoContacto}
                onChange={(e) => setTelefonoContacto(e.target.value)}
                placeholder="+58 414 123-4567"
                className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
              />
            </div>
          </div>
        </div>
      </form>
    </Modal>
  );
}
