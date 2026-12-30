import assert from "node:assert/strict";
import test from "node:test";
import { registerHooks } from "node:module";

const hooks = registerHooks({
  resolve(specifier, context, next) {
    if (specifier === "@/lib/presentacion") {
      return { shortCircuit: true, url: new URL("../../presentacion.ts", import.meta.url).href };
    }
    return next(specifier, context);
  },
});
const { codigoVisible, referenciaBeca, referenciaBecaPago } = await import("./presentacion-beca.ts");
hooks.deregister();

test("la referencia de pago sustituye códigos técnicos por el documento", () => {
  for (const codigoBeca of ["BECA-0123456789abcde", "01234567-89ab-4cde-8123-456789abcdef"]) {
    assert.equal(referenciaBecaPago({ codigoBeca, numeroDocumentoEstudiante: "V-12345678" }), "Becario · V-12345678");
    assert.equal(referenciaBecaPago({ codigoBeca, numeroDocumentoEstudiante: "" }), "Beca del estudiante");
  }
});

test("las becas con código comercial conservan su referencia", () => {
  assert.equal(referenciaBecaPago({ codigoBeca: "BECA-2026-45", numeroDocumentoEstudiante: "V-12345678" }), "BECA-2026-45");
});

test("las referencias académicas ocultan códigos generados al otorgar y renovar", () => {
  for (const codigoBeca of ["BECA-01A2C3C15013780", "B0123456789abcdef012"]) {
    assert.equal(codigoVisible(codigoBeca), "");
    assert.equal(referenciaBeca({ codigoBeca, numeroDocumentoEstudiante: "V-12345678" }), "Becario · V-12345678");
  }
  assert.equal(referenciaBeca(null), "la beca seleccionada");
  assert.equal(codigoVisible("BECA-E2E-2026-25"), "BECA-E2E-2026-25");
});

test("un identificador compacto o abreviado no se muestra como número de solicitud", () => {
  for (const codigo of [
    "PAU-0123456789abcdef0123456789abcdef",
    "0123456789abcdef0123456789abcdef",
    "01234567...cdef",
    "01234567…cdef",
    "  BECA-01A2C3C15013780  ",
  ]) {
    assert.equal(codigoVisible(codigo), "");
  }
  assert.equal(codigoVisible("PAU-2027-001"), "PAU-2027-001");
});

test("un detalle sin documento usa el programa cuando no hay código de beca público", () => {
  const codigoBeca = "BECA-01A2C3C15013780";
  assert.equal(referenciaBeca({ codigoBeca, nombrePrograma: "Mérito académico" }), "Mérito académico");
  assert.equal(referenciaBeca({ codigoBeca, nombrePrograma: codigoBeca }), "Beca del estudiante");
});
