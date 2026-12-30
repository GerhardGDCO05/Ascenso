// Ejecutar con Node 22.15+ desde frontend: node --test tests/rf25/permanencia.test.mjs
import assert from "node:assert/strict";
import { createHash } from "node:crypto";
import { existsSync, readFileSync } from "node:fs";
import { registerHooks } from "node:module";
import test from "node:test";
import { createElement } from "react";
import { renderToStaticMarkup } from "react-dom/server";
import ts from "typescript";

// Node no reconoce el alias de Next ni TSX. Compilar solo los módulos del portal en esta prueba.
const src = new URL("../../src/", import.meta.url);
const hooks = registerHooks({
  resolve(specifier, context, next) {
    if (!specifier.startsWith("@/")) return next(specifier, context);
    const base = specifier.slice(2);
    const url = new URL(base + (existsSync(new URL(base + ".ts", src)) ? ".ts" : ".tsx"), src);
    return { shortCircuit: true, url: url.href };
  },
  load(url, context, next) {
    if (!url.startsWith(src.href)) return next(url, context);
    const { outputText } = ts.transpileModule(readFileSync(new URL(url), "utf8"), {
      fileName: url,
      compilerOptions: { jsx: ts.JsxEmit.ReactJSX, module: ts.ModuleKind.ESNext, target: ts.ScriptTarget.ES2022 },
    });
    return { shortCircuit: true, format: "module", source: outputText };
  },
});

const { PermanenciaBecario } = await import("@/components/becas/evaluacion-permanencia");
const { consultarReportesAcademicos, registrarReporteAcademico, aplicarConsecuenciaPermanencia } =
  await import("@/lib/api/ms-becas/reportes-academicos.service");
const { puedeEntregarReporte } = await import("@/lib/api/ms-becas/catalogo");
hooks.deregister();

test("Solo el becario activo o en pausa puede presentar el reporte desde el portal", () => {
  const pausa = { estado: "SUSPENDIDA", suspensionVigente: { tipoSuspension: "PAUSA_APLAZAMIENTO" } };
  assert.equal(puedeEntregarReporte({ estado: "ACTIVA" }, true), true);
  assert.equal(puedeEntregarReporte(pausa, true), true);
  assert.equal(puedeEntregarReporte(pausa, false), false);
  assert.equal(puedeEntregarReporte({ estado: "SUSPENDIDA" }, true), false);
  assert.equal(puedeEntregarReporte({ ...pausa, estado: "REVOCADA" }, true), false);
  assert.equal(puedeEntregarReporte({ ...pausa, suspensionVigente: { tipoSuspension: "MANUAL" } }, true), false);
  assert.equal(puedeEntregarReporte({ ...pausa, suspensionVigente: { tipoSuspension: "INCUMPLIMIENTO_ACADEMICO" } }, true), false);
});

const evaluacion = {
  detalleCondiciones: [
    { condicion: "PROMEDIO_MINIMO", valorRequerido: "15", valorObtenido: "14", cumple: false },
  ],
  cumpleCondiciones: false,
  estadoConfirmacion: "PENDIENTE_CONFIRMACION",
  consecuenciaRecomendada: "REVOCACION",
  consecuenciaAplicada: null,
  motivoDecision: "Comentario interno",
  siguientePasoBecario: null,
};
const render = (datos) => renderToStaticMarkup(createElement(PermanenciaBecario, { evaluacion: datos }));

test("La evaluación pendiente muestra la comparación sin dar por aplicada la recomendación", () => {
  assert.match(render(null), /Pendiente de evaluación/);
  const vista = render(evaluacion);
  for (const dato of ["Promedio mínimo", "15", "14", "No cumple", "Espera la decisión"]) {
    assert.ok(vista.includes(dato));
  }
  assert.doesNotMatch(vista, /Revocación|Comentario interno/);
});

