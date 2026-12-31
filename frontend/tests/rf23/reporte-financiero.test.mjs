import assert from "node:assert/strict";
import { registerHooks } from "node:module";
import test from "node:test";

const hooks = registerHooks({
  resolve(nombre, contexto, siguiente) {
    if (!nombre.startsWith("@/")) return siguiente(nombre, contexto);
    const url = new URL("../../src/" + nombre.slice(2) + ".ts", import.meta.url);
    return { shortCircuit: true, url: url.href };
  },
});
const { obtenerReporteFinanciero, exportarReporteFinanciero } =
  await import("@/lib/api/ms-aud/reporte-financiero.service");
hooks.deregister();

const ruta = "/api/proxy/aud/api/v1/reportes/programas/programa%2Fprueba/financiero";
const tipoExcel = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";

test("RF-23 usa el proxy sin caché y conserva el corte sin recalcular liberaciones", async (t) => {
  const datos = { corte: { comprometido: 50, presupuestoDisponible: 30 }, liberadoRevocadas: 10 };
  t.mock.method(globalThis, "fetch", async (url, opciones) => {
    assert.equal(url, ruta);
    assert.equal(opciones.cache, "no-store");
    return Response.json(datos);
  });
  assert.deepEqual(await obtenerReporteFinanciero("programa/prueba", new AbortController().signal), datos);
});

test("RF-23 solicita la exportación binaria del mismo programa y conserva sus bytes", async (t) => {
  const bytes = new Uint8Array([80, 75, 3, 4, 0, 255]);
  t.mock.method(globalThis, "fetch", async (url, opciones) => {
    assert.equal(url, ruta + "/exportacion");
    assert.equal(opciones.headers.Accept, tipoExcel);
    return new Response(bytes, { headers: { "Content-Type": tipoExcel } });
  });
  const archivo = await exportarReporteFinanciero("programa/prueba", new AbortController().signal);
  assert.deepEqual(new Uint8Array(await archivo.arrayBuffer()), bytes);
});

test("RF-23 distingue 401, 403 y 404 y nunca descarga un error como Excel", async (t) => {
  for (const status of [401, 403, 404]) {
    const simulado = t.mock.method(globalThis, "fetch", async () => Response.json({ status }, { status }));
    for (const operacion of [obtenerReporteFinanciero, exportarReporteFinanciero]) {
      await assert.rejects(operacion("programa", new AbortController().signal), { status });
    }
    simulado.mock.restore();
  }
  t.mock.method(globalThis, "fetch", async () => new Response("<html>Acceso</html>"));
  await assert.rejects(exportarReporteFinanciero("programa", new AbortController().signal), /Excel/);
});
