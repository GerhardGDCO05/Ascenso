import assert from "node:assert/strict";
import test from "node:test";
import {
  esSesionExclusivamenteExterna,
  evaluarAccesoRutaInternaPorRol,
  puedeCerrarPeriodoPresupuesto,
  puedeGenerarReporteBecas,
  puedeVerReporteFinanciero,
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

test("evaluarAccesoRutaInternaPorRol bloquea URLs no autorizadas por rol interno", () => {
  // MIEMBRO_COMITE no puede entrar a donantes, universidades, presupuesto, becas, consultas ni portal externo
  const permisosComite = ["convocatorias:leer", "programas:leer", "evaluaciones:calificar"];
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/donantes", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    "/convocatorias",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/universidades", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    "/convocatorias",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/presupuesto", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    "/convocatorias",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/becas", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    "/convocatorias",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/consultas", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    "/convocatorias",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/mis-becas", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    "/convocatorias",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/programas", ["MIEMBRO_COMITE"], permisosComite, "/convocatorias"),
    null,
  );

  // ENLACE_UNIVERSIDAD solo puede acceder a /becas/reportes dentro de /becas/*
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/becas/desembolsos", ["ENLACE_UNIVERSIDAD"], ["mensajeria:atender_becas"], "/programas"),
    "/becas/reportes",
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/becas/reportes", ["ENLACE_UNIVERSIDAD"], ["mensajeria:atender_becas"], "/programas"),
    null,
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/donantes", ["ENLACE_UNIVERSIDAD"], ["mensajeria:atender_becas"], "/programas"),
    "/programas",
  );

  // COORDINADOR_PROGRAMA y ADMIN_FINANCIERO acceden normalmente a sus módulos, pero no a /mis-becas
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/donantes", ["ADMIN_FINANCIERO"], ["desembolsos:confirmar"], "/programas"),
    null,
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/becas/desembolsos", ["ADMIN_FINANCIERO"], ["desembolsos:confirmar"], "/programas"),
    null,
  );
  assert.equal(
    evaluarAccesoRutaInternaPorRol("/mis-becas", ["COORDINADOR_PROGRAMA"], ["programas:editar"], "/convocatorias"),
    "/convocatorias",
  );
});

test("RF-23 exige un perfil habilitado y lectura de programas", () => {
  for (const rol of ["DIRECCION", "ADMIN_FINANCIERO", "COORDINADOR_PROGRAMA"]) {
    assert.equal(puedeVerReporteFinanciero([rol], ["programas:leer"]), true);
    assert.equal(puedeVerReporteFinanciero([rol], ["auditoria:leer"]), false);
  }
  for (const rol of ["BECARIO", "POSTULANTE", "AUDITOR_INTERNO", "AUDITOR_EXTERNO", "MIEMBRO_COMITE"]) {
    assert.equal(puedeVerReporteFinanciero([rol], ["programas:leer"]), false);
  }
  assert.equal(puedeVerReporteFinanciero(undefined, undefined), false);
});
