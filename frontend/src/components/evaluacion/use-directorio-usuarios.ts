"use client";

import { textoVisible } from "@/lib/presentacion";
import { useCallback, useEffect, useMemo, useRef, useState } from "react";
import { useSession } from "next-auth/react";
import type { UsuarioInternoDto, UsuarioInternoResumenDto } from "@/lib/api/ms-plt/types";
import {
  listarUsuariosInternos,
  obtenerUsuarioInternoPorId,
} from "@/lib/api/ms-plt/usuarios-internos.service";
import { esGuidValido } from "@/lib/api/ms-prg/formatters";
import { tienePermiso } from "@/lib/auth/permissions";

const cacheDetalleUsuarioMemoria = new Map<string, UsuarioInternoDto>();
const cacheNombrePorSubjectMemoria = new Map<string, string>();
const suscriptoresNombres = new Set<() => void>();

function notificarCambioNombres(): void {
  for (const suscriptor of suscriptoresNombres) {
    suscriptor();
  }
}

function normalizarTextoBusqueda(texto: string): string {
  return texto
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .trim();
}

export function formatearNombreUsuarioInterno(
  usuario: Pick<UsuarioInternoResumenDto, "nombres" | "apellidos" | "emailLogin">,
): string {
  const completo = `${usuario.nombres} ${usuario.apellidos}`.trim();
  return textoVisible(completo) || textoVisible(usuario.emailLogin, "Usuario interno");
}

export function registrarNombreEnDirectorioMemoria(
  subjectId?: string | null,
  nombre?: string | null,
): void {
  const clave = subjectId?.trim().toLowerCase() ?? "";
  const etiqueta = textoVisible(nombre);
  if (!clave || !etiqueta) {
    return;
  }

  if (cacheNombrePorSubjectMemoria.get(clave) === etiqueta) {
    return;
  }

  cacheNombrePorSubjectMemoria.set(clave, etiqueta);
  notificarCambioNombres();
}

export function obtenerNombreEnDirectorioMemoria(subjectId?: string | null): string | null {
  const clave = subjectId?.trim().toLowerCase() ?? "";
  if (!clave) {
    return null;
  }
  return cacheNombrePorSubjectMemoria.get(clave) ?? null;
}

export function filtrarUsuariosInternos(
  usuarios: readonly UsuarioInternoResumenDto[],
  termino: string,
): UsuarioInternoResumenDto[] {
  const consulta = normalizarTextoBusqueda(termino);
  if (!consulta) {
    return [...usuarios];
  }

  return usuarios.filter((usuario) => {
    const campos = [
      usuario.nombres,
      usuario.apellidos,
      `${usuario.nombres} ${usuario.apellidos}`,
      usuario.emailLogin,
    ];
    return campos.some((campo) => normalizarTextoBusqueda(campo).includes(consulta));
  });
}

export interface UseDirectorioUsuariosOptions {
  habilitado?: boolean;
  codigoRol?: string;
  programaId?: string;
  excluirSubjectIds?: readonly string[];
}

export interface UseDirectorioUsuariosResult {
  usuarios: readonly UsuarioInternoResumenDto[];
  cargando: boolean;
  degradado: boolean;
  parcial: boolean;
  totalRegistros: number;
  resolviendoSubjectId: boolean;
  nombrePorSubjectId: ReadonlyMap<string, string>;
  obtenerNombrePorSubjectId: (subjectId?: string | null) => string | null;
  filtrarUsuarios: (termino: string) => UsuarioInternoResumenDto[];
  resolverSubjectId: (usuarioId: string) => Promise<string | null>;
  registrarNombre: (subjectId?: string | null, nombre?: string | null) => void;
  recargar: () => void;
}

