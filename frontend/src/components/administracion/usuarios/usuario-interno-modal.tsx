"use client";

import { useEffect, useMemo, useState, type FormEvent } from "react";
import { Minus, Plus, RefreshCw, School, ShieldCheck, X } from "lucide-react";
import {
  construirAsignacionesSolicitud,
  rolRequiereAlcancePrograma,
  type RolOpcionUi,
} from "@/components/administracion/usuarios/usuarios-helpers";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import type { ProgramaAuxiliarOption } from "@/lib/api/ms-pos/types";
import type { TipoUsuarioCodigo, UsuarioInternoDto } from "@/lib/api/ms-plt/types";
import { registrarUsuarioInterno } from "@/lib/api/ms-plt/usuarios-internos.service";
import { humanizarErrorServidor } from "@/lib/api/problem-details";
import { formatearTelefono, validarEmail } from "@/lib/validation/donantes-form";
import {
  sanitizarCedulaIdentidad,
  sanitizarNombrePersona,
} from "@/lib/validation/postulante-form";

export interface UsuarioInternoModalProps {
  open: boolean;
  onClose: () => void;
  rolesDisponibles: readonly RolOpcionUi[];
  programasDisponibles: readonly ProgramaAuxiliarOption[];
  cargandoProgramas?: boolean;
  onReintentarProgramas?: () => void;
  onRegistrado: (usuario: UsuarioInternoDto) => void;
}

type CampoValidado = "nombres" | "apellidos" | "email" | "telefono" | "numeroDocumento";

