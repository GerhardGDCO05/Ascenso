"use client";

import { useCallback, useEffect, useMemo, useState } from "react";
import { useRouter } from "next/navigation";
import { configuracionesBecas } from "@/components/becas/beca-section-configs";
import {
  BecaSectionShell,
  crearFiltrosDesdeConfig,
  type BecaKpiValor,
} from "@/components/becas/beca-section-shell";
import { usePermisosBeca } from "@/components/becas/beca-session";
import {
  AvisoPendienteContrato,
  AvisoRolBeca,
  CLASE_BOTON_SECUNDARIO,
  DatoResumenBeca,
} from "@/components/becas/campos-beca";
import { Badge } from "@/components/ui/badge";
import { Modal } from "@/components/ui/modal";
import { ProblemAlert } from "@/components/ui/problem-alert";
import { etiquetaCodigo, varianteEstado } from "@/lib/api/ms-becas/catalogo";
import { formatearFechaHora, truncarGuid } from "@/lib/api/ms-becas/formatters";
import {
  esErrorConsultaPendiente,
  esErrorServicioNoDisponible,
  errorVisibleBeca,
  textoVisibleBeca,
} from "@/lib/api/ms-becas/http";
import { consultarConfiguracionBecas } from "@/lib/api/ms-becas/configuracion.service";
import type {
  ConfiguracionBecaItemDto,
  PaginaConfiguracionBecasDto,
} from "@/lib/api/ms-becas/types";

const TAMANO_PAGINA = 10;
const config = configuracionesBecas.configuracion;

function idFiltro(valor?: string): string | undefined {
  const limpio = valor?.trim();
  return limpio ? limpio : undefined;
}