export function useDirectorioUsuarios(
  opciones: UseDirectorioUsuariosOptions = {},
): UseDirectorioUsuariosResult {
  const { habilitado = true, codigoRol, programaId, excluirSubjectIds } = opciones;
  const { data: session, status } = useSession();
  const puedeListarUsuariosInternos = tienePermiso(
    session?.user?.permissions,
    "usuarios:asignar_roles",
  );

  const [usuarios, setUsuarios] = useState<UsuarioInternoResumenDto[]>([]);
  const [cargando, setCargando] = useState(false);
  const [degradado, setDegradado] = useState(false);
  const [parcial, setParcial] = useState(false);
  const [totalRegistros, setTotalRegistros] = useState(0);
  const [resolviendoSubjectId, setResolviendoSubjectId] = useState(false);
  const [versionNombres, setVersionNombres] = useState(0);
  const [contadorRecarga, setContadorRecarga] = useState(0);

  const solicitudCatalogoRef = useRef(0);
  const solicitudDetalleRef = useRef(0);
  const abortDetalleRef = useRef<AbortController | null>(null);

  useEffect(() => {
    const manejarCambio = () => setVersionNombres((prev) => prev + 1);
    suscriptoresNombres.add(manejarCambio);
    return () => {
      suscriptoresNombres.delete(manejarCambio);
    };
  }, []);

  useEffect(() => {
    return () => {
      abortDetalleRef.current?.abort();
    };
  }, []);

  useEffect(() => {
    if (!habilitado || status === "loading") {
      solicitudCatalogoRef.current += 1;
      setCargando(false);
      return;
    }

    if (!puedeListarUsuariosInternos) {
      solicitudCatalogoRef.current += 1;
      setUsuarios([]);
      setTotalRegistros(0);
      setParcial(false);
      setDegradado(true);
      setCargando(false);
      return;
    }

    const controller = new AbortController();
    const solicitudId = ++solicitudCatalogoRef.current;

    async function cargarDirectorio() {
      setCargando(true);
      setDegradado(false);
      setParcial(false);

      try {
        const respuesta = await listarUsuariosInternos(
          {
            estado: "Activo",
            codigoRol: codigoRol?.trim() || undefined,
            programaId: programaId?.trim() || undefined,
            pagina: 1,
            tamanoPagina: 100,
          },
          controller.signal,
        );

        if (controller.signal.aborted || solicitudCatalogoRef.current !== solicitudId) {
          return;
        }

        const activos = respuesta.elementos.filter((item) => item.estado === "ACTIVO");
        setUsuarios(activos);
        setTotalRegistros(respuesta.totalRegistros);
        setParcial(
          respuesta.totalPaginas > 1 || respuesta.totalRegistros > respuesta.elementos.length,
        );
        setDegradado(activos.length === 0);
      } catch {
        if (controller.signal.aborted || solicitudCatalogoRef.current !== solicitudId) {
          return;
        }
        setUsuarios([]);
        setTotalRegistros(0);
        setParcial(false);
        setDegradado(true);
      } finally {
        if (!controller.signal.aborted && solicitudCatalogoRef.current === solicitudId) {
          setCargando(false);
        }
      }
    }

    void cargarDirectorio();

    return () => {
      controller.abort();
    };
  }, [habilitado, status, puedeListarUsuariosInternos, codigoRol, programaId, contadorRecarga]);

  const excluidosNormalizados = useMemo(() => {
    const conjunto = new Set<string>();
    if (!excluirSubjectIds) {
      return conjunto;
    }
    for (const id of excluirSubjectIds) {
      const limpio = id.trim().toLowerCase();
      if (limpio) {
        conjunto.add(limpio);
      }
    }
    return conjunto;
  }, [excluirSubjectIds]);

  const usuariosVisibles = useMemo(() => {
    if (excluidosNormalizados.size === 0) {
      return usuarios;
    }

    return usuarios.filter((usuario) => {
      const idNormalizado = usuario.id.trim().toLowerCase();
      if (excluidosNormalizados.has(idNormalizado)) {
        return false;
      }

      const detalleCacheado = cacheDetalleUsuarioMemoria.get(idNormalizado);
      const subjectCacheado = detalleCacheado?.keycloakSubjectId?.trim().toLowerCase();
      if (subjectCacheado && excluidosNormalizados.has(subjectCacheado)) {
        return false;
      }

      return true;
    });
  }, [usuarios, excluidosNormalizados]);

  const filtrarUsuarios = useCallback(
    (termino: string) => filtrarUsuariosInternos(usuariosVisibles, termino),
    [usuariosVisibles],
  );

  const resolverSubjectId = useCallback(
    async (usuarioId: string): Promise<string | null> => {
      const limpio = usuarioId.trim();
      if (!limpio) {
        return null;
      }

      const clave = limpio.toLowerCase();
      const enCache = cacheDetalleUsuarioMemoria.get(clave);
      if (enCache) {
        const subject = enCache.keycloakSubjectId?.trim() ?? "";
        if (esGuidValido(subject)) {
          registrarNombreEnDirectorioMemoria(subject, formatearNombreUsuarioInterno(enCache));
          return subject;
        }
        return null;
      }

      if (!puedeListarUsuariosInternos) {
        return null;
      }

      abortDetalleRef.current?.abort();
      const controller = new AbortController();
      abortDetalleRef.current = controller;
      const solicitudId = ++solicitudDetalleRef.current;

      setResolviendoSubjectId(true);
      try {
        const detalle = await obtenerUsuarioInternoPorId(limpio, controller.signal);
        cacheDetalleUsuarioMemoria.set(clave, detalle);

        const subject = detalle.keycloakSubjectId?.trim() ?? "";
        if (esGuidValido(subject)) {
          registrarNombreEnDirectorioMemoria(subject, formatearNombreUsuarioInterno(detalle));
        }

        if (controller.signal.aborted || solicitudDetalleRef.current !== solicitudId) {
          return null;
        }

        return esGuidValido(subject) ? subject : null;
      } catch {
        return null;
      } finally {
        if (!controller.signal.aborted && solicitudDetalleRef.current === solicitudId) {
          setResolviendoSubjectId(false);
        }
      }
    },
    [puedeListarUsuariosInternos],
  );

  const nombrePorSubjectId = useMemo<ReadonlyMap<string, string>>(() => {
    void versionNombres;
    return new Map(cacheNombrePorSubjectMemoria);
  }, [versionNombres]);

  const obtenerNombrePorSubjectId = useCallback(
    (subjectId?: string | null): string | null => {
      const clave = subjectId?.trim().toLowerCase() ?? "";
      if (!clave) {
        return null;
      }
      return nombrePorSubjectId.get(clave) ?? null;
    },
    [nombrePorSubjectId],
  );

  const recargar = useCallback(() => {
    setContadorRecarga((prev) => prev + 1);
  }, []);

  return {
    usuarios: usuariosVisibles,
    cargando,
    degradado,
    parcial,
    totalRegistros,
    resolviendoSubjectId,
    nombrePorSubjectId,
    obtenerNombrePorSubjectId,
    filtrarUsuarios,
    resolverSubjectId,
    registrarNombre: registrarNombreEnDirectorioMemoria,
    recargar,
  };
}