const NOMBRE_PERSONA_REGEX = /^[A-Za-zÁÉÍÓÚáéíóúÑñÜü\s'-]+$/;
const CEDULA_VALIDA_REGEX = /^(?:[VE]-?)?\d{6,10}$/i;
const PASAPORTE_VALIDO_REGEX = /^(?:[A-Z]{1,3}-?\d{5,12}|\d{5,12})$/i;

function sanitizarNumeroDocumento(valor: string, tipoDocumento: string): string {
  if (tipoDocumento === "PASAPORTE") {
    const limpio = valor.toUpperCase().replace(/[^A-Z0-9-]/g, "");
    if (!limpio) return "";
    if (/^[A-Z]/.test(limpio)) {
      const match = limpio.match(/^([A-Z]{1,3})/);
      const prefijo = match?.[1] ?? "";
      const resto = limpio.slice(prefijo.length);
      const tieneGuion = resto.startsWith("-");
      const digitos = resto.replace(/\D/g, "").slice(0, 12);
      return `${prefijo}${tieneGuion ? "-" : ""}${digitos}`;
    }
    return limpio.replace(/\D/g, "").slice(0, 12);
  }
  return sanitizarCedulaIdentidad(valor);
}

function validarNombreCampo(valor: string, etiqueta: string): string | null {
  const limpio = valor.trim();
  if (!limpio) return `Los ${etiqueta.toLowerCase()} son obligatorios.`;
  if (limpio.length < 2) return `Ingresa al menos 2 caracteres en ${etiqueta.toLowerCase()}.`;
  if (limpio.length > 100) return "No puede superar los 100 caracteres.";
  if (!NOMBRE_PERSONA_REGEX.test(limpio)) {
    return "Usa únicamente letras, espacios, apóstrofes o guiones.";
  }
  return null;
}

function validarTelefonoOpcional(valor: string): string | null {
  const digitos = valor.replace(/\D/g, "");
  if (digitos.length === 0) return null;
  if (digitos.length < 7 || digitos.length > 15) {
    return "Ingresa un teléfono válido entre 7 y 15 dígitos (ej. +58 412 5550194).";
  }
  return null;
}

function validarNumeroDocumentoOpcional(valor: string, tipoDocumento: string): string | null {
  const limpio = valor.trim().toUpperCase();
  if (!limpio) return null;
  if (tipoDocumento === "PASAPORTE") {
    if (!PASAPORTE_VALIDO_REGEX.test(limpio)) {
      return "Formato inválido. Usa 1 a 3 letras y 5 a 12 dígitos, o solo dígitos (ej. AB123456).";
    }
    return null;
  }
  if (!CEDULA_VALIDA_REGEX.test(limpio)) {
    return "Formato inválido. Usa solo dígitos (6 a 10) con prefijo V- o E- opcional (ej. V-28451920).";
  }
  return null;
}

export function UsuarioInternoModal({
  open,
  onClose,
  rolesDisponibles,
  programasDisponibles,
  cargandoProgramas = false,
  onReintentarProgramas,
  onRegistrado,
}: UsuarioInternoModalProps) {
  const [nombres, setNombres] = useState("");
  const [apellidos, setApellidos] = useState("");
  const [email, setEmail] = useState("");
  const [tipoUsuario, setTipoUsuario] = useState<TipoUsuarioCodigo>("INTERNO");

  const [mostrarOpcionales, setMostrarOpcionales] = useState(false);
  const [telefono, setTelefono] = useState("");
  const [tipoDocumento, setTipoDocumento] = useState("CEDULA");
  const [numeroDocumento, setNumeroDocumento] = useState("");

  const [rolesSeleccionados, setRolesSeleccionados] = useState<string[]>([]);
  const [solicitar2FA, setSolicitar2FA] = useState(false);
  const [programaIds, setProgramaIds] = useState<string[]>([]);
  const [programaSelector, setProgramaSelector] = useState("");

  const [errorValidacion, setErrorValidacion] = useState<string | null>(null);
  const [erroresCampos, setErroresCampos] = useState<Partial<Record<CampoValidado, string>>>({});
  const [camposTocados, setCamposTocados] = useState<Partial<Record<CampoValidado, boolean>>>({});
  const [errorServidor, setErrorServidor] = useState<unknown>(null);
  const [guardando, setGuardando] = useState(false);

  useEffect(() => {
    if (!open) return;
    setNombres("");
    setApellidos("");
    setEmail("");
    setTipoUsuario("INTERNO");
    setMostrarOpcionales(false);
    setTelefono("");
    setTipoDocumento("CEDULA");
    setNumeroDocumento("");
    setRolesSeleccionados([]);
    setSolicitar2FA(false);
    setProgramaIds([]);
    setProgramaSelector("");
    setErrorValidacion(null);
    setErroresCampos({});
    setCamposTocados({});
    setErrorServidor(null);
  }, [open]);

  function validarCampo(
    campo: CampoValidado,
    valor: string,
    tipoDocActual = tipoDocumento,
  ): string | null {
    switch (campo) {
      case "nombres":
        return validarNombreCampo(valor, "nombres");
      case "apellidos":
        return validarNombreCampo(valor, "apellidos");
      case "email":
        return validarEmail(valor);
      case "telefono":
        return validarTelefonoOpcional(valor);
      case "numeroDocumento":
        return validarNumeroDocumentoOpcional(valor, tipoDocActual);
    }
  }

  function actualizarErrorCampo(
    campo: CampoValidado,
    valor: string,
    forzarValidacion = false,
    tipoDocActual = tipoDocumento,
  ) {
    if (!forzarValidacion && !camposTocados[campo] && !erroresCampos[campo]) return;
    const mensaje = validarCampo(campo, valor, tipoDocActual);
    setErroresCampos((prev) => {
      if (mensaje) return { ...prev, [campo]: mensaje };
      const copia = { ...prev };
      delete copia[campo];
      return copia;
    });
  }

  function marcarCampoTocado(campo: CampoValidado, valor: string) {
    setCamposTocados((prev) => ({ ...prev, [campo]: true }));
    actualizarErrorCampo(campo, valor, true);
  }

  const requiereAlcancePrograma = useMemo(
    () => rolesSeleccionados.some((codigo) => rolRequiereAlcancePrograma(codigo)),
    [rolesSeleccionados],
  );

  const exige2FAPorRol = useMemo(
    () =>
      rolesSeleccionados.some((codigo) => {
        const encontrado = rolesDisponibles.find((r) => r.codigo === codigo);
        return encontrado?.exige2FA ?? false;
      }),
    [rolesSeleccionados, rolesDisponibles],
  );

  const mapaProgramas = useMemo(() => {
    const mapa = new Map<string, string>();
    for (const p of programasDisponibles) {
      mapa.set(p.id, p.nombre);
    }
    return mapa;
  }, [programasDisponibles]);

  const programasNoAgregados = useMemo(
    () => programasDisponibles.filter((p) => !programaIds.includes(p.id)),
    [programasDisponibles, programaIds],
  );

  function alternarRol(codigoRol: string) {
    setRolesSeleccionados((prev) =>
      prev.includes(codigoRol) ? prev.filter((item) => item !== codigoRol) : [...prev, codigoRol],
    );
  }

  function agregarProgramaPorSelector(id: string) {
    if (!id || programaIds.includes(id)) return;
    setProgramaIds((prev) => [...prev, id]);
    setProgramaSelector("");
  }

  function quitarPrograma(id: string) {
    setProgramaIds((prev) => prev.filter((item) => item !== id));
  }

  async function manejarEnvio(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setErrorValidacion(null);
    setErrorServidor(null);

    const nombresLimpios = nombres.trim();
    const apellidosLimpios = apellidos.trim();
    const emailLimpio = email.trim();
    const telefonoLimpio = telefono.trim();
    const numeroDocumentoLimpio = numeroDocumento.trim();

    const nuevosErrores: Partial<Record<CampoValidado, string>> = {};
    const errNombres = validarNombreCampo(nombresLimpios, "nombres");
    if (errNombres) nuevosErrores.nombres = errNombres;
    const errApellidos = validarNombreCampo(apellidosLimpios, "apellidos");
    if (errApellidos) nuevosErrores.apellidos = errApellidos;
    const errEmail = validarEmail(emailLimpio);
    if (errEmail) nuevosErrores.email = errEmail;
    const errTelefono = validarTelefonoOpcional(telefonoLimpio);
    if (errTelefono) nuevosErrores.telefono = errTelefono;
    const errDocumento = validarNumeroDocumentoOpcional(numeroDocumentoLimpio, tipoDocumento);
    if (errDocumento) nuevosErrores.numeroDocumento = errDocumento;

    if (Object.keys(nuevosErrores).length > 0) {
      setCamposTocados({
        nombres: true,
        apellidos: true,
        email: true,
        telefono: true,
        numeroDocumento: true,
      });
      setErroresCampos(nuevosErrores);
      if (nuevosErrores.telefono || nuevosErrores.numeroDocumento) {
        setMostrarOpcionales(true);
      }
      setErrorValidacion("Revisa los campos marcados en rojo antes de registrar al usuario.");
      return;
    }
    if (rolesSeleccionados.length === 0) {
      setErrorValidacion("Debes seleccionar al menos un rol para el usuario.");
      return;
    }
    if (requiereAlcancePrograma && programaIds.length === 0) {
      setErrorValidacion(
        "Los roles Coordinador de Programa y Miembro del Comité exigen al menos un programa asignado.",
      );
      return;
    }

    setGuardando(true);
    try {
      const creado = await registrarUsuarioInterno({
        nombres: nombresLimpios,
        apellidos: apellidosLimpios,
        email: emailLimpio,
        tipoUsuario,
        solicitar2FA: exige2FAPorRol || solicitar2FA,
        asignaciones: construirAsignacionesSolicitud(rolesSeleccionados, programaIds),
        telefono: telefonoLimpio || null,
        tipoDocumento: numeroDocumentoLimpio ? tipoDocumento : null,
        numeroDocumento: numeroDocumentoLimpio || null,
      });
      onRegistrado(creado);
      onClose();
    } catch (error) {
      setErrorServidor(error);
    } finally {
      setGuardando(false);
    }
  }

  return (
    <Modal
      open={open}
      onClose={guardando ? () => undefined : onClose}
      title="Registrar Usuario Interno"
      subtitle="Crea una cuenta institucional y define sus roles y alcance operativo."
      eyebrow="Usuarios Internos"
      maxWidthClass="max-w-2xl"
      footer={
        <>
          <button
            type="button"
            onClick={onClose}
            disabled={guardando}
            className="rounded-lg border border-[#E2E8F0] bg-white px-4 py-2 text-sm font-medium text-[#0F172A] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
          >
            Cancelar
          </button>
          <button
            type="submit"
            form="form-registrar-usuario"
            disabled={guardando}
            className="rounded-lg bg-[#F97316] px-4 py-2 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:opacity-60"
          >
            {guardando ? "Registrando..." : "Registrar usuario"}
          </button>
        </>
      }
    >
      <form id="form-registrar-usuario" noValidate onSubmit={manejarEnvio} className="space-y-4">
        {errorValidacion && (
          <div
            role="alert"
            className="rounded-lg border border-[#FECACA] bg-[#FEF2F2] px-3.5 py-2.5 text-xs font-medium text-[#991B1B]"
          >
            {errorValidacion}
          </div>
        )}

        <ProblemAlert
          error={humanizarErrorServidor(errorServidor, mapaProgramas)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorServidor(null)}
        />

        {/* Datos personales */}
        <div className="grid grid-cols-1 gap-4 sm:grid-cols-2">
          <div>
            <label
              htmlFor="reg-nombres"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Nombres *
            </label>
            <input
              id="reg-nombres"
              type="text"
              value={nombres}
              onChange={(e) => {
                const sanitizado = sanitizarNombrePersona(e.target.value);
                setNombres(sanitizado);
                actualizarErrorCampo("nombres", sanitizado);
              }}
              onBlur={() => marcarCampoTocado("nombres", nombres)}
              disabled={guardando}
              placeholder="Ej. Valeria Sofía"
              maxLength={100}
              className={`w-full rounded-lg border bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:bg-white focus:outline-none disabled:opacity-60 ${
                erroresCampos.nombres
                  ? "border-[#FCA5A5] focus:border-[#DC2626]"
                  : "border-[#E2E8F0] focus:border-[#F97316]"
              }`}
            />
            {erroresCampos.nombres && (
              <p className="mt-1 text-xs font-medium text-[#B91C1C]">{erroresCampos.nombres}</p>
            )}
          </div>

          <div>
            <label
              htmlFor="reg-apellidos"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Apellidos *
            </label>
            <input
              id="reg-apellidos"
              type="text"
              value={apellidos}
              onChange={(e) => {
                const sanitizado = sanitizarNombrePersona(e.target.value);
                setApellidos(sanitizado);
                actualizarErrorCampo("apellidos", sanitizado);
              }}
              onBlur={() => marcarCampoTocado("apellidos", apellidos)}
              disabled={guardando}
              placeholder="Ej. Mendoza Paredes"
              maxLength={100}
              className={`w-full rounded-lg border bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:bg-white focus:outline-none disabled:opacity-60 ${
                erroresCampos.apellidos
                  ? "border-[#FCA5A5] focus:border-[#DC2626]"
                  : "border-[#E2E8F0] focus:border-[#F97316]"
              }`}
            />
            {erroresCampos.apellidos && (
              <p className="mt-1 text-xs font-medium text-[#B91C1C]">{erroresCampos.apellidos}</p>
            )}
          </div>

          <div>
            <label
              htmlFor="reg-email"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Correo institucional *
            </label>
            <input
              id="reg-email"
              type="email"
              value={email}
              onChange={(e) => {
                const valor = e.target.value;
                setEmail(valor);
                actualizarErrorCampo("email", valor);
              }}
              onBlur={() => marcarCampoTocado("email", email)}
              disabled={guardando}
              placeholder="usuario@ascenso.edu"
              maxLength={180}
              className={`w-full rounded-lg border bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:bg-white focus:outline-none disabled:opacity-60 ${
                erroresCampos.email
                  ? "border-[#FCA5A5] focus:border-[#DC2626]"
                  : "border-[#E2E8F0] focus:border-[#F97316]"
              }`}
            />
            {erroresCampos.email && (
              <p className="mt-1 text-xs font-medium text-[#B91C1C]">{erroresCampos.email}</p>
            )}
          </div>

          <div>
            <label
              htmlFor="reg-tipo"
              className="mb-1.5 block text-xs font-semibold uppercase tracking-wider text-[#475569]"
            >
              Tipo de cuenta *
            </label>
            <select
              id="reg-tipo"
              value={tipoUsuario}
              onChange={(e) => setTipoUsuario(e.target.value as TipoUsuarioCodigo)}
              disabled={guardando}
              className="w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 py-2 text-sm text-[#0F172A] focus:border-[#F97316] focus:bg-white focus:outline-none disabled:opacity-60"
            >
              <option value="INTERNO">Personal Interno</option>
              <option value="ENLACE_INSTITUCIONAL">Enlace Universitario</option>
            </select>
          </div>
        </div>

        {/* Toggle discreto para teléfono y documento opcionales */}
        <div className="space-y-2.5">
          <button
            type="button"
            onClick={() => setMostrarOpcionales((prev) => !prev)}
            aria-expanded={mostrarOpcionales}
            className="inline-flex items-center gap-1 text-xs font-medium text-[#EA580C] transition-colors hover:text-[#C2410C]"
          >
            {mostrarOpcionales ? (
              <Minus className="h-3.5 w-3.5" />
            ) : (
              <Plus className="h-3.5 w-3.5" />
            )}
            Agregar teléfono / documento (opcional)
          </button>

          {mostrarOpcionales && (
            <div className="grid grid-cols-1 gap-3 rounded-lg border border-[#F1F5F9] bg-[#F8FAFC] p-3 sm:grid-cols-3">
              <div>
                <label
                  htmlFor="reg-telefono"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Teléfono
                </label>
                <input
                  id="reg-telefono"
                  type="tel"
                  inputMode="tel"
                  value={telefono}
                  onChange={(e) => {
                    const formateado = formatearTelefono(e.target.value);
                    setTelefono(formateado);
                    actualizarErrorCampo("telefono", formateado);
                  }}
                  onBlur={() => marcarCampoTocado("telefono", telefono)}
                  disabled={guardando}
                  placeholder="+58 412 0000000"
                  maxLength={20}
                  className={`w-full rounded-lg border bg-white px-2.5 py-1.5 text-sm text-[#0F172A] placeholder:text-[#94A3B8] focus:outline-none ${
                    erroresCampos.telefono
                      ? "border-[#FCA5A5] focus:border-[#DC2626]"
                      : "border-[#E2E8F0] focus:border-[#F97316]"
                  }`}
                />
                {erroresCampos.telefono && (
                  <p className="mt-1 text-xs font-medium text-[#B91C1C]">
                    {erroresCampos.telefono}
                  </p>
                )}
              </div>

              <div>
                <label
                  htmlFor="reg-tipo-doc"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Tipo de documento
                </label>
                <select
                  id="reg-tipo-doc"
                  value={tipoDocumento}
                  onChange={(e) => {
                    const nuevoTipo = e.target.value;
                    setTipoDocumento(nuevoTipo);
                    const resanitizado = sanitizarNumeroDocumento(numeroDocumento, nuevoTipo);
                    setNumeroDocumento(resanitizado);
                    actualizarErrorCampo("numeroDocumento", resanitizado, false, nuevoTipo);
                  }}
                  disabled={guardando}
                  className="w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 py-1.5 text-sm text-[#0F172A] focus:border-[#F97316] focus:outline-none"
                >
                  <option value="CEDULA">Cédula de Identidad</option>
                  <option value="PASAPORTE">Pasaporte</option>
                  <option value="EXTRANJERIA">Documento de Extranjería</option>
                </select>
              </div>

              <div>
                <label
                  htmlFor="reg-num-doc"
                  className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Número
                </label>
                <input
                  id="reg-num-doc"
                  type="text"
                  value={numeroDocumento}
                  onChange={(e) => {
                    const sanitizado = sanitizarNumeroDocumento(e.target.value, tipoDocumento);
                    setNumeroDocumento(sanitizado);
                    actualizarErrorCampo("numeroDocumento", sanitizado);
                  }}
                  onBlur={() => marcarCampoTocado("numeroDocumento", numeroDocumento)}
                  disabled={guardando}
                  placeholder={tipoDocumento === "PASAPORTE" ? "AB123456" : "V-28451920"}
                  maxLength={20}
                  className={`w-full rounded-lg border bg-white px-2.5 py-1.5 text-sm text-[#0F172A] placeholder:text-[#94A3B8] tabular-nums focus:outline-none ${
                    erroresCampos.numeroDocumento
                      ? "border-[#FCA5A5] focus:border-[#DC2626]"
                      : "border-[#E2E8F0] focus:border-[#F97316]"
                  }`}
                />
                {erroresCampos.numeroDocumento && (
                  <p className="mt-1 text-xs font-medium text-[#B91C1C]">
                    {erroresCampos.numeroDocumento}
                  </p>
                )}
              </div>
            </div>
          )}
        </div>

        {/* Roles asignados */}
        <div className="space-y-2">
          <span className="block text-xs font-semibold uppercase tracking-wider text-[#475569]">
            Roles asignados *
          </span>
          <div className="grid grid-cols-1 gap-2 sm:grid-cols-2">
            {rolesDisponibles.map((rol) => {
              const marcado = rolesSeleccionados.includes(rol.codigo);
              return (
                <label
                  key={rol.codigo}
                  className={`flex cursor-pointer items-center gap-2.5 rounded-lg border px-3 py-2 text-sm transition-colors ${
                    marcado
                      ? "border-[#FED7AA] bg-[#FFF7ED] text-[#0F172A]"
                      : "border-[#F1F5F9] bg-[#F8FAFC] text-[#334155] hover:border-[#E2E8F0]"
                  }`}
                >
                  <input
                    type="checkbox"
                    checked={marcado}
                    onChange={() => alternarRol(rol.codigo)}
                    disabled={guardando}
                    className="h-4 w-4 shrink-0 rounded border-[#CBD5E1] accent-[#F97316]"
                  />
                  <span className="font-medium">{rol.nombre}</span>
                </label>
              );
            })}
          </div>
        </div>

        {/* Bloque de seguridad 2FA */}
        {exige2FAPorRol ? (
          <div className="flex items-start gap-2.5 rounded-lg border border-[#BBF7D0] bg-[#DCFCE7] px-4 py-3 text-xs text-[#166534]">
            <ShieldCheck className="mt-0.5 h-4 w-4 shrink-0 text-[#16A34A]" />
            <div>
              <p className="font-semibold">Verificación en dos pasos (2FA) obligatoria</p>
              <p className="mt-0.5 opacity-90">
                El usuario deberá configurar su aplicación autenticadora al activar la cuenta.
              </p>
            </div>
          </div>
        ) : (
          <label className="flex cursor-pointer items-center justify-between gap-3 rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs">
            <div>
              <p className="font-semibold text-[#0F172A]">
                Solicitar verificación en dos pasos (2FA opcional)
              </p>
              <p className="text-[#64748B]">
                Ninguno de los roles seleccionados exige 2FA por política, pero puedes habilitarlo.
              </p>
            </div>
            <input
              type="checkbox"
              checked={solicitar2FA}
              onChange={(e) => setSolicitar2FA(e.target.checked)}
              disabled={guardando}
              className="h-4 w-4 shrink-0 rounded border-[#CBD5E1] accent-[#F97316]"
            />
          </label>
        )}

        {/* Alcance condicional por Programa de Beca */}
        {requiereAlcancePrograma && (
          <div className="space-y-3 rounded-xl border border-[#FED7AA] bg-[#FFF7ED] p-4">
            <div className="flex items-center justify-between gap-2">
              <div className="flex items-center gap-2 text-xs font-semibold text-[#C2410C]">
                <School className="h-4 w-4 shrink-0" />
                <span>
                  Alcance por Programa de Beca (obligatorio para Coordinador / Comité)
                </span>
              </div>
              <span className="text-[11px] font-medium text-[#EA580C] tabular-nums">
                {programaIds.length} {programaIds.length === 1 ? "asignado" : "asignados"}
              </span>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              {programaIds.map((id, idx) => {
                const nombrePrograma = mapaProgramas.get(id);
                const etiqueta =
                  nombrePrograma ??
                  (programaIds.length > 1 ? `Programa asignado ${idx + 1}` : "Programa asignado");
                return (
                  <span
                    key={id}
                    className="inline-flex items-center gap-1.5 rounded-full border border-[#FED7AA] bg-white px-2.5 py-1 text-xs font-medium text-[#0F172A]"
                    title={etiqueta}
                  >
                    <span>{etiqueta}</span>
                    <button
                      type="button"
                      onClick={() => quitarPrograma(id)}
                      aria-label={`Quitar ${etiqueta}`}
                      className="rounded-full text-[#64748B] hover:text-[#0F172A]"
                    >
                      <X className="h-3 w-3" />
                    </button>
                  </span>
                );
              })}

              {programasNoAgregados.length > 0 && (
                <select
                  value={programaSelector}
                  onChange={(e) => agregarProgramaPorSelector(e.target.value)}
                  disabled={guardando}
                  aria-label="Seleccionar programa de beca para agregar"
                  className="rounded-full border border-[#FED7AA] bg-white px-3 py-1 text-xs font-medium text-[#C2410C] focus:border-[#F97316] focus:outline-none"
                >
                  <option value="">+ Agregar programa</option>
                  {programasNoAgregados.map((p) => (
                    <option key={p.id} value={p.id}>
                      {p.nombre} ({p.codigo})
                    </option>
                  ))}
                </select>
              )}
            </div>

            {programasDisponibles.length === 0 && (
              <div className="flex flex-col gap-2 rounded-lg border border-[#FDBA74] bg-white/80 px-3 py-2.5 text-xs text-[#9A3412] sm:flex-row sm:items-center sm:justify-between">
                <p>
                  No se pudo cargar el catálogo de Programas de Beca. Verifica que el servicio de
                  programas esté activo para seleccionarlos por nombre.
                </p>
                {onReintentarProgramas && (
                  <button
                    type="button"
                    onClick={onReintentarProgramas}
                    disabled={cargandoProgramas}
                    className="inline-flex shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#FED7AA] bg-white px-2.5 py-1.5 text-xs font-semibold text-[#C2410C] transition-colors hover:bg-[#FFEDD5] disabled:opacity-60"
                  >
                    <RefreshCw className={`h-3 w-3 ${cargandoProgramas ? "animate-spin" : ""}`} />
                    {cargandoProgramas ? "Cargando..." : "Reintentar"}
                  </button>
                )}
              </div>
            )}
          </div>
        )}
      </form>
    </Modal>
  );
}
