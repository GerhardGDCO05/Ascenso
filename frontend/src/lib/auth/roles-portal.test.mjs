import assert from "node:assert/strict";
import test from "node:test";
import {
  esSesionExclusivamenteExterna,
  puedeCerrarPeriodoPresupuesto,
  puedeGenerarReporteBecas,
  puedeGestionarDonantes,
  puedeGestionarUniversidades,
  puedeVerModulosPrgInternos,
  puedeVerPanelBecas,
  resolverRedireccionRutaInternaParaExterno,
  resolverRutaInicioExterna,
} from "./roles-portal.ts";

test("esSesionExclusivamenteExterna reconoce POSTULANTE con permisos propios", () => {
  assert.equal(
    esSesionExclusivamenteExterna(
      ["POSTULANTE"],
      ["convocatorias:leer", "programas:leer", "postulaciones:crear", "postulaciones:leer_propias"],
    ),
    true,
  );
});

test("esSesionExclusivamenteExterna reconoce BECARIO con permisos reales de CatalogoRbacSistema", () => {
  assert.equal(
    esSesionExclusivamenteExterna(
      ["BECARIO"],
      [
        "convocatorias:leer",
        "programas:leer",
        "postulaciones:leer_propias",
        "mensajeria:atender_becas",
        "historial:leer_propio",
        "consentimiento:gestionar_propio",
      ],
    ),
    true,
  );
});

test("esSesionExclusivamenteExterna rechaza roles internos o permisos administrativos", () => {
  assert.equal(esSesionExclusivamenteExterna(["COORDINADOR_PROGRAMA"], ["programas:leer"]), false);
  assert.equal(esSesionExclusivamenteExterna(["ADMIN_FINANCIERO"], ["desembolsos:confirmar"]), false);
  assert.equal(esSesionExclusivamenteExterna(["DIRECCION"], ["reportes:leer_institucional"]), false);
  assert.equal(esSesionExclusivamenteExterna(["MIEMBRO_COMITE"], ["evaluaciones:calificar"]), false);
  assert.equal(esSesionExclusivamenteExterna(["POSTULANTE"], ["programas:crear"]), false);
  assert.equal(esSesionExclusivamenteExterna([], []), false);
});

test("resolverRedireccionRutaInternaParaExterno redirige /becas/ofertas y /becas/* preservando query", () => {
  assert.equal(
    resolverRedireccionRutaInternaParaExterno(
      "/becas/ofertas",
      "?ofertaId=01950000-0000-7000-8000-000000000001",
      ["POSTULANTE"],
    ),
    "/mis-ofertas?ofertaId=01950000-0000-7000-8000-000000000001",
  );

  assert.equal(
    resolverRedireccionRutaInternaParaExterno(
      "/becas/otorgadas",
      "?becaId=01950000-0000-7000-8000-000000000002",
      ["BECARIO"],
    ),
    "/mis-becas?becaId=01950000-0000-7000-8000-000000000002",
  );

  assert.equal(
    resolverRedireccionRutaInternaParaExterno("/becas", "", ["POSTULANTE"]),
    "/mis-becas",
  );

  assert.equal(
    resolverRedireccionRutaInternaParaExterno("/becas/desembolsos", "", ["BECARIO"]),
    "/mis-becas",
  );
});

test("resolverRutaInicioExterna y redirecciones internas diferencian POSTULANTE vs BECARIO", () => {
  assert.equal(resolverRutaInicioExterna(["POSTULANTE"]), "/convocatorias-abiertas");
  assert.equal(resolverRutaInicioExterna(["BECARIO"]), "/mis-becas");
  assert.equal(resolverRutaInicioExterna(["POSTULANTE", "BECARIO"]), "/mis-becas");

  assert.equal(
    resolverRedireccionRutaInternaParaExterno("/programas", "", ["POSTULANTE"]),
    "/convocatorias-abiertas",
  );
  assert.equal(
    resolverRedireccionRutaInternaParaExterno("/donantes", "", ["BECARIO"]),
    "/mis-becas",
  );
});

test("predicados RBAC de MS-BEC y MS-PRG bloquean escritura y navegación a roles sin permiso", () => {
  assert.equal(puedeVerPanelBecas(["COORDINADOR_PROGRAMA"]), true);
  assert.equal(puedeVerPanelBecas(["ADMIN_FINANCIERO"]), true);
  assert.equal(puedeVerPanelBecas(["DIRECCION"]), true);
  assert.equal(puedeVerPanelBecas(["MIEMBRO_COMITE"]), false);
  assert.equal(puedeVerPanelBecas(["POSTULANTE"]), false);
  assert.equal(puedeVerPanelBecas(["BECARIO"]), false);

  assert.equal(puedeVerModulosPrgInternos(["MIEMBRO_COMITE"]), false);
  assert.equal(puedeVerModulosPrgInternos(["AUDITOR_INTERNO"]), true);

  assert.equal(puedeGestionarDonantes(["ADMIN_FINANCIERO"]), true);
  assert.equal(puedeGestionarDonantes(["AUDITOR_INTERNO"]), false);
  assert.equal(puedeGestionarDonantes(["MIEMBRO_COMITE"]), false);

  assert.equal(puedeGestionarUniversidades(["COORDINADOR_PROGRAMA"]), true);
  assert.equal(puedeGestionarUniversidades(["DIRECCION"]), true);
  assert.equal(puedeGestionarUniversidades(["ADMIN_FINANCIERO"]), false);
  assert.equal(puedeGestionarUniversidades(["AUDITOR_EXTERNO"]), false);

  assert.equal(puedeCerrarPeriodoPresupuesto(["ADMIN_FINANCIERO"]), true);
  assert.equal(puedeCerrarPeriodoPresupuesto(["AUDITOR_INTERNO"]), false);

  assert.equal(puedeGenerarReporteBecas(["COORDINADOR_PROGRAMA"]), true);
  assert.equal(puedeGenerarReporteBecas(["ADMIN_FINANCIERO"]), true);
  assert.equal(puedeGenerarReporteBecas(["BECARIO"]), false);
  assert.equal(puedeGenerarReporteBecas(["ENLACE_UNIVERSIDAD"]), false);
});
