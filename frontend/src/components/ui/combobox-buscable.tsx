"use client";

import { referenciaVisible, textoVisible } from "@/lib/presentacion";
import {
  useCallback,
  useEffect,
  useId,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent as ReactKeyboardEvent,
} from "react";
import { createPortal } from "react-dom";
import { Check, ChevronDown, Loader2, Search, X } from "lucide-react";

export interface OpcionCombobox<T = unknown> {
  valor: string;
  etiqueta: string;
  detalle?: string;
  textoBusqueda?: string;
  deshabilitado?: boolean;
  meta?: T;
}

function etiquetaOpcion(opcion: OpcionCombobox): string {
  return textoVisible(opcion.etiqueta) || referenciaVisible(opcion.valor, "Opción");
}

export interface ComboboxBuscableProps<T = unknown> {
  id?: string;
  opciones: readonly OpcionCombobox<T>[];
  valor: string;
  onSeleccionar: (valor: string, opcion: OpcionCombobox<T> | null) => void;
  etiquetaSeleccionada?: string;
  textoLibre?: boolean;
  texto?: string;
  onTextoCambiar?: (texto: string) => void;
  onBuscar?: (termino: string) => void;
  filtrarEnCliente?: boolean;
  placeholder?: string;
  ariaLabel?: string;
  cargando?: boolean;
  textoCargando?: string;
  textoSinResultados?: string;
  deshabilitado?: boolean;
  mostrarBotonLimpiar?: boolean;
  tamano?: "sm" | "md";
  className?: string;
  inputClassName?: string;
}

interface PosicionPortal {
  top: number;
  left: number;
  width: number;
  maxHeight: number;
}

function normalizarTexto(texto: string): string {
  return texto
    .normalize("NFD")
    .replace(/[\u0300-\u036f]/g, "")
    .toLowerCase()
    .trim();
}

