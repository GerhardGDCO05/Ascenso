export const HEADERS_RESPUESTA_PERMITIDOS = [
  "content-type",
  "etag",
  "content-disposition",
  "x-codigo-verificacion",
  "x-hash-sha256",
  "x-neto-desembolsado",
] as const;

export function copiarHeadersRespuesta(upstreamHeaders: Headers): Headers {
  const responseHeaders = new Headers();
  // Conservar la prohibición de almacenar datos privados sin habilitar caché pública.
  if (upstreamHeaders.get("cache-control")?.split(",").some(
    (directiva) => directiva.trim().toLowerCase() === "no-store",
  )) {
    responseHeaders.set("cache-control", "no-store");
  }

  for (const header of HEADERS_RESPUESTA_PERMITIDOS) {
    const valor = upstreamHeaders.get(header);
    if (valor) {
      responseHeaders.set(header, valor);
    }
  }

  return responseHeaders;
}
