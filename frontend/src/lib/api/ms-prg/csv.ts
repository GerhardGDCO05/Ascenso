import { contieneIdentificadorInterno, textoVisible } from "@/lib/presentacion";

function escaparCeldaCsv(valor: unknown): string {
  if (valor === null || valor === undefined) {
    return "";
  }

  const valorOriginal = String(valor);
  const texto = contieneIdentificadorInterno(valorOriginal) ? textoVisible(valorOriginal, "Registro") : valorOriginal;
  const necesitaComillas = /[",\t\n\r;]/.test(texto);
  const escapado = texto.replace(/"/g, '""');
  return necesitaComillas ? `"${escapado}"` : escapado;
}

function codificarUtf16LeConBom(texto: string): Uint8Array<ArrayBuffer> {
  const buffer = new ArrayBuffer(2 + texto.length * 2);
  const bytes = new Uint8Array(buffer);
  bytes[0] = 0xff;
  bytes[1] = 0xfe;

  for (let i = 0; i < texto.length; i += 1) {
    const codigo = texto.charCodeAt(i);
    const offset = 2 + i * 2;
    bytes[offset] = codigo & 0xff;
    bytes[offset + 1] = (codigo >> 8) & 0xff;
  }

  return bytes;
}

export function generarCsv(
  encabezados: readonly string[],
  filas: ReadonlyArray<ReadonlyArray<unknown>>,
  delimitador = "\t",
): string {
  const lineaEncabezados = encabezados.map(escaparCeldaCsv).join(delimitador);
  const lineasDatos = filas.map((fila) => fila.map(escaparCeldaCsv).join(delimitador));
  return [lineaEncabezados, ...lineasDatos].join("\r\n");
}

export function descargarCsv(
  nombreArchivo: string,
  encabezados: readonly string[],
  filas: ReadonlyArray<ReadonlyArray<unknown>>,
  delimitador = "\t",
): void {
  const contenido = generarCsv(encabezados, filas, delimitador);
  const bytes = codificarUtf16LeConBom(contenido);
  const blob = new Blob([bytes], { type: "text/csv;charset=utf-16le;" });
  const url = URL.createObjectURL(blob);
  const enlace = document.createElement("a");
  enlace.href = url;
  const nombre = contieneIdentificadorInterno(nombreArchivo) ? "exportacion" : nombreArchivo;
  enlace.download = nombre.endsWith(".csv") ? nombre : `${nombre}.csv`;
  document.body.appendChild(enlace);
  enlace.click();
  document.body.removeChild(enlace);
  URL.revokeObjectURL(url);
}
