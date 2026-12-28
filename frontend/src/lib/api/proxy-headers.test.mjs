import assert from "node:assert/strict";
import test from "node:test";
import {
  HEADERS_RESPUESTA_PERMITIDOS,
  copiarHeadersRespuesta,
} from "./proxy-headers.ts";

test("el detalle de una suspensión conserva no-store sin habilitar caché pública", () => {
  const privado = copiarHeadersRespuesta(new Headers({ "cache-control": "private, no-store" }));
  assert.equal(privado.get("cache-control"), "no-store");
  const publico = copiarHeadersRespuesta(new Headers({ "cache-control": "public, max-age=900" }));
  assert.equal(publico.has("cache-control"), false);
});

test("copiarHeadersRespuesta reenvía content-type, etag y los 4 headers de ms-aud", () => {
  const upstream = new Headers({
    "content-type": "application/pdf",
    etag: '"abc123"',
    "content-disposition": 'attachment; filename="reporte-auditoria.pdf"',
    "x-codigo-verificacion": "VER-2026-001",
    "x-hash-sha256": "e3b0c44298fc1c149afbf4c8996fb924",
    "x-neto-desembolsado": "12500.50",
    "x-powered-by": "ASP.NET",
    "set-cookie": "session=secreto",
  });

  const resultado = copiarHeadersRespuesta(upstream);

  for (const header of HEADERS_RESPUESTA_PERMITIDOS) {
    assert.equal(resultado.get(header), upstream.get(header));
  }

  assert.equal(resultado.get("x-powered-by"), null);
  assert.equal(resultado.get("set-cookie"), null);
});

test("copiarHeadersRespuesta omite headers opcionales ausentes sin valores vacíos", () => {
  const upstream = new Headers({
    "content-type": "application/json",
  });

  const resultado = copiarHeadersRespuesta(upstream);

  assert.equal(resultado.get("content-type"), "application/json");
  assert.equal(resultado.get("etag"), null);
  assert.equal(resultado.get("content-disposition"), null);
  assert.equal(resultado.get("x-codigo-verificacion"), null);
  assert.equal(resultado.get("x-hash-sha256"), null);
  assert.equal(resultado.get("x-neto-desembolsado"), null);
});
