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

  for (const header of HEADERS_RESPUESTA_PERMITIDOS) {
    const valor = upstreamHeaders.get(header);
    if (valor) {
      responseHeaders.set(header, valor);
    }
  }

  return responseHeaders;
}
