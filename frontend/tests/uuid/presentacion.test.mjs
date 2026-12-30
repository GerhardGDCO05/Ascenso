import assert from "node:assert/strict";
import { existsSync, readFileSync, readdirSync } from "node:fs";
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

const { referenciaVisible, textoVisible } = await import("@/lib/presentacion");
const { compactarRuta, idDeRuta, leerReferencia, referenciaRuta } = await import("@/lib/referencia-ruta");
const { ApiProblemError, humanizarErrorServidor } = await import("@/lib/api/problem-details");
const { generarCsv } = await import("@/lib/api/ms-prg/csv");
const { ProblemAlert } = await import("@/components/ui/problem-alert");
const { ComboboxBuscable } = await import("@/components/ui/combobox-buscable");
const { construirRutaExpediente } = await import("@/components/consultas/consultas-formatters");
const { limpiarMensajeNotificacion, resolverDestinoNotificacion } =
  await import("@/components/notificaciones/notificaciones-utils");
const { construirUrlIndicadores } = await import("@/components/indicadores/indicadores-utils");
const { Modal } = await import("@/components/ui/modal");
const { Drawer } = await import("@/components/ui/drawer");
const { CampoReferencia } = await import("@/components/ui/campo-referencia");
hooks.deregister();

const id = "01a2c3c1-5013-780a-905e-e809dba2aaaa";
const otro = "ffffffff-ffff-ffff-ffff-ffffffffffff";
const codigo = "BECA-01a2c3c15013780";
const folio = "POST-2026-3E4029F2";
const base = "https://portal.example";

test("reemplaza identificadores técnicos completos, compactos, abreviados y heredados", () => {
  for (const valor of [id, id.toUpperCase(), id.replaceAll("-", ""), codigo, "B0123456789abcdef012",
    "PAU-" + id.replaceAll("-", ""), "01a2c3c1…aaaa", "01a2c3c1...aaaa"]) {
    assert.equal(textoVisible(valor, "Beca"), "Beca");
    assert.equal(textoVisible("Revisa " + valor + "."), "Revisa el registro seleccionado.");
  }
  for (const valor of [folio, "Beca de mérito", "BECA-2026-102", "2027-1", "f".repeat(64)]) {
    assert.equal(textoVisible(valor), valor);
  }
});

test("el selector distingue opciones sin nombre y no cambia el valor de la opción", () => {
  const opcion = Object.freeze({ valor: id, etiqueta: id, detalle: codigo });
  const html = renderToStaticMarkup(createElement(ComboboxBuscable, {
    opciones: [opcion], valor: id, onSeleccionar() {},
  }));
  assert.ok(html.includes(referenciaVisible(id, "Opción")));
  assert.ok(!html.includes(id));
  assert.equal(opcion.valor, id);
  assert.equal(referenciaVisible(id.toUpperCase(), "Opción"), referenciaVisible(id, "Opción"));
  assert.notEqual(referenciaVisible(otro, "Opción"), referenciaVisible(id, "Opción"));
});

test("los errores protegen título, tooltip, detalle y campos sin alterar la respuesta original", () => {
  const error = new ApiProblemError({ status: 409, title: "Error " + id, detail: "Revisa " + id,
    codigo, errors: { [id]: ["No disponible " + codigo, id] } });
  for (const ocultarMetadatosTecnicos of [true, false]) {
    const html = renderToStaticMarkup(createElement(ProblemAlert, { error, ocultarMetadatosTecnicos }));
    assert.ok(!html.includes(id) && !html.includes(codigo));
    assert.ok(html.includes("Revisa"));
  }
  assert.equal(humanizarErrorServidor(error, new Map([[id, "Beca de mérito"]])).detail, "Revisa Beca de mérito");
  assert.equal(error.detail, "Revisa " + id);
  assert.equal(error.codigo, codigo);
});

test("las notificaciones y el CSV conservan folios, montos y fechas", () => {
  const mensaje = limpiarMensajeNotificacion("Renovación de " + codigo + " para " + folio);
  assert.ok(mensaje.includes(folio) && !mensaje.includes(codigo));
  const csv = generarCsv(["Código", "Monto", "Periodo", "Detalle"], [[folio, 1500, "2026-1", id]]);
  assert.ok(csv.includes([folio, "1500", "2026-1"].join("\t")) && !csv.includes(id));
});

test("las rutas conservan cada UUID al recargar, incluidos los bytes finales y los ceros iniciales", () => {
  for (const valor of [id, otro, "00000000-0000-0000-0000-000000000000", ...Array.from({ length: 50 }, () => crypto.randomUUID())]) {
    const ruta = referenciaRuta(valor);
    assert.match(ruta, /^r-[\w-]{22}$/);
    assert.equal(idDeRuta(ruta), valor);
    assert.equal(idDeRuta(valor), valor);
    assert.equal(referenciaRuta(ruta), ruta);
  }
  for (const valor of [null, undefined, "", folio, "r-incompleta", "r-" + "b".repeat(22)]) {
    assert.equal(idDeRuta(valor), valor);
  }
});