test("Rechazo, aprobación y cumplimiento se distinguen de la aplicación efectiva", () => {
  const datos = { ...evaluacion, siguientePasoBecario: "Pide una reunión." };
  const rechazo = render({ ...datos, estadoConfirmacion: "RECHAZADA" });
  assert.match(rechazo, /rechazó la evaluación/);
  assert.match(rechazo, /Pide una reunión/);
  assert.doesNotMatch(rechazo, /Revocación/);
  const confirmada = { ...datos, estadoConfirmacion: "CONFIRMADA" };
  assert.match(render(confirmada), /pendiente de aplicación/);
  assert.match(render({ ...confirmada, cumpleCondiciones: true, consecuenciaRecomendada: null,
    detalleCondiciones: [{ ...datos.detalleCondiciones[0], valorObtenido: "17", cumple: true }],
  }), /Cumples las condiciones/);
});

test("Las tres medidas aplicadas llegan por el proxy con el siguiente paso del becario", async (t) => {
  const medidas = ["Llamado de atención", "Suspensión", "Revocación"];
  t.mock.method(globalThis, "fetch", (url) => {
    assert.match(url, /^\/api\/proxy\/becas\/api\/v1\/becas\/reportes-academicos\?.*becaId=propia/);
    return Response.json({ items: medidas.map((_, i) => ({ evaluacion: {
      ...evaluacion, estadoConfirmacion: 2, consecuenciaAplicada: i + 1,
      siguientePasoBecario: "Contacta a la coordinación.",
    } })) });
  });
  const { items } = await consultarReportesAcademicos({ becaId: "propia" });
  assert.equal(items.length, 3);
  items.forEach((item, i) => {
    const vista = render(item.evaluacion);
    assert.ok(vista.includes(medidas[i]));
    assert.match(vista, /Contacta a la coordinación/);
    assert.doesNotMatch(vista, /Comentario interno|pendiente de aplicación/);
  });
});

test("Las horas positivas requieren soporte propio y su huella corresponde al PDF enviado", async (t) => {
  const notas = new File(["%PDF-notas"], "notas.pdf", { type: "application/pdf" });
  const horas = new File(["%PDF-horas"], "horas.pdf", { type: "application/pdf" });
  const peticion = t.mock.method(globalThis, "fetch", () => Response.json({}));
  const datos = { archivo: notas, horasServicioCumplidas: 8, estadoMatricula: "MATRICULADO" };
  await assert.rejects(registrarReporteAcademico("propia", datos), /comprobante/);
  await assert.rejects(registrarReporteAcademico("propia", {
    ...datos, archivoServicio: new File(["texto"], "horas.pdf"),
  }), /PDF/);
  assert.equal(peticion.mock.callCount(), 0);
  await registrarReporteAcademico("propia", { ...datos, archivoServicio: horas });
  const form = peticion.mock.calls[0].arguments[1].body;
  assert.equal(await form.get("archivoServicio").text(), "%PDF-horas");
  assert.equal(form.get("hashComprobanteServicioSha256"), createHash("sha256").update("%PDF-horas").digest("hex").toUpperCase());
  await registrarReporteAcademico("propia", { ...datos, horasServicioCumplidas: 0 });
  assert.equal(peticion.mock.calls[1].arguments[1].body.has("archivoServicio"), false);
});

test("Al conciliar una revocación se conserva la autorización sin reenviar el código", async (t) => {
  const peticion = t.mock.method(globalThis, "fetch", () => Response.json(evaluacion));
  await aplicarConsecuenciaPermanencia("propia", "reporte", { codigoOtp: null }, { autorizacionOtpId: "previa" });
  const [url, options] = peticion.mock.calls[0].arguments;
  assert.equal(url, "/api/proxy/becas/api/v1/becas/propia/reportes-academicos/reporte/consecuencia");
  assert.equal(options.headers.get("X-Autorizacion-OTP-Id"), "previa");
  assert.ok(options.headers.get("Idempotency-Key"));
  assert.deepEqual(JSON.parse(options.body), { codigoOtp: null });
});
