# Proposal

## Why

La Etapa 3 (final) de alineación de contratos internos entre `MS-PRG` y `MS-BEC` completa los 5 endpoints internos que `MS-BEC` requiere para cerrar los flujos de **renovación de becas (`RF-26`)** y **política de pausas (`RF-27`)**. Tras la Etapa 2, `MS-PRG` ya persiste `CalendarioAcademicoPrograma` (con `ventana_renovacion_inicio` y `ventana_renovacion_fin`), `PlanDesembolsoPrograma` y `CondicionesPermanencia` (con `permiteRenovacionTardiaExcepcional` y `duracionMaximaPausaPeriodos`), pero aún no expone las 5 rutas internas ni almacena el enlace explícito al período siguiente (`periodoSiguienteId`) ni los metadatos de renovación del plan (`costoMatriculaReferenciaId`, `requiereNuevaFirma`, `urlPlantillaCompromiso`).

## What Changes

- Exponer en `ProgramasInternosController` (`MS-PRG`), protegidas bajo PBAC `programas:leer` y con respuestas 1:1 respecto a los clientes HTTP de `MS-BEC`, las 5 rutas internas restantes:
  1. `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/renovacion` (`VentanaRenovacionProgramaClient`)
  2. `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoOrigenId:guid}/siguiente` (`PeriodoSiguienteRenovacionProgramaClient`)
  3. `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/plan-renovacion` (`PlanNuevoPeriodoProgramaClient`)
  4. `GET /internal/v1/programas/{programaBecaId:guid}/periodos/{periodoSolicitadoId:guid}/disponibilidad-renovacion?montoSolicitado={0.00}` (`PresupuestoRenovacionProgramaClient`)
  5. `GET /internal/v1/programas/{programaBecaId:guid}/politica-pausa?periodoId={periodoAcademicoId}` (`PoliticaPausaProgramaClient`)
- Ampliar de forma aditiva (retrocompatible) el modelo y esquema EF Core de `MS-PRG`:
  - En `CalendarioAcademicoPrograma` (`programas.calendarios_academicos_programa`): agregar `PeriodoSiguienteId` (`uuid`, nullable, `CHECK periodo_siguiente_id IS NULL OR periodo_siguiente_id <> periodo_academico_id`) para encadenar explícitamente el período siguiente de renovación.
  - En `PlanDesembolsoPrograma` (`programas.planes_desembolso_programa`): agregar `CostoMatriculaReferenciaId` (`uuid`, nullable, FK opcional a `costos_matricula_referencia`), `RequiereNuevaFirma` (`boolean`, default `false`) y `UrlPlantillaCompromiso` (`varchar(2048)`, nullable) para sustentar `plan-renovacion` sin inventar datos.
- Ampliar de forma retrocompatible (campos opcionales) los endpoints administrativos existentes en `ProgramasController` (`programas:editar`):
  - `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/calendario-academico` acepta `periodoSiguienteId` opcional.
  - `PUT /api/v1/programas/{programaId:guid}/periodos/{periodoAcademicoId:guid}/plan-desembolsos` acepta `costoMatriculaReferenciaId`, `requiereNuevaFirma` y `urlPlantillaCompromiso` opcionales.
- Mantener la semántica `404 Not Found` (`ProblemDetails` con códigos específicos) para ausencia/inactividad de programa o configuración y `400 Bad Request` para parámetros inválidos, alineada 1:1 con los 4 clientes de `MS-BEC`.
- **Límites explícitos de alcance:**
  - No se modifican las banderas de `appsettings.json` en `MS-BEC` (`VentanaRenovacionContratoConfirmado`, `PeriodoSiguienteContratoConfirmado`, `PlanRenovacionContratoConfirmado`, `DisponibilidadRenovacionContratoConfirmado`, `PoliticaPausaContratoConfirmado`); permanecen en `false` durante esta implementación hasta completar la validación E2E contra `MS-PRG` real (y `MS-PLT` para `PeriodoPorIdContratoConfirmado`).
  - No se modifica código fuente de `MS-BEC` ni de `MS-PLT`.

## Capabilities

### New Capabilities

_(Ninguna nueva capacidad de primer nivel; las 5 rutas internas y la extensión administrativa amplían la capacidad existente de programas y contratos internos en `MS-PRG`.)_

### Modified Capabilities

- `ms-prg/programas`: Se agregan requisitos para las 5 consultas internas de renovación (`RF-26`) y política de pausa (`RF-27`), así como la extensión aditiva de los endpoints administrativos de calendario académico y plan de desembolsos por período.

## Impact

- **Código afectado en `Apps/services/ms-prg/`:**
  - `Ascenso.Programas.Domain`: ampliación aditiva de `CalendarioAcademicoPrograma`, `PlanDesembolsoPrograma`, `ProgramaBeca`, y nuevas excepciones `VentanaRenovacionNoEncontradaException`, `PeriodoSiguienteNoEncontradoException`, `PlanRenovacionNoEncontradoException` y `PoliticaPausaNoEncontradaException` (HTTP `404`).
  - `Ascenso.Programas.Application`: 5 nuevas consultas internas (`ObtenerVentanaRenovacionInterna`, `ObtenerPeriodoSiguienteRenovacionInterno`, `ObtenerPlanRenovacionInterno`, `ObtenerDisponibilidadRenovacionInterna`, `ObtenerPoliticaPausaInterna`), ampliación de `IProgramaInternoReader`, DTOs en `ProgramaInternoDtos.cs`, y actualización retrocompatible de `ConfigurarCalendarioAcademico` y `ConfigurarPlanDesembolsos`.
  - `Ascenso.Programas.Infrastructure`: actualización de `CalendarioAcademicoProgramaConfiguracion`, `PlanDesembolsoProgramaConfiguracion`, nueva migración EF Core aditiva y ampliación de `ProgramaInternoReader`.
  - `Ascenso.Programas.Api`: 5 nuevos endpoints `GET` en `ProgramasInternosController` y campos opcionales en los 2 `PUT` administrativos de `ProgramasController`.
  - `tests/`: pruebas unitarias de dominio y aplicación, pruebas de modelo de persistencia y pruebas de integración HTTP en `ContratosInternosApiIntegrationTests`.
- **Sin cambios en `Apps/services/ms-becas/`:** los clientes HTTP y sus banderas en `appsettings.json` no se modifican en este cambio.