export function ComboboxBuscable<T = unknown>({
  id,
  opciones,
  valor,
  onSeleccionar,
  etiquetaSeleccionada,
  textoLibre = false,
  texto,
  onTextoCambiar,
  onBuscar,
  filtrarEnCliente,
  placeholder = "Buscar o seleccionar...",
  ariaLabel,
  cargando = false,
  textoCargando = "Buscando…",
  textoSinResultados = "Sin coincidencias",
  deshabilitado = false,
  mostrarBotonLimpiar = true,
  tamano = "md",
  className = "",
  inputClassName = "",
}: ComboboxBuscableProps<T>) {
  const idGenerado = useId();
  const inputId = id ?? `combobox-${idGenerado}`;
  const listboxId = `${inputId}-listbox`;

  const contenedorRef = useRef<HTMLDivElement | null>(null);
  const inputRef = useRef<HTMLInputElement | null>(null);
  const listaPortalRef = useRef<HTMLUListElement | null>(null);

  const opcionActual = useMemo(
    () => opciones.find((op) => op.valor === valor) ?? null,
    [opciones, valor],
  );
  const etiquetaActual = opcionActual ? etiquetaOpcion(opcionActual) : textoVisible(etiquetaSeleccionada);

  const [abierto, setAbierto] = useState(false);
  const [textoInterno, setTextoInterno] = useState(texto ?? etiquetaActual);
  const [haEscrito, setHaEscrito] = useState(false);
  const [indiceActivo, setIndiceActivo] = useState(-1);
  const [posicion, setPosicion] = useState<PosicionPortal | null>(null);

  const esTextoControlado = texto !== undefined;
  const textoMostrado = esTextoControlado ? texto : textoInterno;

  const etiquetaPreviaRef = useRef(etiquetaActual);
  const valorPrevioRef = useRef(valor);

  useEffect(() => {
    const cambioExterno =
      etiquetaPreviaRef.current !== etiquetaActual || valorPrevioRef.current !== valor;
    etiquetaPreviaRef.current = etiquetaActual;
    valorPrevioRef.current = valor;

    if (!cambioExterno || esTextoControlado || textoLibre) {
      return;
    }
    setTextoInterno(etiquetaActual);
  }, [esTextoControlado, textoLibre, etiquetaActual, valor]);

  const debeFiltrarEnCliente = filtrarEnCliente ?? !onBuscar;

  const opcionesVisibles = useMemo(() => {
    if (!debeFiltrarEnCliente) {
      return opciones;
    }

    const termino = textoLibre || haEscrito ? normalizarTexto(textoMostrado) : "";
    if (!termino) {
      return opciones;
    }

    return opciones.filter((opcion) => {
      const partes = [etiquetaOpcion(opcion), textoVisible(opcion.detalle), opcion.textoBusqueda ?? ""];
      return partes.some((parte) => normalizarTexto(parte).includes(termino));
    });
  }, [debeFiltrarEnCliente, opciones, textoLibre, haEscrito, textoMostrado]);

  const primerIndiceHabilitado = useMemo(
    () => opcionesVisibles.findIndex((op) => !op.deshabilitado),
    [opcionesVisibles],
  );

  const actualizarPosicion = useCallback(() => {
    const contenedor = contenedorRef.current;
    if (!contenedor || typeof window === "undefined") {
      return;
    }

    const rect = contenedor.getBoundingClientRect();
    const espacioAbajo = window.innerHeight - rect.bottom - 12;
    const espacioArriba = rect.top - 12;
    const alturaPreferida = 256;
    const abrirArriba = espacioAbajo < 170 && espacioArriba > espacioAbajo;
    const maxHeight = Math.max(
      120,
      Math.min(alturaPreferida, abrirArriba ? espacioArriba : espacioAbajo),
    );
    const top = abrirArriba ? Math.max(8, rect.top - maxHeight - 4) : rect.bottom + 4;

    setPosicion({
      top,
      left: rect.left,
      width: rect.width,
      maxHeight,
    });
  }, []);

  useEffect(() => {
    if (!abierto) {
      return;
    }

    actualizarPosicion();

    const onScrollOResize = () => actualizarPosicion();
    window.addEventListener("resize", onScrollOResize);
    window.addEventListener("scroll", onScrollOResize, true);

    return () => {
      window.removeEventListener("resize", onScrollOResize);
      window.removeEventListener("scroll", onScrollOResize, true);
    };
  }, [abierto, actualizarPosicion, opcionesVisibles.length, cargando]);

  useEffect(() => {
    if (!abierto) {
      return;
    }

    const manejarClicFuera = (event: MouseEvent) => {
      const target = event.target as Node | null;
      if (!target) {
        return;
      }
      if (contenedorRef.current?.contains(target) || listaPortalRef.current?.contains(target)) {
        return;
      }
      setAbierto(false);
      setHaEscrito(false);
      setIndiceActivo(-1);
      if (!textoLibre && !esTextoControlado) {
        setTextoInterno(etiquetaActual);
      }
    };

    document.addEventListener("mousedown", manejarClicFuera);
    return () => document.removeEventListener("mousedown", manejarClicFuera);
  }, [abierto, textoLibre, esTextoControlado, etiquetaActual]);

  // Captura Escape antes que los listeners en fase de burbujeo de Modal/Drawer
  useEffect(() => {
    if (!abierto) {
      return;
    }

    const manejarEscapeCaptura = (event: KeyboardEvent) => {
      if (event.key !== "Escape") {
        return;
      }
      event.preventDefault();
      event.stopPropagation();
      event.stopImmediatePropagation();
      setAbierto(false);
      setIndiceActivo(-1);
      inputRef.current?.focus();
    };

    document.addEventListener("keydown", manejarEscapeCaptura, true);
    return () => document.removeEventListener("keydown", manejarEscapeCaptura, true);
  }, [abierto]);

  useEffect(() => {
    if (!abierto) {
      return;
    }

    if (opcionesVisibles.length === 0) {
      setIndiceActivo(-1);
      return;
    }

    setIndiceActivo((prev) => {
      if (prev >= 0 && prev < opcionesVisibles.length && !opcionesVisibles[prev]?.deshabilitado) {
        return prev;
      }
      return primerIndiceHabilitado;
    });
  }, [abierto, opcionesVisibles, primerIndiceHabilitado]);

  useEffect(() => {
    if (!abierto || indiceActivo < 0 || !listaPortalRef.current) {
      return;
    }
    const nodo = listaPortalRef.current.querySelector<HTMLElement>(
      `[data-combobox-index="${indiceActivo}"]`,
    );
    nodo?.scrollIntoView({ block: "nearest" });
  }, [abierto, indiceActivo]);

  const actualizarTexto = useCallback(
    (nuevoTexto: string) => {
      if (!esTextoControlado) {
        setTextoInterno(nuevoTexto);
      }
      onTextoCambiar?.(nuevoTexto);
    },
    [esTextoControlado, onTextoCambiar],
  );

  const seleccionarOpcion = useCallback(
    (opcion: OpcionCombobox<T>) => {
      if (opcion.deshabilitado) {
        return;
      }
      actualizarTexto(etiquetaOpcion(opcion));
      setAbierto(false);
      setHaEscrito(false);
      setIndiceActivo(-1);
      onSeleccionar(opcion.valor, opcion);
    },
    [actualizarTexto, onSeleccionar],
  );

  const limpiarCampo = useCallback(() => {
    actualizarTexto("");
    setHaEscrito(true);
    setIndiceActivo(-1);
    onSeleccionar("", null);
    onBuscar?.("");
    setAbierto(true);
    inputRef.current?.focus();
  }, [actualizarTexto, onSeleccionar, onBuscar]);

  const moverIndice = useCallback(
    (direccion: 1 | -1) => {
      if (opcionesVisibles.length === 0) {
        setIndiceActivo(-1);
        return;
      }

      setIndiceActivo((actual) => {
        const total = opcionesVisibles.length;
        let siguiente = actual < 0 ? (direccion === 1 ? 0 : total - 1) : actual;
        for (let intentos = 0; intentos < total; intentos += 1) {
          siguiente = (siguiente + (intentos === 0 && actual < 0 ? 0 : direccion) + total) % total;
          if (!opcionesVisibles[siguiente]?.deshabilitado) {
            return siguiente;
          }
        }
        return -1;
      });
    },
    [opcionesVisibles],
  );

  function manejarTecla(event: ReactKeyboardEvent<HTMLInputElement>) {
    if (deshabilitado) {
      return;
    }

    if (event.key === "ArrowDown") {
      event.preventDefault();
      if (!abierto) {
        setAbierto(true);
        onBuscar?.(haEscrito || textoLibre ? textoMostrado : "");
        setIndiceActivo(primerIndiceHabilitado);
      } else {
        moverIndice(1);
      }
      return;
    }

    if (event.key === "ArrowUp") {
      event.preventDefault();
      if (!abierto) {
        setAbierto(true);
        onBuscar?.(haEscrito || textoLibre ? textoMostrado : "");
        setIndiceActivo(opcionesVisibles.length - 1);
      } else {
        moverIndice(-1);
      }
      return;
    }

    if (event.key === "Enter") {
      if (!abierto) {
        return;
      }

      const opcionActiva = indiceActivo >= 0 ? opcionesVisibles[indiceActivo] : undefined;
      if (opcionActiva && !opcionActiva.deshabilitado) {
        event.preventDefault();
        seleccionarOpcion(opcionActiva);
        return;
      }

      if (textoLibre) {
        setAbierto(false);
        setIndiceActivo(-1);
        return;
      }

      event.preventDefault();
      return;
    }

    if (event.key === "Escape" && abierto) {
      event.preventDefault();
      event.stopPropagation();
      setAbierto(false);
      setIndiceActivo(-1);
      return;
    }

    if (event.key === "Tab" && abierto) {
      setAbierto(false);
      setHaEscrito(false);
      setIndiceActivo(-1);
      if (!textoLibre && !esTextoControlado) {
        setTextoInterno(etiquetaActual);
      }
    }
  }

  const hayContenidoParaLimpiar =
    mostrarBotonLimpiar && !deshabilitado && (valor.trim().length > 0 || textoMostrado.length > 0);

  const opcionActivaId =
    abierto && indiceActivo >= 0 && opcionesVisibles[indiceActivo]
      ? `${listboxId}-opt-${indiceActivo}`
      : undefined;

  const clasesTamano = tamano === "sm" ? "py-1.5 text-xs" : "py-2 text-sm";

  const portalLista =
    abierto && posicion && typeof document !== "undefined"
      ? createPortal(
          <ul
            ref={listaPortalRef}
            id={listboxId}
            role="listbox"
            aria-label={ariaLabel ?? placeholder}
            style={{
              position: "fixed",
              top: `${posicion.top}px`,
              left: `${posicion.left}px`,
              width: `${posicion.width}px`,
              maxHeight: `${posicion.maxHeight}px`,
            }}
            className="z-[70] overflow-y-auto rounded-xl border border-[#E2E8F0] bg-white p-1.5 shadow-xl"
          >
            {cargando ? (
              <li
                role="presentation"
                className="flex items-center gap-2 px-3 py-2.5 text-xs text-[#64748B]"
              >
                <Loader2 className="h-3.5 w-3.5 animate-spin text-[#F97316]" />
                <span>{textoCargando}</span>
              </li>
            ) : opcionesVisibles.length === 0 ? (
              <li role="presentation" className="px-3 py-2.5 text-xs text-[#64748B]">
                {textoSinResultados}
              </li>
            ) : (
              opcionesVisibles.map((opcion, indice) => {
                const esActiva = indice === indiceActivo;
                const esSeleccionada = valor !== "" && opcion.valor === valor;

                return (
                  <li
                    key={opcion.valor}
                    id={`${listboxId}-opt-${indice}`}
                    data-combobox-index={indice}
                    role="option"
                    aria-selected={esSeleccionada}
                    aria-disabled={opcion.deshabilitado || undefined}
                    onMouseEnter={() => {
                      if (!opcion.deshabilitado) {
                        setIndiceActivo(indice);
                      }
                    }}
                    onMouseDown={(event) => {
                      event.preventDefault();
                      seleccionarOpcion(opcion);
                    }}
                    className={`flex cursor-pointer items-start justify-between gap-2 rounded-lg px-3 py-2 text-left transition-colors ${
                      opcion.deshabilitado
                        ? "cursor-not-allowed opacity-50"
                        : esActiva
                          ? "bg-[#FFF7ED] text-[#9A3412]"
                          : esSeleccionada
                            ? "bg-[#F8FAFC] text-[#0F172A]"
                            : "text-[#0F172A] hover:bg-[#F8FAFC]"
                    }`}
                  >
                    <div className="min-w-0 flex-1">
                      <p className="truncate text-xs font-semibold">{etiquetaOpcion(opcion)}</p>
                      {textoVisible(opcion.detalle) && (
                        <p className="mt-0.5 truncate text-[11px] text-[#64748B]">
                          {textoVisible(opcion.detalle)}
                        </p>
                      )}
                    </div>
                    {esSeleccionada && (
                      <Check className="mt-0.5 h-3.5 w-3.5 shrink-0 text-[#EA580C]" />
                    )}
                  </li>
                );
              })
            )}
          </ul>,
          document.body,
        )
      : null;

  return (
    <div ref={contenedorRef} className={`relative ${className}`}>
      <Search
        aria-hidden="true"
        className="pointer-events-none absolute top-1/2 left-3 h-4 w-4 -translate-y-1/2 text-[#94A3B8]"
      />
      <input
        ref={inputRef}
        id={inputId}
        type="text"
        role="combobox"
        aria-autocomplete="list"
        aria-expanded={abierto}
        aria-controls={listboxId}
        aria-activedescendant={opcionActivaId}
        aria-label={ariaLabel}
        autoComplete="off"
        disabled={deshabilitado}
        value={haEscrito || textoLibre ? textoMostrado : textoVisible(textoMostrado, etiquetaActual)}
        placeholder={placeholder}
        onFocus={() => {
          if (deshabilitado) return;
          setAbierto(true);
          setHaEscrito(false);
          onBuscar?.(textoLibre ? textoMostrado : "");
        }}
        onChange={(event) => {
          const nuevo = event.target.value;
          actualizarTexto(nuevo);
          setHaEscrito(true);
          setAbierto(true);
          if (!textoLibre && valor && nuevo.trim() === "") {
            onSeleccionar("", null);
          }
          onBuscar?.(nuevo);
        }}
        onKeyDown={manejarTecla}
        className={`w-full rounded-lg border border-[#E2E8F0] bg-white pr-14 pl-9 text-[#0F172A] placeholder:text-[#94A3B8] transition-colors focus:border-[#F97316] focus:outline-none disabled:cursor-not-allowed disabled:bg-[#F8FAFC] disabled:opacity-60 ${clasesTamano} ${inputClassName}`}
      />

      <div className="absolute top-1/2 right-2 flex -translate-y-1/2 items-center gap-0.5">
        {hayContenidoParaLimpiar && (
          <button
            type="button"
            tabIndex={-1}
            onMouseDown={(event) => event.preventDefault()}
            onClick={limpiarCampo}
            aria-label="Limpiar selección"
            className="rounded p-1 text-[#94A3B8] transition-colors hover:bg-[#F1F5F9] hover:text-[#475569]"
          >
            <X className="h-3.5 w-3.5" />
          </button>
        )}
        <button
          type="button"
          tabIndex={-1}
          disabled={deshabilitado}
          onMouseDown={(event) => event.preventDefault()}
          onClick={() => {
            if (deshabilitado) return;
            const proximo = !abierto;
            setAbierto(proximo);
            if (proximo) {
              setHaEscrito(false);
              onBuscar?.(textoLibre ? textoMostrado : "");
              inputRef.current?.focus();
            }
          }}
          aria-label={abierto ? "Cerrar opciones" : "Mostrar opciones"}
          className="rounded p-1 text-[#94A3B8] transition-colors hover:text-[#475569] disabled:opacity-50"
        >
          <ChevronDown
            className={`h-3.5 w-3.5 transition-transform ${abierto ? "rotate-180" : ""}`}
          />
        </button>
      </div>

      {portalLista}
    </div>
  );
}