test("favoritos antiguos y filtros repetidos se normalizan una sola vez y conservan el contexto", () => {
  for (const pantalla of ["mis-postulaciones", "postulaciones", "becas/historial"]) {
    const url = new URL("/" + pantalla + "/" + id + "?programaId=" + id + "&programaId=" + otro + "&tab=corte#detalle", base);
    assert.equal(compactarRuta(url), true);
    assert.equal(compactarRuta(url), false);
    assert.ok(!url.href.includes(id) && !url.href.includes(otro));
    assert.equal(idDeRuta(url.pathname.split("/").at(-1)), id);
    assert.deepEqual(url.searchParams.getAll("programaId").map(idDeRuta), [id, otro]);
    assert.equal(url.searchParams.get("tab"), "corte");
    assert.equal(url.hash, "#detalle");
  }
  const url = new URL(construirUrlIndicadores({ programaBecaId: id, periodoAcademicoId: otro, moneda: "USD" }), base);
  assert.ok(!url.href.includes(id) && !url.href.includes(otro));
  assert.equal(idDeRuta(url.searchParams.get("programaBecaId")), id);
  assert.equal(idDeRuta(url.searchParams.get("periodoAcademicoId")), otro);
});

test("consultas y notificaciones conducen a las rutas del portal, sin permitir enlaces externos", () => {
  const ref = referenciaRuta(id);
  for (const [tipo, interna, externa] of [
    ["BECA", "/becas/otorgadas?becaId=" + ref, "/mis-becas?becaId=" + ref],
    ["POSTULACION", "/postulaciones/" + ref, "/mis-postulaciones/" + ref],
  ]) {
    assert.equal(construirRutaExpediente(tipo, id, true), interna);
    assert.equal(construirRutaExpediente(tipo, id, false), externa);
    const urlAccion = (tipo === "BECA" ? "/mis-becas/" : "/mis-postulaciones/") + id;
    assert.equal(resolverDestinoNotificacion({ urlAccion, entidadTipo: tipo }).href, externa);
  }
  assert.equal(resolverDestinoNotificacion({ urlAccion: "https://externo.example/" + id, entidadTipo: "POSTULACION" }), null);
});

test("los diálogos y campos de respaldo no revelan la clave en etiquetas ni texto accesible", () => {
  for (const componente of [Modal, Drawer]) {
    const html = renderToStaticMarkup(createElement(componente, {
      open: true, title: "Revisar " + id, subtitle: codigo, eyebrow: id, onClose() {},
    }));
    assert.ok(!html.includes(id) && !html.includes(codigo));
    assert.match(html, /aria-label="Revisar el registro seleccionado"/);
  }
  const html = renderToStaticMarkup(createElement(CampoReferencia, {
    entidad: "Persona", valor: id, etiqueta: "Mi usuario actual", onCambiar() {},
  }));
  assert.ok(!html.includes(id) && html.includes("Mi usuario actual"));
});

test("una referencia pegada admite el formato antiguo o el enlace de la entidad correspondiente", () => {
  assert.equal(leerReferencia("  " + id + "  "), id);
  assert.equal(leerReferencia(referenciaRuta(id)), id);
  for (const tipo of ["comite", "rubrica"]) {
    const enlace = "/" + tipo + "s?" + tipo + "Id=" + referenciaRuta(id);
    assert.equal(leerReferencia(enlace, tipo), id);
    assert.equal(leerReferencia(base + enlace, tipo), id);
    assert.equal(leerReferencia(enlace, tipo === "comite" ? "rubrica" : "comite"), "");
    assert.equal(leerReferencia("invalida", tipo), "");
  }
});

// Analiza los valores que se imprimen. Los atributos key, id y value de las
// opciones son internos y deben conservar las claves que espera la API.
test("ningún componente imprime una propiedad de identidad directamente en JSX", () => {
  const hallazgos = [];
  const camposVisibles = new Set(["title", "subtitle", "eyebrow", "alt", "aria-label", "placeholder"]);
  function esId(expr) {
    const clave = ts.isPropertyAccessExpression(expr) ? expr.name : expr;
    if (!ts.isIdentifier(clave) || !/^(?:id|uuid|guid|\w+Id)$/.test(clave.text)) return false;
    // Los mensajes de validación se indexan por el nombre del campo.
    return !ts.isPropertyAccessExpression(expr) || !/^errores/.test(expr.expression.getText());
  }
  function imprimeId(expr) {
    if (ts.isTemplateExpression(expr)) return expr.templateSpans.some((e) => esId(e.expression));
    if (ts.isConditionalExpression(expr)) return imprimeId(expr.whenTrue) || imprimeId(expr.whenFalse);
    if (ts.isBinaryExpression(expr) && [ts.SyntaxKind.QuestionQuestionToken, ts.SyntaxKind.BarBarToken].includes(expr.operatorToken.kind)) {
      return imprimeId(expr.left) || imprimeId(expr.right);
    }
    return esId(expr);
  }
  for (const ruta of readdirSync(src, { recursive: true }).filter((f) => f.endsWith(".tsx"))) {
    const archivo = ts.createSourceFile(ruta, readFileSync(new URL(ruta, src), "utf8"), ts.ScriptTarget.Latest, true);
    function revisar(nodo) {
      if (ts.isJsxExpression(nodo) && nodo.expression &&
          (!ts.isJsxAttribute(nodo.parent) || camposVisibles.has(nodo.parent.name.getText())) &&
          imprimeId(nodo.expression)) {
        hallazgos.push(ruta + ":" + (archivo.getLineAndCharacterOfPosition(nodo.pos).line + 1));
      }
      ts.forEachChild(nodo, revisar);
    }
    revisar(archivo);
  }
  assert.deepEqual(hallazgos, []);
});
