function escaparCeldaCsv(valor: unknown): string {
  if (valor === null || valor === undefined) {
    return "";
  }

  const texto = String(valor);
  const necesitaComillas = /[",\n\r;]/.test(texto);
  const escapado = texto.replace(/"/g, '""');
  return necesitaComillas ? `"${escapado}"` : escapado;
}

export function generarCsv(
  encabezados: readonly string[],
  filas: ReadonlyArray<ReadonlyArray<unknown>>,
): string {
  const lineaEncabezados = encabezados.map(escaparCeldaCsv).join(",");
  const lineasDatos = filas.map((fila) => fila.map(escaparCeldaCsv).join(","));
  return `\uFEFF${[lineaEncabezados, ...lineasDatos].join("\r\n")}`;
}

export function descargarCsv(
  nombreArchivo: string,
  encabezados: readonly string[],
  filas: ReadonlyArray<ReadonlyArray<unknown>>,
): void {
  const contenido = generarCsv(encabezados, filas);
  const blob = new Blob([contenido], { type: "text/csv;charset=utf-8;" });
  const url = URL.createObjectURL(blob);
  const enlace = document.createElement("a");
  enlace.href = url;
  enlace.download = nombreArchivo.endsWith(".csv") ? nombreArchivo : `${nombreArchivo}.csv`;
  document.body.appendChild(enlace);
  enlace.click();
  document.body.removeChild(enlace);
  URL.revokeObjectURL(url);
}
