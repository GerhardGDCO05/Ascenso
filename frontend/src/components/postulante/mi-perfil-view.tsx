"use client";

import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import Link from "next/link";
import { useSession } from "next-auth/react";
import {
  ArrowLeft,
  ArrowRight,
  Briefcase,
  CheckCircle2,
  Cloud,
  GraduationCap,
  Pencil,
  Plus,
  RefreshCw,
  RotateCcw,
  Trash2,
  UserRound,
  Users,
} from "lucide-react";
import { Badge } from "@/components/ui/badge";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { Skeleton } from "@/components/ui/skeleton";
import { listarPeriodosAcademicos } from "@/lib/api/ms-plt/periodos-academicos.service";
import type { PeriodoAcademicoDto } from "@/lib/api/ms-plt/types";
import {
  actualizarPerfilSocioeconomico,
  obtenerMiPerfilPostulante,
  registrarPostulante,
} from "@/lib/api/ms-pos/postulantes.service";
import type {
  CondicionAcademicaCodigo,
  EstadoCivilCodigo,
  OcupacionCodigo,
  ParentescoCodigo,
  PostulanteDto,
} from "@/lib/api/ms-pos/postulante.types";
import type { CarreraElegibleDto, UniversidadResumenDto } from "@/lib/api/ms-prg/types";
import {
  consultarUniversidades,
  obtenerUniversidadPorId,
} from "@/lib/api/ms-prg/universidades.service";
import { ApiProblemError, humanizarErrorServidor } from "@/lib/api/problem-details";
import {
  formatearTelefono,
  obtenerFechaLocalIso,
  sanitizarCedulaIdentidad,
  sanitizarEdadEntera,
  sanitizarMontoDecimal,
  sanitizarNombrePersona,
  validarCedulaPostulante,
  validarCorreoPostulante,
  validarEdadFamiliar,
  validarFechaNacimientoPostulante,
  validarMontoNoNegativo,
  validarNombrePostulante,
  validarPromedioPostulante,
  validarTelefonoPostulante,
} from "@/lib/validation/postulante-form";
import {
  ETIQUETAS_CONDICION_ACADEMICA,
  ETIQUETAS_ESTADO_CIVIL,
  ETIQUETAS_ESTADO_PERFIL,
  ETIQUETAS_OCUPACION,
  ETIQUETAS_PARENTESCO,
  OCUPACIONES_NO_TRABAJA,
  OCUPACIONES_SI_TRABAJA,
  TODAS_LAS_OCUPACIONES,
  TODOS_LOS_PARENTESCOS,
  formatearMonedaUsd,
} from "@/components/postulante/postulante-formatters";

type PestanaPerfil = "datos" | "socioeconomico";

const DRAFT_DATOS_KEY = "ascenso:borrador:perfil-postulante:v1";
const DRAFT_SOCIO_KEY = "ascenso:borrador:perfil-socioeconomico:v1";

interface BorradorDatosForm {
  nombres: string;
  apellidos: string;
  numeroDocumentoIdentidad: string;
  fechaNacimiento: string;
  correoElectronico: string;
  telefono: string;
  universidadAliadaId: string;
  carreraId: string;
  periodoAcademicoId: string;
  condicionAcademica: CondicionAcademicaCodigo;
  aceptaTratamientoDatos: boolean;
}

interface MiembroFamiliarForm {
  idLocal: string;
  parentesco: ParentescoCodigo;
  edad: string;
  ocupacion: OcupacionCodigo;
  ingresoMensual: string;
}

interface BorradorSocioForm {
  estadoCivil: EstadoCivilCodigo;
  promedioActual: string;
  trabaja: boolean;
  ocupacion: OcupacionCodigo;
  ingresoMensualPostulante: string;
  miembrosFamiliares: MiembroFamiliarForm[];
}

const DATOS_INICIALES: BorradorDatosForm = {
  nombres: "",
  apellidos: "",
  numeroDocumentoIdentidad: "",
  fechaNacimiento: "",
  correoElectronico: "",
  telefono: "",
  universidadAliadaId: "",
  carreraId: "",
  periodoAcademicoId: "",
  condicionAcademica: "MATRICULADO",
  aceptaTratamientoDatos: false,
};

const SOCIO_INICIAL: BorradorSocioForm = {
  estadoCivil: "SOLTERO",
  promedioActual: "",
  trabaja: false,
  ocupacion: "ESTUDIANTE",
  ingresoMensualPostulante: "0",
  miembrosFamiliares: [],
};

