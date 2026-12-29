import assert from "node:assert/strict";
import test from "node:test";
import { codigoVisible, referenciaBeca, referenciaBecaPago } from "./presentacion-beca.ts";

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