export function ConfiguracionView() {
  const router = useRouter();
  const { cargandoSesion, esUsuarioExternoPortal, puedeAccederPanelBecas } = usePermisosBeca();
  const [pagina, setPagina] = useState(1);
  const [filtros, setFiltros] = useState<Record<string, string>>({});
  const [filtrosAplicados, setFiltrosAplicados] = useState<Record<string, string>>({});
  const [datos, setDatos] = useState<PaginaConfiguracionBecasDto | null>(null);
  const [cargandoLista, setCargandoLista] = useState(true);
  const [errorLista, setErrorLista] = useState<unknown>(null);
  const [detalle, setDetalle] = useState<ConfiguracionBecaItemDto | null>(null);

  useEffect(() => {
    if (!cargandoSesion && esUsuarioExternoPortal) {
      router.replace("/mis-becas");
    }
  }, [cargandoSesion, esUsuarioExternoPortal, router]);

  const cargarLista = useCallback(async () => {
    if (cargandoSesion || esUsuarioExternoPortal || !puedeAccederPanelBecas) {
      setCargandoLista(false);
      return;
    }
    setCargandoLista(true);
    setErrorLista(null);
    try {
      const respuesta = await consultarConfiguracionBecas({
        pagina,
        tamanoPagina: TAMANO_PAGINA,
        busqueda: idFiltro(filtrosAplicados["Buscar parámetro"]),
        tipo: idFiltro(filtrosAplicados["Tipo"]),
        origen: idFiltro(filtrosAplicados["Origen"]),
      });
      setDatos(respuesta);
    } catch (err) {
      setDatos(null);
      setErrorLista(errorVisibleBeca(err));
    } finally {
      setCargandoLista(false);
    }
  }, [cargandoSesion, esUsuarioExternoPortal, puedeAccederPanelBecas, pagina, filtrosAplicados]);

  useEffect(() => {
    void cargarLista();
  }, [cargarLista]);

  const consultaPendiente = esErrorConsultaPendiente(errorLista);
  const servicioNoDisponible = esErrorServicioNoDisponible(errorLista);
  const items = useMemo(() => datos?.items ?? [], [datos]);

  const kpis = useMemo<BecaKpiValor[]>(() => {
    if (!datos) {
      return [
        { value: "—", footer: "Configuración propia" },
        { value: "—", footer: "Otorgamiento y ciclo" },
        { value: "—", footer: "Estados permitidos" },
        { value: "—", footer: "Configuración incompleta" },
      ];
    }

    const parametros = items.filter((item) => item.tipo === "PARAMETRO").length;
    const reglas = items.filter((item) => item.tipo === "REGLA").length;
    const estados = items.filter((item) => item.tipo === "ESTADO").length;

    return [
      { value: String(parametros), footer: "Parámetros en la página visible" },
      { value: String(reglas), footer: "Reglas en la página visible" },
      { value: String(estados), footer: "Estados en la página visible" },
      {
        value: "—",
        footer: "Sin indicador de alertas en el contrato actual",
      },
    ];
  }, [datos, items]);

  function manejarAplicarFiltros() {
    setPagina(1);
    setFiltrosAplicados({ ...filtros });
  }

  const avisoLista = errorLista ? (
    consultaPendiente ? (
      <AvisoPendienteContrato
        titulo={
          servicioNoDisponible
            ? "No se pudo consultar la administración de becas"
            : "Administración de becas pendiente de contrato"
        }
        descripcion={
          servicioNoDisponible
            ? "El servicio de becas no respondió. Los parámetros y reglas se mostrarán cuando el servicio esté disponible."
            : "El servicio aún no expone parámetros, reglas o condiciones configurables de becas. La vista queda preparada sin datos simulados."
        }
        onReintentar={() => void cargarLista()}
        reintentando={cargandoLista}
      />
    ) : (
      <ProblemAlert error={errorLista} onDismiss={() => setErrorLista(null)} />
    )
  ) : undefined;

  if (!cargandoSesion && !puedeAccederPanelBecas) {
    return (
      <div className="mx-auto max-w-2xl py-8">
        <AvisoRolBeca mensaje="No cuentas con permisos para consultar la configuración de becas." />
      </div>
    );
  }

  return (
    <>
      <BecaSectionShell
        config={config}
        kpis={kpis}
        estado={
          cargandoLista
            ? { label: "Consultando configuración...", variant: "neutral" }
            : datos
              ? { label: "Listado conectado", variant: "success" }
              : consultaPendiente
                ? { label: "Listado pendiente", variant: "warning" }
                : errorLista
                  ? { label: "Error de consulta", variant: "danger" }
                  : { label: config.status, variant: config.statusVariant }
        }
        filtros={crearFiltrosDesdeConfig(config, filtros, (label, valor) =>
          setFiltros((prev) => ({ ...prev, [label]: valor })),
        )}
        onAplicarFiltros={manejarAplicarFiltros}
        aplicandoFiltros={cargandoLista}
        avisoLista={avisoLista}
        cargando={cargandoLista}
        hayRegistros={items.length > 0}
        mostrarEstadoVacio={!errorLista}
        paginacion={
          datos && items.length > 0
            ? {
                pagina: datos.pagina,
                tamanoPagina: datos.tamanoPagina,
                totalRegistros: datos.totalRegistros,
                onChangePagina: setPagina,
                etiquetaEntidad: "parámetros",
              }
            : undefined
        }
        descripcionTabla="Parámetros propios, reglas de otorgamiento, estados y condiciones"
      >
        {items.map((item) => (
          <tr key={item.id} className="hover:bg-[#F8FAFC]">
            <td className="px-4 py-3">
              <div className="font-semibold text-[#0F172A]">{item.nombre}</div>
              {item.descripcion && (
                <div className="mt-0.5 text-[11px] text-[#64748B]">
                  {textoVisibleBeca(item.descripcion)}
                </div>
              )}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {etiquetaCodigo(item.tipo)}
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              {textoVisibleBeca(item.origen) || "—"}
            </td>
            <td className="max-w-[220px] px-4 py-3">
              <span className="block truncate font-mono text-[11px] text-[#0F172A]">
                {item.valor}
              </span>
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <div className="text-[11px]">
                {item.vigenteDesde ? formatearFechaHora(item.vigenteDesde) : "—"}
              </div>
              <div className="text-[10px] text-[#64748B]">
                {item.vigenteHasta
                  ? `Hasta ${formatearFechaHora(item.vigenteHasta)}`
                  : "Sin fecha de fin"}
              </div>
            </td>
            <td className="whitespace-nowrap px-4 py-3">
              <div className="flex flex-wrap items-center gap-1.5">
                <Badge variant={item.activo ? "success" : "neutral"} dot>
                  {item.activo ? "Activo" : "Inactivo"}
                </Badge>
                <button
                  type="button"
                  onClick={() => setDetalle(item)}
                  className={CLASE_BOTON_SECUNDARIO}
                >
                  Ver detalle
                </button>
              </div>
            </td>
          </tr>
        ))}
      </BecaSectionShell>

      <Modal
        open={detalle !== null}
        onClose={() => setDetalle(null)}
        title={detalle?.nombre ?? "Detalle de configuración"}
        subtitle={detalle ? etiquetaCodigo(detalle.tipo) : undefined}
        eyebrow="Administración de becas"
        maxWidthClass="max-w-xl"
        footer={
          <button
            type="button"
            onClick={() => setDetalle(null)}
            className={CLASE_BOTON_SECUNDARIO}
          >
            Cerrar
          </button>
        }
      >
        {detalle && (
          <div className="space-y-4">
            {detalle.descripcion && (
              <p className="text-sm leading-relaxed text-[#475569]">
                {textoVisibleBeca(detalle.descripcion)}
              </p>
            )}
            <div className="grid gap-3 sm:grid-cols-2">
              <DatoResumenBeca label="Tipo">{etiquetaCodigo(detalle.tipo)}</DatoResumenBeca>
              <DatoResumenBeca label="Origen">
                {textoVisibleBeca(detalle.origen) || "—"}
              </DatoResumenBeca>
              <DatoResumenBeca label="Valor">
                <span className="break-all font-mono text-[11px]">{detalle.valor}</span>
              </DatoResumenBeca>
              <DatoResumenBeca label="Estado">
                <Badge variant={varianteEstado(detalle.activo ? "ACTIVO" : "REEMPLAZADO")} dot>
                  {detalle.activo ? "Activo" : "Inactivo"}
                </Badge>
              </DatoResumenBeca>
              <DatoResumenBeca label="Vigente desde">
                {formatearFechaHora(detalle.vigenteDesde)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Vigente hasta">
                {formatearFechaHora(detalle.vigenteHasta)}
              </DatoResumenBeca>
              <DatoResumenBeca label="Identificador">
                <span className="font-mono text-[11px]">{truncarGuid(detalle.id)}</span>
              </DatoResumenBeca>
            </div>
          </div>
        )}
      </Modal>
    </>
  );
}