function generarIdLocal(): string {
  return `fam-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
}

function leerBorradorLocal<T>(clave: string): T | null {
  if (typeof window === "undefined") return null;
  try {
    const raw = window.localStorage.getItem(clave);
    if (!raw) return null;
    return JSON.parse(raw) as T;
  } catch {
    return null;
  }
}

function guardarBorradorLocal<T>(clave: string, data: T): void {
  if (typeof window === "undefined") return;
  try {
    window.localStorage.setItem(clave, JSON.stringify(data));
  } catch {
    // Almacenamiento lleno o bloqueado por el navegador.
  }
}

function limpiarBorradorLocal(clave: string): void {
  if (typeof window === "undefined") return;
  try {
    window.localStorage.removeItem(clave);
  } catch {
    // Sin impacto funcional.
  }
}

function mapearSocioDesdePerfil(perfil: PostulanteDto): BorradorSocioForm {
  const trabaja = perfil.trabaja ?? false;
  const ocupacionValida =
    (perfil.ocupacion as OcupacionCodigo | null) ?? (trabaja ? "EMPLEADO" : "ESTUDIANTE");

  return {
    estadoCivil: perfil.estadoCivil ?? "SOLTERO",
    promedioActual:
      perfil.promedioActual !== null && perfil.promedioActual !== undefined
        ? String(perfil.promedioActual)
        : "",
    trabaja,
    ocupacion: ocupacionValida,
    ingresoMensualPostulante:
      perfil.ingresoMensualPostulante !== null && perfil.ingresoMensualPostulante !== undefined
        ? String(perfil.ingresoMensualPostulante)
        : "0",
    miembrosFamiliares: (perfil.miembrosFamiliares ?? []).map((m) => ({
      idLocal: m.id || generarIdLocal(),
      parentesco: (m.parentesco as ParentescoCodigo) || "MADRE",
      edad: String(m.edad),
      ocupacion: (m.ocupacion as OcupacionCodigo) || "EMPLEADO",
      ingresoMensual: String(m.ingresoMensual),
    })),
  };
}

function serializarSocioComparable(form: BorradorSocioForm): string {
  return JSON.stringify({
    estadoCivil: form.estadoCivil,
    promedioActual: form.promedioActual.trim().replace(",", "."),
    trabaja: form.trabaja,
    ocupacion: form.ocupacion,
    ingresoMensualPostulante: form.ingresoMensualPostulante.trim().replace(",", "."),
    miembrosFamiliares: form.miembrosFamiliares.map((m) => ({
      parentesco: m.parentesco,
      edad: m.edad.trim(),
      ocupacion: m.ocupacion,
      ingresoMensual: m.ingresoMensual.trim().replace(",", "."),
    })),
  });
}

function tieneContenidoDatos(form: BorradorDatosForm): boolean {
  return Boolean(
    form.nombres.trim() ||
      form.apellidos.trim() ||
      form.numeroDocumentoIdentidad.trim() ||
      form.fechaNacimiento ||
      form.telefono.trim() ||
      form.universidadAliadaId ||
      form.carreraId ||
      form.periodoAcademicoId,
  );
}

export function MiPerfilView() {
  const { data: session } = useSession();
  const [pestana, setPestana] = useState<PestanaPerfil>("datos");
  const [cargando, setCargando] = useState(true);
  const [perfil, setPerfil] = useState<PostulanteDto | null>(null);
  const [universidades, setUniversidades] = useState<UniversidadResumenDto[]>([]);
  const [periodos, setPeriodos] = useState<PeriodoAcademicoDto[]>([]);
  const [carreras, setCarreras] = useState<CarreraElegibleDto[]>([]);
  const [cargandoCarreras, setCargandoCarreras] = useState(false);
  const [avisoCatalogos, setAvisoCatalogos] = useState<string | null>(null);

  const [datosForm, setDatosForm] = useState<BorradorDatosForm>(DATOS_INICIALES);
  const [borradorDatosRestaurado, setBorradorDatosRestaurado] = useState(false);
  const [socioForm, setSocioForm] = useState<BorradorSocioForm>(SOCIO_INICIAL);
  const [borradorSocioRestaurado, setBorradorSocioRestaurado] = useState(false);
  const [editandoSocio, setEditandoSocio] = useState(false);

  const [guardandoDatos, setGuardandoDatos] = useState(false);
  const [guardandoSocio, setGuardandoSocio] = useState(false);
  const [errorVista, setErrorVista] = useState<unknown>(null);
  const [erroresCampoDatos, setErroresCampoDatos] = useState<Record<string, string>>({});
  const [erroresCampoSocio, setErroresCampoSocio] = useState<Record<string, string>>({});
  const [camposDatosTocados, setCamposDatosTocados] = useState<Record<string, boolean>>({});
  const [camposSocioTocados, setCamposSocioTocados] = useState<Record<string, boolean>>({});
  const [mensajeExito, setMensajeExito] = useState<string | null>(null);

  const hidratadoDatosRef = useRef(false);
  const hidratadoSocioRef = useRef(false);

  const mapaNombres = useMemo(() => {
    const mapa = new Map<string, string>();
    universidades.forEach((u) => mapa.set(u.id, u.nombre));
    carreras.forEach((c) => mapa.set(c.id, c.nombre));
    periodos.forEach((p) => mapa.set(p.id, `${p.codigo} · ${p.nombre}`));
    return mapa;
  }, [universidades, carreras, periodos]);

  const cargarCarrerasUniversidad = useCallback(async (universidadId: string) => {
    if (!universidadId) {
      setCarreras([]);
      return;
    }
    setCargandoCarreras(true);
    try {
      const detalle = await obtenerUniversidadPorId(universidadId);
      setCarreras(detalle.carreras ?? []);
    } catch {
      setCarreras([]);
    } finally {
      setCargandoCarreras(false);
    }
  }, []);

  const cargarDatosIniciales = useCallback(async () => {
    setCargando(true);
    setErrorVista(null);
    setAvisoCatalogos(null);

    const [perfilRes, univRes, periodosRes] = await Promise.allSettled([
      obtenerMiPerfilPostulante(),
      consultarUniversidades({ pagina: 1, tamanoPagina: 100 }),
      listarPeriodosAcademicos(),
    ]);

    const avisos: string[] = [];

    if (univRes.status === "fulfilled") {
      setUniversidades(univRes.value.items ?? []);
    } else {
      avisos.push("universidades aliadas");
    }

    if (periodosRes.status === "fulfilled") {
      setPeriodos(periodosRes.value ?? []);
    } else {
      avisos.push("periodos académicos");
    }

    if (avisos.length > 0) {
      setAvisoCatalogos(
        `No pudimos cargar el catálogo de ${avisos.join(" y ")} en este momento. Intenta reintentar en unos segundos.`,
      );
    }

    if (perfilRes.status === "fulfilled") {
      const perfilCargado = perfilRes.value;
      setPerfil(perfilCargado);
      limpiarBorradorLocal(DRAFT_DATOS_KEY);
      if (perfilCargado.universidadAliadaId) {
        await cargarCarrerasUniversidad(perfilCargado.universidadAliadaId);
      }

      const socioServidor = mapearSocioDesdePerfil(perfilCargado);
      const borradorSocio = leerBorradorLocal<BorradorSocioForm>(DRAFT_SOCIO_KEY);
      const borradorSocioNormalizado =
        borradorSocio && typeof borradorSocio === "object"
          ? { ...socioServidor, ...borradorSocio }
          : null;
      const borradorDifiereDelServidor =
        borradorSocioNormalizado !== null &&
        serializarSocioComparable(borradorSocioNormalizado) !==
          serializarSocioComparable(socioServidor);

      if (borradorDifiereDelServidor && borradorSocioNormalizado) {
        setSocioForm(borradorSocioNormalizado);
        setBorradorSocioRestaurado(true);
        setEditandoSocio(true);
      } else {
        limpiarBorradorLocal(DRAFT_SOCIO_KEY);
        setSocioForm(socioServidor);
        setBorradorSocioRestaurado(false);
        setEditandoSocio(perfilCargado.estadoPerfil !== "COMPLETO");
      }
      hidratadoSocioRef.current = true;
    } else {
      const razon = perfilRes.reason;
      const es404 = razon instanceof ApiProblemError && razon.status === 404;
      if (!es404) {
        setErrorVista(razon);
      }
      setPerfil(null);

      const borradorDatos = leerBorradorLocal<BorradorDatosForm>(DRAFT_DATOS_KEY);
      if (borradorDatos && tieneContenidoDatos(borradorDatos)) {
        setDatosForm({
          ...DATOS_INICIALES,
          ...borradorDatos,
          correoElectronico:
            borradorDatos.correoElectronico || session?.user?.email?.trim() || "",
        });
        setBorradorDatosRestaurado(true);
        if (borradorDatos.universidadAliadaId) {
          await cargarCarrerasUniversidad(borradorDatos.universidadAliadaId);
        }
      } else {
        setDatosForm({
          ...DATOS_INICIALES,
          correoElectronico: session?.user?.email?.trim() || "",
        });
        setBorradorDatosRestaurado(false);
      }
      hidratadoDatosRef.current = true;
    }

    setCargando(false);
  }, [cargarCarrerasUniversidad, session?.user?.email]);

  useEffect(() => {
    void cargarDatosIniciales();
  }, [cargarDatosIniciales]);

  useEffect(() => {
    if (!hidratadoDatosRef.current || perfil !== null) return;
    if (tieneContenidoDatos(datosForm)) {
      guardarBorradorLocal(DRAFT_DATOS_KEY, datosForm);
    }
  }, [datosForm, perfil]);

  useEffect(() => {
    if (!hidratadoSocioRef.current || perfil === null || !editandoSocio) return;
    const socioServidor = mapearSocioDesdePerfil(perfil);
    if (serializarSocioComparable(socioForm) !== serializarSocioComparable(socioServidor)) {
      guardarBorradorLocal(DRAFT_SOCIO_KEY, socioForm);
    } else {
      limpiarBorradorLocal(DRAFT_SOCIO_KEY);
    }
  }, [socioForm, perfil, editandoSocio]);

  function manejarCambioUniversidad(universidadId: string) {
    setDatosForm((prev) => ({
      ...prev,
      universidadAliadaId: universidadId,
      carreraId: "",
    }));
    setErroresCampoDatos((prev) => ({ ...prev, universidadAliadaId: "", carreraId: "" }));
    void cargarCarrerasUniversidad(universidadId);
  }

  function descartarBorradorDatos() {
    limpiarBorradorLocal(DRAFT_DATOS_KEY);
    setDatosForm({
      ...DATOS_INICIALES,
      correoElectronico: session?.user?.email?.trim() || "",
    });
    setBorradorDatosRestaurado(false);
    setCarreras([]);
    setErroresCampoDatos({});
  }

  function descartarBorradorSocio() {
    limpiarBorradorLocal(DRAFT_SOCIO_KEY);
    if (perfil) {
      setSocioForm(mapearSocioDesdePerfil(perfil));
      setEditandoSocio(perfil.estadoPerfil !== "COMPLETO");
    } else {
      setSocioForm(SOCIO_INICIAL);
      setEditandoSocio(false);
    }
    setBorradorSocioRestaurado(false);
    setErroresCampoSocio({});
  }

  function cancelarEdicionSocio() {
    limpiarBorradorLocal(DRAFT_SOCIO_KEY);
    if (perfil) {
      setSocioForm(mapearSocioDesdePerfil(perfil));
    }
    setBorradorSocioRestaurado(false);
    setErroresCampoSocio({});
    setEditandoSocio(false);
  }

  function validarCampoDatos(campo: keyof BorradorDatosForm, valor: string): string {
    switch (campo) {
      case "nombres":
        return validarNombrePostulante(valor, "nombres") ?? "";
      case "apellidos":
        return validarNombrePostulante(valor, "apellidos") ?? "";
      case "numeroDocumentoIdentidad":
        return validarCedulaPostulante(valor) ?? "";
      case "fechaNacimiento":
        return validarFechaNacimientoPostulante(valor) ?? "";
      case "correoElectronico":
        return validarCorreoPostulante(valor) ?? "";
      case "telefono":
        return validarTelefonoPostulante(valor) ?? "";
      case "universidadAliadaId":
        return valor ? "" : "Selecciona tu universidad aliada.";
      case "carreraId":
        return valor ? "" : "Selecciona tu carrera.";
      case "periodoAcademicoId":
        return valor ? "" : "Selecciona el periodo académico actual.";
      default:
        return "";
    }
  }

  function actualizarCampoDatos<K extends keyof BorradorDatosForm>(
    campo: K,
    valor: BorradorDatosForm[K],
  ) {
    setDatosForm((prev) => ({ ...prev, [campo]: valor }));
    if (camposDatosTocados[campo] || erroresCampoDatos[campo]) {
      const error =
        campo === "aceptaTratamientoDatos"
          ? valor
            ? ""
            : "Debes aceptar el tratamiento de datos para continuar con tu perfil."
          : validarCampoDatos(campo, String(valor));
      setErroresCampoDatos((prev) => ({ ...prev, [campo]: error }));
    }
  }

  function marcarCampoDatosTocado(campo: keyof BorradorDatosForm) {
    setCamposDatosTocados((prev) => ({ ...prev, [campo]: true }));
    const valor = datosForm[campo];
    const error =
      campo === "aceptaTratamientoDatos"
        ? valor
          ? ""
          : "Debes aceptar el tratamiento de datos para continuar con tu perfil."
        : validarCampoDatos(campo, String(valor));
    setErroresCampoDatos((prev) => ({ ...prev, [campo]: error }));
  }

  function validarCampoSocio(campo: "promedioActual" | "ingresoMensualPostulante", valor: string): string {
    if (campo === "promedioActual") {
      return validarPromedioPostulante(valor) ?? "";
    }
    return validarMontoNoNegativo(valor, "Ingresa un monto válido (0 o mayor).") ?? "";
  }

  function actualizarCampoSocio(campo: "promedioActual" | "ingresoMensualPostulante", valor: string) {
    const limpio = sanitizarMontoDecimal(valor);
    setSocioForm((prev) => ({ ...prev, [campo]: limpio }));
    if (camposSocioTocados[campo] || erroresCampoSocio[campo]) {
      setErroresCampoSocio((prev) => ({ ...prev, [campo]: validarCampoSocio(campo, limpio) }));
    }
  }

  function marcarCampoSocioTocado(campo: "promedioActual" | "ingresoMensualPostulante") {
    setCamposSocioTocados((prev) => ({ ...prev, [campo]: true }));
    setErroresCampoSocio((prev) => ({
      ...prev,
      [campo]: validarCampoSocio(campo, socioForm[campo]),
    }));
  }

  async function manejarGuardarDatos(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setMensajeExito(null);
    setErrorVista(null);

    if (perfil !== null) {
      setPestana("socioeconomico");
      return;
    }

    const errores: Record<string, string> = {};
    const errorNombres = validarNombrePostulante(datosForm.nombres, "nombres");
    if (errorNombres) errores.nombres = errorNombres;
    const errorApellidos = validarNombrePostulante(datosForm.apellidos, "apellidos");
    if (errorApellidos) errores.apellidos = errorApellidos;
    const errorCedula = validarCedulaPostulante(datosForm.numeroDocumentoIdentidad);
    if (errorCedula) errores.numeroDocumentoIdentidad = errorCedula;
    const errorFecha = validarFechaNacimientoPostulante(datosForm.fechaNacimiento);
    if (errorFecha) errores.fechaNacimiento = errorFecha;
    const errorCorreo = validarCorreoPostulante(datosForm.correoElectronico);
    if (errorCorreo) errores.correoElectronico = errorCorreo;
    const errorTelefono = validarTelefonoPostulante(datosForm.telefono);
    if (errorTelefono) errores.telefono = errorTelefono;
    if (!datosForm.universidadAliadaId) {
      errores.universidadAliadaId = "Selecciona tu universidad aliada.";
    }
    if (!datosForm.carreraId) {
      errores.carreraId = "Selecciona tu carrera.";
    }
    if (!datosForm.periodoAcademicoId) {
      errores.periodoAcademicoId = "Selecciona el periodo académico actual.";
    }
    if (!datosForm.aceptaTratamientoDatos) {
      errores.aceptaTratamientoDatos =
        "Debes aceptar el tratamiento de datos para continuar con tu perfil.";
    }

    setCamposDatosTocados({
      nombres: true,
      apellidos: true,
      numeroDocumentoIdentidad: true,
      fechaNacimiento: true,
      correoElectronico: true,
      telefono: true,
      universidadAliadaId: true,
      carreraId: true,
      periodoAcademicoId: true,
      aceptaTratamientoDatos: true,
    });
    setErroresCampoDatos(errores);
    if (Object.keys(errores).length > 0) {
      return;
    }

    setGuardandoDatos(true);
    try {
      const creado = await registrarPostulante({
        numeroDocumentoIdentidad: datosForm.numeroDocumentoIdentidad.trim(),
        nombres: datosForm.nombres.trim(),
        apellidos: datosForm.apellidos.trim(),
        datosContacto: {
          correoElectronico: datosForm.correoElectronico.trim(),
          telefono: datosForm.telefono.trim(),
        },
        universidadAliadaId: datosForm.universidadAliadaId,
        carreraId: datosForm.carreraId,
        periodoAcademicoId: datosForm.periodoAcademicoId,
        condicionAcademica: datosForm.condicionAcademica,
        aceptaTratamientoDatos: datosForm.aceptaTratamientoDatos,
        fechaNacimiento: datosForm.fechaNacimiento || null,
      });

      limpiarBorradorLocal(DRAFT_DATOS_KEY);
      setBorradorDatosRestaurado(false);
      setPerfil(creado);
      setSocioForm(mapearSocioDesdePerfil(creado));
      setEditandoSocio(true);
      hidratadoSocioRef.current = true;
      setMensajeExito(
        "Tus datos personales y académicos fueron guardados. Ahora completa tu perfil socioeconómico.",
      );
      setPestana("socioeconomico");
    } catch (error) {
      setErrorVista(error);
    } finally {
      setGuardandoDatos(false);
    }
  }

  function manejarCambioTrabaja(trabaja: boolean) {
    const opciones = trabaja ? OCUPACIONES_SI_TRABAJA : OCUPACIONES_NO_TRABAJA;
    const ocupacionPorDefecto: OcupacionCodigo = trabaja ? "EMPLEADO" : "ESTUDIANTE";
    setSocioForm((prev) => ({
      ...prev,
      trabaja,
      ocupacion: opciones.includes(prev.ocupacion)
        ? prev.ocupacion
        : (opciones[0] ?? ocupacionPorDefecto),
      ingresoMensualPostulante: trabaja ? prev.ingresoMensualPostulante : "0",
    }));
  }

  function agregarIntegrante() {
    setSocioForm((prev) => ({
      ...prev,
      miembrosFamiliares: [
        ...prev.miembrosFamiliares,
        {
          idLocal: generarIdLocal(),
          parentesco: "MADRE",
          edad: "",
          ocupacion: "EMPLEADO",
          ingresoMensual: "0",
        },
      ],
    }));
  }

  function actualizarIntegrante(
    idLocal: string,
    campo: keyof Omit<MiembroFamiliarForm, "idLocal">,
    valor: string,
    indice?: number,
  ) {
    const valorSanitizado =
      campo === "edad"
        ? sanitizarEdadEntera(valor)
        : campo === "ingresoMensual"
          ? sanitizarMontoDecimal(valor)
          : valor;

    setSocioForm((prev) => ({
      ...prev,
      miembrosFamiliares: prev.miembrosFamiliares.map((m) =>
        m.idLocal === idLocal ? { ...m, [campo]: valorSanitizado } : m,
      ),
    }));

    if (indice !== undefined && (campo === "edad" || campo === "ingresoMensual")) {
      const claveError = campo === "edad" ? `miembro_edad_${indice}` : `miembro_ingreso_${indice}`;
      if (erroresCampoSocio[claveError]) {
        const error =
          campo === "edad"
            ? (validarEdadFamiliar(valorSanitizado, indice) ?? "")
            : (validarMontoNoNegativo(
                valorSanitizado,
                `Revisa el ingreso del integrante #${indice + 1}.`,
              ) ?? "");
        setErroresCampoSocio((prev) => ({ ...prev, [claveError]: error }));
      }
    }
  }

  function eliminarIntegrante(idLocal: string) {
    setSocioForm((prev) => ({
      ...prev,
      miembrosFamiliares: prev.miembrosFamiliares.filter((m) => m.idLocal !== idLocal),
    }));
  }

  async function manejarGuardarSocio(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (!perfil) return;

    setMensajeExito(null);
    setErrorVista(null);

    const errores: Record<string, string> = {};
    const errorPromedio = validarPromedioPostulante(socioForm.promedioActual);
    if (errorPromedio) {
      errores.promedioActual = errorPromedio;
    }
    const promedio = Number(socioForm.promedioActual.replace(",", "."));

    const errorIngresoPropio = validarMontoNoNegativo(
      socioForm.ingresoMensualPostulante,
      "Ingresa un monto válido (0 o mayor).",
    );
    if (errorIngresoPropio) {
      errores.ingresoMensualPostulante = errorIngresoPropio;
    }
    const ingresoPropio = Number(socioForm.ingresoMensualPostulante.replace(",", "."));

    const miembrosPayload = socioForm.miembrosFamiliares.map((m, indice) => {
      const errorEdad = validarEdadFamiliar(m.edad, indice);
      if (errorEdad) {
        errores[`miembro_edad_${indice}`] = errorEdad;
      }
      const errorIngreso = validarMontoNoNegativo(
        m.ingresoMensual,
        `Revisa el ingreso del integrante #${indice + 1}.`,
      );
      if (errorIngreso) {
        errores[`miembro_ingreso_${indice}`] = errorIngreso;
      }
      const edadNum = Number.parseInt(m.edad, 10);
      const ingresoNum = Number(m.ingresoMensual.replace(",", "."));
      return {
        parentesco: m.parentesco,
        edad: Number.isNaN(edadNum) ? null : edadNum,
        ocupacion: m.ocupacion,
        ingresoMensual: Number.isNaN(ingresoNum) ? null : Number(ingresoNum.toFixed(2)),
      };
    });

    setCamposSocioTocados({ promedioActual: true, ingresoMensualPostulante: true });
    setErroresCampoSocio(errores);
    if (Object.keys(errores).length > 0) {
      return;
    }

    setGuardandoSocio(true);
    try {
      const actualizado = await actualizarPerfilSocioeconomico({
        estadoCivil: socioForm.estadoCivil,
        promedioActual: Number(promedio.toFixed(2)),
        trabaja: socioForm.trabaja,
        ocupacion: socioForm.ocupacion,
        ingresoMensualPostulante: Number(ingresoPropio.toFixed(2)),
        miembrosFamiliares: miembrosPayload,
        versionEsperada: perfil.version ?? null,
      });

      limpiarBorradorLocal(DRAFT_SOCIO_KEY);
      setBorradorSocioRestaurado(false);
      setPerfil(actualizado);
      setSocioForm(mapearSocioDesdePerfil(actualizado));
      setEditandoSocio(false);
      setMensajeExito("Tu perfil socioeconómico quedó guardado y completo. Ya puedes postularte a convocatorias abiertas.");
    } catch (error) {
      setErrorVista(error);
    } finally {
      setGuardandoSocio(false);
    }
  }

  const totalIntegrantes = 1 + socioForm.miembrosFamiliares.length;
  const ingresoFamiliarTotal = useMemo(() => {
    const propio = Number(socioForm.ingresoMensualPostulante.replace(",", "."));
    const base = Number.isNaN(propio) || propio < 0 ? 0 : propio;
    return socioForm.miembrosFamiliares.reduce((acc, m) => {
      const valor = Number(m.ingresoMensual.replace(",", "."));
      return acc + (Number.isNaN(valor) || valor < 0 ? 0 : valor);
    }, base);
  }, [socioForm.ingresoMensualPostulante, socioForm.miembrosFamiliares]);

  const opcionesOcupacionPostulante = socioForm.trabaja
    ? OCUPACIONES_SI_TRABAJA
    : OCUPACIONES_NO_TRABAJA;

  const socioSoloLectura = perfil?.estadoPerfil === "COMPLETO" && !editandoSocio;
  const mostrarAvisoBorradorAuto = !(perfil?.estadoPerfil === "COMPLETO" && !editandoSocio);

  const estadoBadge = perfil
    ? ETIQUETAS_ESTADO_PERFIL[perfil.estadoPerfil]
    : ETIQUETAS_ESTADO_PERFIL.INCOMPLETO;

  const nombreUniversidadRegistrada = perfil
    ? universidades.find((u) => u.id === perfil.universidadAliadaId)?.nombre ??
      "Universidad registrada"
    : "";
  const nombreCarreraRegistrada = perfil
    ? carreras.find((c) => c.id === perfil.carreraId)?.nombre ?? "Carrera registrada"
    : "";
  const nombrePeriodoRegistrado = perfil
    ? (() => {
        const found = periodos.find((p) => p.id === perfil.periodoAcademicoId);
        return found ? `${found.codigo} · ${found.nombre}` : "Periodo académico registrado";
      })()
    : "";

  if (cargando) {
    return (
      <div className="mx-auto max-w-[1040px] space-y-6">
        <Skeleton className="h-14 w-72" />
        <Skeleton className="h-11 w-96 rounded-xl" />
        <Skeleton className="h-64 w-full rounded-xl" />
        <Skeleton className="h-56 w-full rounded-xl" />
      </div>
    );
  }

  return (
    <div className="mx-auto max-w-[1040px] space-y-6">
      <div className="flex flex-col gap-3 sm:flex-row sm:items-start sm:justify-between">
        <div>
          <h1 className="font-display text-2xl font-bold tracking-tight text-[#0F172A] sm:text-3xl">
            Mi Perfil
          </h1>
          <p className="mt-1 text-sm text-[#64748B]">
            Completa tus datos personales, académicos y socioeconómicos para poder postularte a las
            convocatorias abiertas.
          </p>
        </div>
        <Badge variant={estadoBadge.variant} dot className="self-start px-3 py-1 text-xs">
          {estadoBadge.label}
        </Badge>
      </div>

      <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
        <div
          className="inline-flex rounded-xl border border-[#E2E8F0] bg-white p-1 shadow-[0_1px_2px_rgba(15,23,42,0.03)]"
          role="tablist"
          aria-label="Secciones del perfil"
        >
          <button
            type="button"
            role="tab"
            aria-selected={pestana === "datos"}
            onClick={() => {
              setPestana("datos");
              setMensajeExito(null);
            }}
            className={`inline-flex items-center gap-1.5 rounded-lg px-4 py-2 text-xs font-semibold transition-all sm:text-sm ${
              pestana === "datos"
                ? "border border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C] shadow-xs"
                : "border border-transparent text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
            }`}
          >
            {perfil !== null && (
              <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-[#16A34A]" />
            )}
            <span>1. Datos Personales y Académicos</span>
          </button>
          <button
            type="button"
            role="tab"
            aria-selected={pestana === "socioeconomico"}
            onClick={() => {
              setPestana("socioeconomico");
              setMensajeExito(null);
            }}
            className={`inline-flex items-center gap-1.5 rounded-lg px-4 py-2 text-xs font-semibold transition-all sm:text-sm ${
              pestana === "socioeconomico"
                ? "border border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C] shadow-xs"
                : "border border-transparent text-[#475569] hover:bg-[#F8FAFC] hover:text-[#0F172A]"
            }`}
          >
            {perfil?.estadoPerfil === "COMPLETO" && (
              <CheckCircle2 className="h-3.5 w-3.5 shrink-0 text-[#16A34A]" />
            )}
            <span>2. Perfil Socioeconómico y Familia</span>
          </button>
        </div>

        {mostrarAvisoBorradorAuto && (
          <p className="inline-flex items-center gap-1.5 text-xs text-[#64748B]">
            <Cloud className="h-3.5 w-3.5 text-[#94A3B8]" />
            <span>Tus avances se guardan automáticamente como borrador.</span>
          </p>
        )}
      </div>

      {avisoCatalogos && (
        <div className="flex flex-col gap-3 rounded-xl border border-[#FDE68A] bg-[#FFFBEB] px-4 py-3 text-sm text-[#92400E] sm:flex-row sm:items-center sm:justify-between">
          <span>{avisoCatalogos}</span>
          <button
            type="button"
            onClick={() => void cargarDatosIniciales()}
            className="inline-flex shrink-0 items-center gap-1.5 rounded-lg border border-[#FDE68A] bg-white px-3 py-1.5 text-xs font-semibold text-[#92400E] hover:bg-[#FEF3C7]"
          >
            <RefreshCw className="h-3.5 w-3.5" />
            <span>Reintentar</span>
          </button>
        </div>
      )}

      {mensajeExito && (
        <div className="flex flex-col gap-2 rounded-xl border border-[#BBF7D0] bg-[#F0FDF4] px-4 py-3 text-sm text-[#166534] sm:flex-row sm:items-center sm:justify-between">
          <div className="flex items-center gap-2">
            <CheckCircle2 className="h-4 w-4 shrink-0" />
            <span>{mensajeExito}</span>
          </div>
          {perfil?.estadoPerfil === "COMPLETO" && (
            <Link
              href="/convocatorias-abiertas"
              className="inline-flex shrink-0 items-center gap-1 text-xs font-semibold text-[#15803D] underline-offset-2 hover:underline"
            >
              <span>Explorar convocatorias abiertas</span>
              <ArrowRight className="h-3.5 w-3.5" />
            </Link>
          )}
        </div>
      )}

      {errorVista ? (
        <ProblemAlert
          error={humanizarErrorServidor(errorVista, mapaNombres)}
          ocultarMetadatosTecnicos
          onDismiss={() => setErrorVista(null)}
        />
      ) : null}

      {pestana === "datos" && (
        <form onSubmit={manejarGuardarDatos} noValidate className="space-y-5">
          {perfil === null && borradorDatosRestaurado && (
            <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-2.5 text-xs text-[#1E40AF]">
              <span className="inline-flex items-center gap-2 font-medium">
                <RotateCcw className="h-3.5 w-3.5" />
                Se restauró tu borrador guardado automáticamente.
              </span>
              <button
                type="button"
                onClick={descartarBorradorDatos}
                className="font-semibold text-[#1D4ED8] hover:underline"
              >
                Descartar borrador
              </button>
            </div>
          )}

          {perfil !== null && (
            <div className="rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#475569]">
              Tus datos personales y académicos ya están registrados. Si necesitas actualizar
              información socioeconómica o tu grupo familiar, continúa a la pestaña 2.
            </div>
          )}

          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
            <div className="mb-5 flex items-center gap-2.5">
              <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                <UserRound className="h-4 w-4" />
              </span>
              <h2 className="text-base font-bold text-[#0F172A]">Datos personales y de contacto</h2>
            </div>

            <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
              <CampoTexto
                label="Nombres"
                id="perfil-nombres"
                value={perfil ? perfil.nombres : datosForm.nombres}
                onChange={(v) => actualizarCampoDatos("nombres", sanitizarNombrePersona(v))}
                onBlur={() => marcarCampoDatosTocado("nombres")}
                maxLength={100}
                placeholder="Ej. María Valentina"
                disabled={perfil !== null}
                error={erroresCampoDatos.nombres}
              />
              <CampoTexto
                label="Apellidos"
                id="perfil-apellidos"
                value={perfil ? perfil.apellidos : datosForm.apellidos}
                onChange={(v) => actualizarCampoDatos("apellidos", sanitizarNombrePersona(v))}
                onBlur={() => marcarCampoDatosTocado("apellidos")}
                maxLength={100}
                placeholder="Ej. López Herrera"
                disabled={perfil !== null}
                error={erroresCampoDatos.apellidos}
              />
              <CampoTexto
                label="Cédula de Identidad"
                id="perfil-documento"
                value={
                  perfil ? perfil.numeroDocumentoIdentidad : datosForm.numeroDocumentoIdentidad
                }
                onChange={(v) =>
                  actualizarCampoDatos("numeroDocumentoIdentidad", sanitizarCedulaIdentidad(v))
                }
                onBlur={() => marcarCampoDatosTocado("numeroDocumentoIdentidad")}
                maxLength={12}
                placeholder="Ej. V-28451920"
                helperText="Solo dígitos (6 a 10) con prefijo V- o E- opcional."
                disabled={perfil !== null}
                error={erroresCampoDatos.numeroDocumentoIdentidad}
              />
              <div>
                <label
                  htmlFor="perfil-fecha-nacimiento"
                  className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Fecha de nacimiento
                </label>
                <input
                  id="perfil-fecha-nacimiento"
                  type="date"
                  min="1900-01-01"
                  max={obtenerFechaLocalIso()}
                  disabled={perfil !== null}
                  value={perfil ? perfil.fechaNacimiento ?? "" : datosForm.fechaNacimiento}
                  onChange={(e) => actualizarCampoDatos("fechaNacimiento", e.target.value)}
                  onBlur={() => marcarCampoDatosTocado("fechaNacimiento")}
                  className={`h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] outline-none transition-colors focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#475569] ${
                    erroresCampoDatos.fechaNacimiento ? "border-[#FCA5A5]" : "border-[#E2E8F0]"
                  }`}
                />
                {erroresCampoDatos.fechaNacimiento && (
                  <p className="mt-1 text-xs text-[#B91C1C]">
                    {erroresCampoDatos.fechaNacimiento}
                  </p>
                )}
              </div>
              <CampoTexto
                label="Correo electrónico"
                id="perfil-correo"
                type="email"
                inputMode="email"
                value={
                  perfil ? perfil.datosContacto.correoElectronico : datosForm.correoElectronico
                }
                onChange={(v) => actualizarCampoDatos("correoElectronico", v.trimStart())}
                onBlur={() => marcarCampoDatosTocado("correoElectronico")}
                maxLength={254}
                placeholder="maria.lopez@correo.com"
                disabled={perfil !== null}
                error={erroresCampoDatos.correoElectronico}
              />
              <CampoTexto
                label="Teléfono de contacto"
                id="perfil-telefono"
                type="tel"
                inputMode="tel"
                value={perfil ? perfil.datosContacto.telefono : datosForm.telefono}
                onChange={(v) => actualizarCampoDatos("telefono", formatearTelefono(v))}
                onBlur={() => marcarCampoDatosTocado("telefono")}
                maxLength={19}
                placeholder="+58 412 5550194"
                helperText="Solo dígitos (entre 7 y 15). Se formatea automáticamente."
                disabled={perfil !== null}
                error={erroresCampoDatos.telefono}
              />
            </div>
          </section>

          <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
            <div className="mb-5 flex items-center gap-2.5">
              <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                <GraduationCap className="h-4 w-4" />
              </span>
              <h2 className="text-base font-bold text-[#0F172A]">Información académica</h2>
            </div>

            <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
              <div>
                <label
                  htmlFor="perfil-universidad"
                  className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Universidad Aliada
                </label>
                {perfil ? (
                  <input
                    id="perfil-universidad"
                    type="text"
                    readOnly
                    value={nombreUniversidadRegistrada}
                    className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-sm text-[#475569]"
                  />
                ) : (
                  <select
                    id="perfil-universidad"
                    value={datosForm.universidadAliadaId}
                    onChange={(e) => manejarCambioUniversidad(e.target.value)}
                    className={`h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] outline-none transition-colors focus:border-[#F97316] ${
                      erroresCampoDatos.universidadAliadaId
                        ? "border-[#FCA5A5]"
                        : "border-[#E2E8F0]"
                    }`}
                  >
                    <option value="">Selecciona una universidad...</option>
                    {universidades.map((u) => (
                      <option key={u.id} value={u.id}>
                        {u.nombre}
                      </option>
                    ))}
                  </select>
                )}
                {erroresCampoDatos.universidadAliadaId && (
                  <p className="mt-1 text-xs text-[#B91C1C]">
                    {erroresCampoDatos.universidadAliadaId}
                  </p>
                )}
              </div>

              <div>
                <label
                  htmlFor="perfil-carrera"
                  className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Carrera
                </label>
                {perfil ? (
                  <input
                    id="perfil-carrera"
                    type="text"
                    readOnly
                    value={nombreCarreraRegistrada}
                    className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-sm text-[#475569]"
                  />
                ) : (
                  <select
                    id="perfil-carrera"
                    disabled={!datosForm.universidadAliadaId || cargandoCarreras}
                    value={datosForm.carreraId}
                    onChange={(e) =>
                      setDatosForm((prev) => ({ ...prev, carreraId: e.target.value }))
                    }
                    className={`h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] outline-none transition-colors focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#94A3B8] ${
                      erroresCampoDatos.carreraId ? "border-[#FCA5A5]" : "border-[#E2E8F0]"
                    }`}
                  >
                    <option value="">
                      {!datosForm.universidadAliadaId
                        ? "Elige primero una universidad"
                        : cargandoCarreras
                          ? "Cargando carreras..."
                          : "Selecciona una carrera..."}
                    </option>
                    {carreras.map((c) => (
                      <option key={c.id} value={c.id}>
                        {c.nombre}
                      </option>
                    ))}
                  </select>
                )}
                {erroresCampoDatos.carreraId && (
                  <p className="mt-1 text-xs text-[#B91C1C]">{erroresCampoDatos.carreraId}</p>
                )}
              </div>

              <div>
                <label
                  htmlFor="perfil-periodo"
                  className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                >
                  Periodo Académico
                </label>
                {perfil ? (
                  <input
                    id="perfil-periodo"
                    type="text"
                    readOnly
                    value={nombrePeriodoRegistrado}
                    className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-[#F8FAFC] px-3 text-sm text-[#475569]"
                  />
                ) : (
                  <select
                    id="perfil-periodo"
                    value={datosForm.periodoAcademicoId}
                    onChange={(e) =>
                      setDatosForm((prev) => ({ ...prev, periodoAcademicoId: e.target.value }))
                    }
                    className={`h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] outline-none transition-colors focus:border-[#F97316] ${
                      erroresCampoDatos.periodoAcademicoId
                        ? "border-[#FCA5A5]"
                        : "border-[#E2E8F0]"
                    }`}
                  >
                    <option value="">Selecciona un periodo...</option>
                    {periodos.map((p) => (
                      <option key={p.id} value={p.id}>
                        {p.codigo} · {p.nombre}
                      </option>
                    ))}
                  </select>
                )}
                {erroresCampoDatos.periodoAcademicoId && (
                  <p className="mt-1 text-xs text-[#B91C1C]">
                    {erroresCampoDatos.periodoAcademicoId}
                  </p>
                )}
              </div>

              <div>
                <span className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                  Condición académica
                </span>
                <div className="grid grid-cols-2 gap-2.5">
                  {(["ADMITIDO", "MATRICULADO"] as const).map((opcion) => {
                    const activo = (perfil ? perfil.condicionAcademica : datosForm.condicionAcademica) === opcion;
                    return (
                      <button
                        key={opcion}
                        type="button"
                        disabled={perfil !== null}
                        onClick={() =>
                          setDatosForm((prev) => ({ ...prev, condicionAcademica: opcion }))
                        }
                        className={`flex h-10 items-center gap-2 rounded-lg border px-3 text-sm font-medium transition-colors ${
                          activo
                            ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                            : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                        } disabled:cursor-default`}
                      >
                        <span
                          className={`flex h-4 w-4 items-center justify-center rounded-full border ${
                            activo ? "border-[#F97316] bg-[#F97316]" : "border-[#CBD5E1]"
                          }`}
                        >
                          {activo && <span className="h-1.5 w-1.5 rounded-full bg-white" />}
                        </span>
                        <span>{ETIQUETAS_CONDICION_ACADEMICA[opcion]}</span>
                      </button>
                    );
                  })}
                </div>
              </div>
            </div>
          </section>

          <div className="flex flex-col gap-4 sm:flex-row sm:items-center sm:justify-between">
            {perfil === null ? (
              <div>
                <label className="flex cursor-pointer items-start gap-2.5 text-sm text-[#475569]">
                  <input
                    type="checkbox"
                    checked={datosForm.aceptaTratamientoDatos}
                    onChange={(e) =>
                      setDatosForm((prev) => ({
                        ...prev,
                        aceptaTratamientoDatos: e.target.checked,
                      }))
                    }
                    className="mt-0.5 h-4 w-4 rounded border-[#CBD5E1] accent-[#F97316]"
                  />
                  <span>
                    Acepto el tratamiento de mis datos personales para la evaluación y gestión de
                    solicitudes de beca.
                  </span>
                </label>
                {erroresCampoDatos.aceptaTratamientoDatos && (
                  <p className="mt-1 pl-6 text-xs text-[#B91C1C]">
                    {erroresCampoDatos.aceptaTratamientoDatos}
                  </p>
                )}
              </div>
            ) : (
              <p className="text-xs text-[#64748B]">
                Autorización de tratamiento de datos registrada.
              </p>
            )}

            <button
              type="submit"
              disabled={guardandoDatos}
              className="inline-flex h-10 shrink-0 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
            >
              <span>
                {perfil
                  ? "Continuar a perfil socioeconómico"
                  : guardandoDatos
                    ? "Guardando..."
                    : "Guardar y continuar"}
              </span>
              <ArrowRight className="h-4 w-4" />
            </button>
          </div>
        </form>
      )}

      {pestana === "socioeconomico" && (
        <>
          {perfil === null ? (
            <div className="rounded-xl border border-[#E2E8F0] bg-white p-8 text-center shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
              <p className="text-base font-semibold text-[#0F172A]">
                Primero registra tus datos personales y académicos
              </p>
              <p className="mt-1 text-sm text-[#64748B]">
                Necesitamos tu información base para asociar tu situación socioeconómica y grupo
                familiar.
              </p>
              <button
                type="button"
                onClick={() => setPestana("datos")}
                className="mt-4 inline-flex h-10 items-center gap-2 rounded-lg bg-[#F97316] px-4 text-sm font-semibold text-white hover:bg-[#EA580C]"
              >
                <ArrowLeft className="h-4 w-4" />
                <span>Ir a Datos Personales</span>
              </button>
            </div>
          ) : (
            <form onSubmit={manejarGuardarSocio} noValidate className="space-y-5">
              {socioSoloLectura ? (
                <div className="flex flex-col gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs text-[#475569] sm:flex-row sm:items-center sm:justify-between">
                  <span className="inline-flex items-center gap-2">
                    <CheckCircle2 className="h-4 w-4 shrink-0 text-[#16A34A]" />
                    Tu perfil socioeconómico y grupo familiar ya están completos.
                  </span>
                  <button
                    type="button"
                    onClick={() => {
                      setMensajeExito(null);
                      setEditandoSocio(true);
                    }}
                    className="inline-flex h-8 shrink-0 items-center justify-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                  >
                    <Pencil className="h-3.5 w-3.5 text-[#F97316]" />
                    <span>Editar información</span>
                  </button>
                </div>
              ) : (
                borradorSocioRestaurado && (
                  <div className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-[#BFDBFE] bg-[#EFF6FF] px-4 py-2.5 text-xs text-[#1E40AF]">
                    <span className="inline-flex items-center gap-2 font-medium">
                      <RotateCcw className="h-3.5 w-3.5" />
                      Se restauró tu borrador guardado automáticamente.
                    </span>
                    <button
                      type="button"
                      onClick={descartarBorradorSocio}
                      className="font-semibold text-[#1D4ED8] hover:underline"
                    >
                      Descartar borrador
                    </button>
                  </div>
                )
              )}

              <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
                <div className="mb-5 flex items-center gap-2.5">
                  <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                    <Briefcase className="h-4 w-4" />
                  </span>
                  <h2 className="text-base font-bold text-[#0F172A]">
                    Situación académica y laboral del postulante
                  </h2>
                </div>

                <div className="grid grid-cols-1 gap-4 md:grid-cols-2">
                  <div>
                    <label
                      htmlFor="socio-estado-civil"
                      className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                    >
                      Estado civil
                    </label>
                    <select
                      id="socio-estado-civil"
                      disabled={socioSoloLectura}
                      value={socioForm.estadoCivil}
                      onChange={(e) =>
                        setSocioForm((prev) => ({
                          ...prev,
                          estadoCivil: e.target.value as EstadoCivilCodigo,
                        }))
                      }
                      className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#475569]"
                    >
                      {(Object.keys(ETIQUETAS_ESTADO_CIVIL) as EstadoCivilCodigo[]).map((codigo) => (
                        <option key={codigo} value={codigo}>
                          {ETIQUETAS_ESTADO_CIVIL[codigo]}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <div className="mb-1.5 flex items-center justify-between">
                      <label
                        htmlFor="socio-promedio"
                        className="text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                      >
                        Promedio académico actual
                      </label>
                      <span className="text-[11px] text-[#94A3B8]">Escala de 0 a 20</span>
                    </div>
                    <input
                      id="socio-promedio"
                      type="text"
                      inputMode="decimal"
                      disabled={socioSoloLectura}
                      value={socioForm.promedioActual}
                      onChange={(e) => actualizarCampoSocio("promedioActual", e.target.value)}
                      onBlur={() => marcarCampoSocioTocado("promedioActual")}
                      placeholder="Ej. 17.40"
                      className={`h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#475569] ${
                        erroresCampoSocio.promedioActual ? "border-[#FCA5A5]" : "border-[#E2E8F0]"
                      }`}
                    />
                    {erroresCampoSocio.promedioActual && (
                      <p className="mt-1 text-xs text-[#B91C1C]">
                        {erroresCampoSocio.promedioActual}
                      </p>
                    )}
                  </div>

                  <div>
                    <span className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                      ¿Trabajas actualmente?
                    </span>
                    <div className="grid grid-cols-2 gap-2.5">
                      {[
                        { valor: true, label: "Sí" },
                        { valor: false, label: "No" },
                      ].map((op) => {
                        const activo = socioForm.trabaja === op.valor;
                        return (
                          <button
                            key={op.label}
                            type="button"
                            disabled={socioSoloLectura}
                            onClick={() => manejarCambioTrabaja(op.valor)}
                            className={`flex h-10 items-center gap-2 rounded-lg border px-3 text-sm font-medium transition-colors ${
                              activo
                                ? "border-[#FED7AA] bg-[#FFF7ED] text-[#EA580C]"
                                : "border-[#E2E8F0] bg-white text-[#475569] hover:bg-[#F8FAFC]"
                            } disabled:cursor-default disabled:hover:bg-white`}
                          >
                            <span
                              className={`flex h-4 w-4 items-center justify-center rounded-full border ${
                                activo ? "border-[#F97316] bg-[#F97316]" : "border-[#CBD5E1]"
                              }`}
                            >
                              {activo && <span className="h-1.5 w-1.5 rounded-full bg-white" />}
                            </span>
                            <span>{op.label}</span>
                          </button>
                        );
                      })}
                    </div>
                  </div>

                  <div>
                    <label
                      htmlFor="socio-ocupacion"
                      className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                    >
                      Ocupación actual
                    </label>
                    <select
                      id="socio-ocupacion"
                      disabled={socioSoloLectura}
                      value={socioForm.ocupacion}
                      onChange={(e) =>
                        setSocioForm((prev) => ({
                          ...prev,
                          ocupacion: e.target.value as OcupacionCodigo,
                        }))
                      }
                      className="h-10 w-full rounded-lg border border-[#E2E8F0] bg-white px-3 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#475569]"
                    >
                      {opcionesOcupacionPostulante.map((codigo) => (
                        <option key={codigo} value={codigo}>
                          {ETIQUETAS_OCUPACION[codigo]}
                        </option>
                      ))}
                    </select>
                  </div>

                  <div>
                    <label
                      htmlFor="socio-ingreso-propio"
                      className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
                    >
                      Ingreso mensual propio (USD)
                    </label>
                    <div className="relative">
                      <span className="pointer-events-none absolute left-3 top-1/2 -translate-y-1/2 text-sm text-[#64748B]">
                        $
                      </span>
                      <input
                        id="socio-ingreso-propio"
                        type="text"
                        inputMode="decimal"
                        disabled={socioSoloLectura}
                        value={socioForm.ingresoMensualPostulante}
                        onChange={(e) =>
                          actualizarCampoSocio("ingresoMensualPostulante", e.target.value)
                        }
                        onBlur={() => marcarCampoSocioTocado("ingresoMensualPostulante")}
                        placeholder="0.00"
                        className={`h-10 w-full rounded-lg border bg-white pl-7 pr-3 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#475569] ${
                          erroresCampoSocio.ingresoMensualPostulante
                            ? "border-[#FCA5A5]"
                            : "border-[#E2E8F0]"
                        }`}
                      />
                    </div>
                    {erroresCampoSocio.ingresoMensualPostulante && (
                      <p className="mt-1 text-xs text-[#B91C1C]">
                        {erroresCampoSocio.ingresoMensualPostulante}
                      </p>
                    )}
                  </div>
                </div>
              </section>

              <section className="rounded-xl border border-[#E2E8F0] bg-white p-6 shadow-[0_1px_3px_rgba(15,23,42,0.03)]">
                <div className="mb-5 flex flex-wrap items-center justify-between gap-3">
                  <div className="flex items-center gap-2.5">
                    <span className="flex h-8 w-8 items-center justify-center rounded-lg bg-[#FFF7ED] text-[#EA580C]">
                      <Users className="h-4 w-4" />
                    </span>
                    <h2 className="text-base font-bold text-[#0F172A]">
                      Integrantes del grupo familiar
                    </h2>
                  </div>
                  {!socioSoloLectura && (
                    <button
                      type="button"
                      onClick={agregarIntegrante}
                      className="inline-flex h-9 items-center gap-1.5 rounded-lg border border-[#E2E8F0] bg-white px-3 text-xs font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                    >
                      <Plus className="h-3.5 w-3.5 text-[#F97316]" />
                      <span>Agregar integrante</span>
                    </button>
                  )}
                </div>

                {socioForm.miembrosFamiliares.length === 0 ? (
                  <div className="rounded-xl border border-dashed border-[#CBD5E1] bg-[#F8FAFC] px-4 py-6 text-center text-sm text-[#64748B]">
                    {socioSoloLectura
                      ? "No se registraron integrantes adicionales en tu grupo familiar."
                      : "Aún no has agregado integrantes. Si vives con familiares o dependes de ellos económicamente, agrégalos aquí para calcular el ingreso familiar total."}
                  </div>
                ) : (
                  <div className="space-y-3">
                    {socioForm.miembrosFamiliares.map((miembro, indice) => (
                      <div
                        key={miembro.idLocal}
                        className={`grid grid-cols-1 gap-3 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] p-4 sm:grid-cols-2 lg:items-end ${
                          socioSoloLectura
                            ? "lg:grid-cols-[1fr_110px_1fr_150px]"
                            : "lg:grid-cols-[1fr_110px_1fr_150px_40px]"
                        }`}
                      >
                        <div>
                          <label className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                            Parentesco
                          </label>
                          <select
                            disabled={socioSoloLectura}
                            value={miembro.parentesco}
                            onChange={(e) =>
                              actualizarIntegrante(miembro.idLocal, "parentesco", e.target.value)
                            }
                            className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F1F5F9]/70 disabled:text-[#475569]"
                          >
                            {TODOS_LOS_PARENTESCOS.map((codigo) => (
                              <option key={codigo} value={codigo}>
                                {ETIQUETAS_PARENTESCO[codigo]}
                              </option>
                            ))}
                          </select>
                        </div>

                        <div>
                          <label className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                            Edad
                          </label>
                          <input
                            type="text"
                            inputMode="numeric"
                            maxLength={3}
                            disabled={socioSoloLectura}
                            value={miembro.edad}
                            onChange={(e) =>
                              actualizarIntegrante(miembro.idLocal, "edad", e.target.value, indice)
                            }
                            onBlur={() =>
                              setErroresCampoSocio((prev) => ({
                                ...prev,
                                [`miembro_edad_${indice}`]:
                                  validarEdadFamiliar(miembro.edad, indice) ?? "",
                              }))
                            }
                            placeholder="Ej. 48"
                            className={`h-9 w-full rounded-lg border bg-white px-2.5 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F1F5F9]/70 disabled:text-[#475569] ${
                              erroresCampoSocio[`miembro_edad_${indice}`]
                                ? "border-[#FCA5A5]"
                                : "border-[#E2E8F0]"
                            }`}
                          />
                        </div>

                        <div>
                          <label className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                            Ocupación
                          </label>
                          <select
                            disabled={socioSoloLectura}
                            value={miembro.ocupacion}
                            onChange={(e) =>
                              actualizarIntegrante(miembro.idLocal, "ocupacion", e.target.value)
                            }
                            className="h-9 w-full rounded-lg border border-[#E2E8F0] bg-white px-2.5 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F1F5F9]/70 disabled:text-[#475569]"
                          >
                            {TODAS_LAS_OCUPACIONES.map((codigo) => (
                              <option key={codigo} value={codigo}>
                                {ETIQUETAS_OCUPACION[codigo]}
                              </option>
                            ))}
                          </select>
                        </div>

                        <div>
                          <label className="mb-1 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]">
                            Ingreso mensual
                          </label>
                          <div className="relative">
                            <span className="pointer-events-none absolute left-2.5 top-1/2 -translate-y-1/2 text-xs text-[#64748B]">
                              $
                            </span>
                            <input
                              type="text"
                              inputMode="decimal"
                              disabled={socioSoloLectura}
                              value={miembro.ingresoMensual}
                              onChange={(e) =>
                                actualizarIntegrante(
                                  miembro.idLocal,
                                  "ingresoMensual",
                                  e.target.value,
                                  indice,
                                )
                              }
                              onBlur={() =>
                                setErroresCampoSocio((prev) => ({
                                  ...prev,
                                  [`miembro_ingreso_${indice}`]:
                                    validarMontoNoNegativo(
                                      miembro.ingresoMensual,
                                      `Revisa el ingreso del integrante #${indice + 1}.`,
                                    ) ?? "",
                                }))
                              }
                              placeholder="0.00"
                              className={`h-9 w-full rounded-lg border bg-white pl-6 pr-2.5 text-sm text-[#0F172A] outline-none focus:border-[#F97316] disabled:bg-[#F1F5F9]/70 disabled:text-[#475569] ${
                                erroresCampoSocio[`miembro_ingreso_${indice}`]
                                  ? "border-[#FCA5A5]"
                                  : "border-[#E2E8F0]"
                              }`}
                            />
                          </div>
                        </div>

                        {!socioSoloLectura && (
                          <button
                            type="button"
                            onClick={() => eliminarIntegrante(miembro.idLocal)}
                            className="inline-flex h-9 w-9 items-center justify-center rounded-lg border border-[#FEE2E2] bg-white text-[#DC2626] transition-colors hover:bg-[#FEF2F2]"
                            title={`Eliminar integrante #${indice + 1}`}
                            aria-label={`Eliminar integrante #${indice + 1}`}
                          >
                            <Trash2 className="h-4 w-4" />
                          </button>
                        )}
                      </div>
                    ))}
                  </div>
                )}

                {Object.entries(erroresCampoSocio)
                  .filter(([clave, mensaje]) => clave.startsWith("miembro_") && Boolean(mensaje))
                  .map(([clave, mensaje]) => (
                    <p key={clave} className="mt-2 text-xs text-[#B91C1C]">
                      {mensaje}
                    </p>
                  ))}

                <div className="mt-5 flex flex-col gap-2 rounded-xl border border-[#E2E8F0] bg-[#F8FAFC] px-4 py-3 text-xs sm:flex-row sm:items-center sm:justify-between sm:text-sm">
                  <p className="inline-flex items-center gap-2 text-[#475569]">
                    <Users className="h-4 w-4 text-[#64748B]" />
                    <span>
                      Total de integrantes (incluyéndote):{" "}
                      <strong className="font-semibold text-[#0F172A]">
                        {totalIntegrantes} {totalIntegrantes === 1 ? "persona" : "personas"}
                      </strong>
                    </span>
                  </p>
                  <p className="text-[#475569]">
                    Ingreso familiar mensual total:{" "}
                    <strong className="font-bold text-[#0F172A]">
                      {formatearMonedaUsd(ingresoFamiliarTotal)}
                    </strong>
                  </p>
                </div>
              </section>

              <div className="flex flex-col gap-3 sm:flex-row sm:items-center sm:justify-between">
                <button
                  type="button"
                  onClick={() => setPestana("datos")}
                  className="inline-flex h-10 items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] hover:text-[#0F172A]"
                >
                  <ArrowLeft className="h-4 w-4" />
                  <span>Volver a datos personales</span>
                </button>

                {socioSoloLectura ? (
                  <div className="flex flex-col gap-2.5 sm:flex-row sm:items-center">
                    <button
                      type="button"
                      onClick={() => {
                        setMensajeExito(null);
                        setEditandoSocio(true);
                      }}
                      className="inline-flex h-10 items-center justify-center gap-2 rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#0F172A] transition-colors hover:bg-[#F8FAFC]"
                    >
                      <Pencil className="h-4 w-4 text-[#F97316]" />
                      <span>Editar información</span>
                    </button>
                    <Link
                      href="/convocatorias-abiertas"
                      className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C]"
                    >
                      <span>Explorar convocatorias abiertas</span>
                      <ArrowRight className="h-4 w-4" />
                    </Link>
                  </div>
                ) : (
                  <div className="flex flex-col gap-2.5 sm:flex-row sm:items-center">
                    {perfil.estadoPerfil === "COMPLETO" && (
                      <button
                        type="button"
                        disabled={guardandoSocio}
                        onClick={cancelarEdicionSocio}
                        className="inline-flex h-10 items-center justify-center rounded-lg border border-[#E2E8F0] bg-white px-4 text-sm font-semibold text-[#475569] transition-colors hover:bg-[#F8FAFC] disabled:opacity-60"
                      >
                        Cancelar edición
                      </button>
                    )}
                    <button
                      type="submit"
                      disabled={guardandoSocio}
                      className="inline-flex h-10 items-center justify-center gap-2 rounded-lg bg-[#F97316] px-5 text-sm font-semibold text-white shadow-xs transition-colors hover:bg-[#EA580C] disabled:cursor-not-allowed disabled:opacity-60"
                    >
                      <CheckCircle2 className="h-4 w-4" />
                      <span>
                        {guardandoSocio
                          ? "Guardando..."
                          : perfil.estadoPerfil === "COMPLETO"
                            ? "Guardar cambios"
                            : "Guardar perfil socioeconómico"}
                      </span>
                    </button>
                  </div>
                )}
              </div>
            </form>
          )}
        </>
      )}
    </div>
  );
}

interface CampoTextoProps {
  id: string;
  label: string;
  value: string;
  onChange: (valor: string) => void;
  onBlur?: () => void;
  placeholder?: string;
  helperText?: string;
  type?: "text" | "email" | "tel";
  inputMode?: React.HTMLAttributes<HTMLInputElement>["inputMode"];
  maxLength?: number;
  disabled?: boolean;
  error?: string;
}

function CampoTexto({
  id,
  label,
  value,
  onChange,
  onBlur,
  placeholder,
  helperText,
  type = "text",
  inputMode,
  maxLength,
  disabled = false,
  error,
}: CampoTextoProps) {
  return (
    <div>
      <label
        htmlFor={id}
        className="mb-1.5 block text-[11px] font-semibold uppercase tracking-wider text-[#64748B]"
      >
        {label}
      </label>
      <input
        id={id}
        type={type}
        inputMode={inputMode}
        maxLength={maxLength}
        disabled={disabled}
        value={value}
        onChange={(e) => onChange(e.target.value)}
        onBlur={onBlur}
        placeholder={placeholder}
        className={`h-10 w-full rounded-lg border bg-white px-3 text-sm text-[#0F172A] outline-none transition-colors placeholder:text-[#94A3B8] focus:border-[#F97316] disabled:bg-[#F8FAFC] disabled:text-[#475569] ${
          error ? "border-[#FCA5A5]" : "border-[#E2E8F0]"
        }`}
      />
      {error ? (
        <p className="mt-1 text-xs text-[#B91C1C]">{error}</p>
      ) : (
        helperText && !disabled && <p className="mt-1 text-[11px] text-[#64748B]">{helperText}</p>
      )}
    </div>
  );
}
